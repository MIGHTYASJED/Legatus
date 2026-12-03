using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Legatus.Server.Data;
using Microsoft.Data.SqlClient;

namespace Legatus.Server.State;

/// <summary>
/// The app keeps everything a user has (agents, projects, chats, memory) in one JSON object.
/// This class saves that object into normal tables and builds it back again.
///
/// Save: inside one transaction, only new, changed and removed rows are written (see SaveAsync).
/// Load: one batch of SELECTs, read result set by result set, rebuilds the same JSON.
/// </summary>
public sealed class StateRepository
{
    private readonly Database _database;

    public StateRepository(Database database)
    {
        _database = database;
    }

    // =====================================================================
    // Load
    // =====================================================================

    private const string LoadSql = """
        -- 1. Settings and account
        SELECT s.Brand, s.Theme, s.MemoryMode, s.Onboarded, s.CurrentChatKey, s.StateSavedAt, s.Extra,
               u.FullName, u.Email, u.PlanName
        FROM dbo.UserSettings AS s JOIN dbo.Users AS u ON u.UserId = s.UserId
        WHERE s.UserId = @UserId;

        -- 2. Facts about the user
        SELECT FactText FROM dbo.AboutUserFacts WHERE UserId = @UserId ORDER BY Position;

        -- 3. Agents
        SELECT AgentId, AgentKey, Name, Role, IsModerator, Color, Mark, Voice, Blurb, Instructions,
               Temper, Creativity, ReplyLength, ModelName, Extra
        FROM dbo.Agents WHERE UserId = @UserId ORDER BY Position;

        -- 4. Agent tools
        SELECT t.AgentId, t.ToolName
        FROM dbo.AgentTools AS t JOIN dbo.Agents AS a ON a.AgentId = t.AgentId
        WHERE a.UserId = @UserId ORDER BY t.AgentId, t.Position;

        -- 5. Agent memory
        SELECT m.AgentId, m.NoteText
        FROM dbo.AgentMemory AS m JOIN dbo.Agents AS a ON a.AgentId = m.AgentId
        WHERE a.UserId = @UserId ORDER BY m.AgentId, m.Position;

        -- 6. Default council for new chats
        SELECT a.AgentKey
        FROM dbo.UserDefaultRoster AS r JOIN dbo.Agents AS a ON a.AgentId = r.AgentId
        WHERE r.UserId = @UserId ORDER BY r.Position;

        -- 7. Projects
        SELECT ProjectId, ProjectKey, Name, Description, Instructions, MemoryMode, UpdatedAt, Extra
        FROM dbo.Projects WHERE UserId = @UserId ORDER BY Position;

        -- 8. Project councils
        SELECT r.ProjectId, a.AgentKey
        FROM dbo.ProjectRoster AS r
        JOIN dbo.Projects AS p ON p.ProjectId = r.ProjectId
        JOIN dbo.Agents AS a ON a.AgentId = r.AgentId
        WHERE p.UserId = @UserId ORDER BY r.ProjectId, r.Position;

        -- 9. Project knowledge files
        SELECT f.ProjectId, f.FileName, f.SizeText, f.Content, f.Extra
        FROM dbo.ProjectFiles AS f JOIN dbo.Projects AS p ON p.ProjectId = f.ProjectId
        WHERE p.UserId = @UserId ORDER BY f.ProjectId, f.Position;

        -- 10. Chats
        SELECT c.ChatId, c.ChatKey, p.ProjectKey, c.Title, c.Mode, c.Rounds, c.Chatty, c.Starred,
               c.MemoryMode, c.Summary, c.SummarisedUpTo, c.UpdatedAt, c.Extra
        FROM dbo.Chats AS c LEFT JOIN dbo.Projects AS p ON p.ProjectId = c.ProjectId
        WHERE c.UserId = @UserId ORDER BY c.Position;

        -- 11. Agents in each chat
        SELECT ca.ChatId, a.AgentKey
        FROM dbo.ChatAgents AS ca
        JOIN dbo.Chats AS c ON c.ChatId = ca.ChatId
        JOIN dbo.Agents AS a ON a.AgentId = ca.AgentId
        WHERE c.UserId = @UserId ORDER BY ca.ChatId, ca.Position;

        -- 12. Pinned chat memory
        SELECT m.ChatId, m.NoteText
        FROM dbo.ChatMemory AS m JOIN dbo.Chats AS c ON c.ChatId = m.ChatId
        WHERE c.UserId = @UserId ORDER BY m.ChatId, m.Position;

        -- 13. Messages
        SELECT m.MessageId, m.ChatId, m.MessageKey, m.MessageType, m.AgentKey, m.Body, m.GroupKey,
               m.ReplyToKey, m.Relation, m.Stance, m.SentAt, m.Extra
        FROM dbo.Messages AS m JOIN dbo.Chats AS c ON c.ChatId = m.ChatId
        WHERE c.UserId = @UserId ORDER BY m.ChatId, m.Position;

        -- 14. Verdict votes
        SELECT v.MessageId, v.AgentKey, v.Stance, v.Reason
        FROM dbo.MessageVotes AS v
        JOIN dbo.Messages AS m ON m.MessageId = v.MessageId
        JOIN dbo.Chats AS c ON c.ChatId = m.ChatId
        WHERE c.UserId = @UserId ORDER BY v.MessageId, v.Position;

        -- 15. Files attached to messages
        SELECT f.MessageId, f.FileName, f.SizeText, f.Kind, f.Content
        FROM dbo.MessageFiles AS f
        JOIN dbo.Messages AS m ON m.MessageId = f.MessageId
        JOIN dbo.Chats AS c ON c.ChatId = m.ChatId
        WHERE c.UserId = @UserId ORDER BY f.MessageId, f.Position;
        """;

    /// <summary>Returns the user's saved state, or null if the app has never saved it.</summary>
    public async Task<JsonObject?> LoadAsync(int userId)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null, LoadSql, ("@UserId", userId));
        await using var reader = await command.ExecuteReaderAsync();

        // 1. Settings and account
        if (!await reader.ReadAsync() || reader.IsDBNull(reader.GetOrdinal("StateSavedAt")))
        {
            return null;
        }

        JsonObject state = JsonFields.FromExtra(Str(reader, "Extra"));
        state["signed"] = true;
        state["brand"] = Str(reader, "Brand");
        state["theme"] = Str(reader, "Theme");
        state["memoryMode"] = Str(reader, "MemoryMode");
        state["onboarded"] = Bool(reader, "Onboarded");
        JsonFields.Set(state, "cur", Str(reader, "CurrentChatKey"));
        state["user"] = new JsonObject
        {
            ["name"] = Str(reader, "FullName"),
            ["email"] = Str(reader, "Email"),
            ["plan"] = Str(reader, "PlanName"),
        };

        // 2. Facts about the user
        await reader.NextResultAsync();
        var aboutYou = new JsonArray();
        while (await reader.ReadAsync())
        {
            aboutYou.Add(Str(reader, "FactText"));
        }
        state["aboutYou"] = aboutYou;

        // 3. Agents (an object keyed by agent id, in display order)
        await reader.NextResultAsync();
        var agents = new JsonObject();
        var agentsById = new Dictionary<int, JsonObject>();
        while (await reader.ReadAsync())
        {
            JsonObject agent = JsonFields.FromExtra(Str(reader, "Extra"));
            string key = Str(reader, "AgentKey")!;
            agent["id"] = key;
            agent["name"] = Str(reader, "Name");
            JsonFields.Set(agent, "role", Str(reader, "Role"));
            if (Bool(reader, "IsModerator"))
            {
                agent["mod"] = true;
            }
            JsonFields.Set(agent, "color", Str(reader, "Color"));
            JsonFields.Set(agent, "mark", Str(reader, "Mark"));
            JsonFields.Set(agent, "voice", Str(reader, "Voice"));
            JsonFields.Set(agent, "blurb", Str(reader, "Blurb"));
            JsonFields.Set(agent, "instructions", Str(reader, "Instructions"));
            JsonFields.Set(agent, "temper", Str(reader, "Temper"));
            JsonFields.Set(agent, "creativity", Str(reader, "Creativity"));
            JsonFields.Set(agent, "length", Str(reader, "ReplyLength"));
            JsonFields.Set(agent, "model", Str(reader, "ModelName"));
            agent["tools"] = new JsonArray();
            agent["memory"] = new JsonArray();

            agents[key] = agent;
            agentsById[reader.GetInt32(reader.GetOrdinal("AgentId"))] = agent;
        }
        state["agents"] = agents;

        // 4. Agent tools
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            agentsById[Int(reader, "AgentId")!.Value]["tools"]!.AsArray().Add(Str(reader, "ToolName"));
        }

        // 5. Agent memory
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            agentsById[Int(reader, "AgentId")!.Value]["memory"]!.AsArray().Add(Str(reader, "NoteText"));
        }

        // 6. Default council
        await reader.NextResultAsync();
        var defaultRoster = new JsonArray();
        while (await reader.ReadAsync())
        {
            defaultRoster.Add(Str(reader, "AgentKey"));
        }
        state["defaultRoster"] = defaultRoster;

        // 7. Projects
        await reader.NextResultAsync();
        var projects = new JsonArray();
        var projectsById = new Dictionary<int, JsonObject>();
        while (await reader.ReadAsync())
        {
            JsonObject project = JsonFields.FromExtra(Str(reader, "Extra"));
            project["id"] = Str(reader, "ProjectKey");
            project["name"] = Str(reader, "Name");
            JsonFields.Set(project, "desc", Str(reader, "Description"));
            JsonFields.Set(project, "instructions", Str(reader, "Instructions"));
            JsonFields.Set(project, "memoryMode", Str(reader, "MemoryMode"));
            JsonFields.Set(project, "updated", Time(reader, "UpdatedAt"));
            project["roster"] = new JsonArray();
            project["files"] = new JsonArray();

            projects.Add(project);
            projectsById[Int(reader, "ProjectId")!.Value] = project;
        }
        state["projects"] = projects;

        // 8. Project councils
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            projectsById[Int(reader, "ProjectId")!.Value]["roster"]!.AsArray().Add(Str(reader, "AgentKey"));
        }

        // 9. Project files
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            JsonObject file = JsonFields.FromExtra(Str(reader, "Extra"));
            file["name"] = Str(reader, "FileName");
            JsonFields.Set(file, "size", Str(reader, "SizeText"));
            JsonFields.Set(file, "text", Str(reader, "Content"));
            projectsById[Int(reader, "ProjectId")!.Value]["files"]!.AsArray().Add(file);
        }

        // 10. Chats
        await reader.NextResultAsync();
        var chats = new JsonArray();
        var chatsById = new Dictionary<int, JsonObject>();
        while (await reader.ReadAsync())
        {
            JsonObject chat = JsonFields.FromExtra(Str(reader, "Extra"));
            chat["id"] = Str(reader, "ChatKey");
            chat["project"] = Str(reader, "ProjectKey");   // null when the chat has no project
            JsonFields.Set(chat, "title", Str(reader, "Title"));
            JsonFields.Set(chat, "mode", Str(reader, "Mode"));
            JsonFields.Set(chat, "rounds", Int(reader, "Rounds"));
            JsonFields.Set(chat, "chatty", Str(reader, "Chatty"));
            chat["starred"] = Bool(reader, "Starred");
            JsonFields.Set(chat, "memoryMode", Str(reader, "MemoryMode"));
            JsonFields.Set(chat, "summary", Str(reader, "Summary"));
            JsonFields.Set(chat, "summarisedUpTo", Int(reader, "SummarisedUpTo"));
            JsonFields.Set(chat, "updated", Time(reader, "UpdatedAt"));
            chat["agents"] = new JsonArray();
            chat["memory"] = new JsonArray();
            chat["messages"] = new JsonArray();

            chats.Add(chat);
            chatsById[Int(reader, "ChatId")!.Value] = chat;
        }
        state["chats"] = chats;

        // 11. Agents in each chat
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            chatsById[Int(reader, "ChatId")!.Value]["agents"]!.AsArray().Add(Str(reader, "AgentKey"));
        }

        // 12. Pinned chat memory
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            chatsById[Int(reader, "ChatId")!.Value]["memory"]!.AsArray().Add(Str(reader, "NoteText"));
        }

        // 13. Messages
        await reader.NextResultAsync();
        var messagesById = new Dictionary<int, JsonObject>();
        while (await reader.ReadAsync())
        {
            JsonObject message = JsonFields.FromExtra(Str(reader, "Extra"));
            string type = Str(reader, "MessageType")!;
            JsonFields.Set(message, "id", Str(reader, "MessageKey"));
            message["type"] = type;
            JsonFields.Set(message, "agent", Str(reader, "AgentKey"));
            JsonFields.Set(message, "text", Str(reader, "Body"));
            JsonFields.Set(message, "group", Str(reader, "GroupKey"));
            JsonFields.Set(message, "replyTo", Str(reader, "ReplyToKey"));
            JsonFields.Set(message, "rel", Str(reader, "Relation"));
            JsonFields.Set(message, "stance", Str(reader, "Stance"));
            JsonFields.Set(message, "time", Time(reader, "SentAt"));
            if (type == "verdict")
            {
                message["votes"] = new JsonArray();
            }
            if (type == "user")
            {
                message["files"] = new JsonArray();
            }

            chatsById[Int(reader, "ChatId")!.Value]["messages"]!.AsArray().Add(message);
            messagesById[Int(reader, "MessageId")!.Value] = message;
        }

        // 14. Verdict votes
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            var vote = new JsonObject();
            JsonFields.Set(vote, "agent", Str(reader, "AgentKey"));
            JsonFields.Set(vote, "stance", Str(reader, "Stance"));
            JsonFields.Set(vote, "why", Str(reader, "Reason"));
            messagesById[Int(reader, "MessageId")!.Value]["votes"]!.AsArray().Add(vote);
        }

        // 15. Files attached to messages
        await reader.NextResultAsync();
        while (await reader.ReadAsync())
        {
            var file = new JsonObject { ["name"] = Str(reader, "FileName") };
            JsonFields.Set(file, "size", Str(reader, "SizeText"));
            JsonFields.Set(file, "kind", Str(reader, "Kind"));
            JsonFields.Set(file, "text", Str(reader, "Content"));
            messagesById[Int(reader, "MessageId")!.Value]["files"]!.AsArray().Add(file);
        }

        return state;
    }

    // =====================================================================
    // Save
    // =====================================================================

    /// <summary>
    /// Makes the stored data match this state, in one transaction. Only what changed is written:
    /// every agent, project, chat and message row keeps a hash of its JSON (RowHash), and a row
    /// whose JSON is the same as last time is skipped. Rows that are no longer in the state are deleted.
    /// </summary>
    public async Task SaveAsync(int userId, JsonObject state)
    {
        await using var connection = await _database.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        var db = new Writer(connection, transaction);

        // Two browser tabs could save at the same moment. This lock makes the second wait its turn.
        await db.ExecAsync(
            "EXEC sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction'",
            ("@Resource", $"legatus-state-{userId}"));

        // Take the big lists out first; what remains of the object is the user's settings.
        JsonObject agents = JsonFields.TakeObject(state, "agents");
        JsonArray aboutYou = JsonFields.TakeArray(state, "aboutYou");
        JsonArray defaultRoster = JsonFields.TakeArray(state, "defaultRoster");
        JsonArray projects = JsonFields.TakeArray(state, "projects");
        JsonArray chats = JsonFields.TakeArray(state, "chats");

        await SaveSettingsAsync(db, userId, state);

        // These two lists are a few short rows, so they are simply rewritten.
        await db.ExecAsync("""
            DELETE FROM dbo.AboutUserFacts    WHERE UserId = @UserId;
            DELETE FROM dbo.UserDefaultRoster WHERE UserId = @UserId;
            """, ("@UserId", userId));
        await SaveTextListAsync(db, "dbo.AboutUserFacts", "UserId", userId, "FactText", aboutYou);

        // Agents first (the other tables point at them), then projects, then chats.
        Dictionary<string, int> agentIds = await SaveAgentsAsync(db, userId, agents);
        await SaveAgentListAsync(db, "dbo.UserDefaultRoster", "UserId", userId, defaultRoster, agentIds);
        Dictionary<string, int> projectIds = await SaveProjectsAsync(db, userId, projects, agentIds);
        await SaveChatsAsync(db, userId, chats, agentIds, projectIds);

        await transaction.CommitAsync();
    }

    /// <summary>Saves the top-level settings. Anything the table has no column for goes to Extra.</summary>
    private static async Task SaveSettingsAsync(Writer db, int userId, JsonObject settings)
    {
        // The account's own fields live in Users. Only the display name can be changed from the app.
        // "Reset to the starting demo" saves the demo user (with no email); that must not rename the account.
        JsonObject user = JsonFields.TakeObject(settings, "user");
        string? name = JsonFields.TakeString(user, "name")?.Trim();
        bool isDemoUser = string.IsNullOrEmpty(JsonFields.TakeString(user, "email"));
        if (!string.IsNullOrEmpty(name) && !isDemoUser)
        {
            await db.ExecAsync("UPDATE dbo.Users SET FullName = @Name WHERE UserId = @UserId",
                ("@Name", name), ("@UserId", userId));
        }

        JsonFields.Take(settings, "signed");   // the cookie decides whether someone is signed in, not the saved data

        string brand = JsonFields.TakeString(settings, "brand") ?? "Legatus";
        string theme = JsonFields.TakeString(settings, "theme") ?? "light";
        string memoryMode = JsonFields.TakeString(settings, "memoryMode") ?? "smart";
        bool onboarded = JsonFields.TakeBool(settings, "onboarded");
        string? currentChat = JsonFields.TakeString(settings, "cur");

        await db.ExecAsync("""
            UPDATE dbo.UserSettings
            SET Brand = @Brand, Theme = @Theme, MemoryMode = @MemoryMode, Onboarded = @Onboarded,
                CurrentChatKey = @CurrentChatKey, StateSavedAt = SYSUTCDATETIME(), Extra = @Extra
            WHERE UserId = @UserId
            """,
            ("@Brand", brand), ("@Theme", theme), ("@MemoryMode", memoryMode), ("@Onboarded", onboarded),
            ("@CurrentChatKey", currentChat), ("@Extra", JsonFields.Leftover(settings)), ("@UserId", userId));
    }

    /// <summary>Adds new agents, updates changed ones and deletes removed ones. Returns AgentKey → AgentId.</summary>
    private static async Task<Dictionary<string, int>> SaveAgentsAsync(Writer db, int userId, JsonObject agents)
    {
        // Agents are updated in place (never deleted and re-added) so the Moderator row is never deleted.
        Dictionary<string, StoredRow> stored = await db.ReadStoredAsync(
            "SELECT AgentKey, AgentId, Position, RowHash FROM dbo.Agents WHERE UserId = @UserId", userId);

        var saved = new Dictionary<string, int>();
        int position = 0;
        foreach (var (key, node) in agents)
        {
            if (node is not JsonObject agent)
            {
                continue;
            }
            agent.Remove("id");   // the key already says which agent this is
            int agentPosition = position++;
            byte[] hash = RowHash(agent);

            stored.TryGetValue(key, out StoredRow? row);
            if (row is not null && row.HasHash(hash))
            {
                await db.SetPositionAsync("dbo.Agents", "AgentId", row, agentPosition);
                saved[key] = row.Id;
                continue;
            }

            JsonArray tools = JsonFields.TakeArray(agent, "tools");
            JsonArray memory = JsonFields.TakeArray(agent, "memory");
            var columns = new (string, object?)[]
            {
                ("@UserId", userId), ("@AgentKey", key), ("@Position", agentPosition),
                ("@Name", JsonFields.TakeString(agent, "name") ?? ""),
                ("@Role", JsonFields.TakeString(agent, "role")),
                ("@IsModerator", JsonFields.TakeBool(agent, "mod")),
                ("@Color", JsonFields.TakeString(agent, "color")),
                ("@Mark", JsonFields.TakeString(agent, "mark")),
                ("@Voice", JsonFields.TakeString(agent, "voice")),
                ("@Blurb", JsonFields.TakeString(agent, "blurb")),
                ("@Instructions", JsonFields.TakeString(agent, "instructions")),
                ("@Temper", JsonFields.TakeString(agent, "temper")),
                ("@Creativity", JsonFields.TakeString(agent, "creativity")),
                ("@ReplyLength", JsonFields.TakeString(agent, "length")),
                ("@ModelName", JsonFields.TakeString(agent, "model")),
                ("@Extra", JsonFields.Leftover(agent)),
                ("@RowHash", hash),
            };

            int agentId;
            if (row is not null)
            {
                agentId = row.Id;
                await db.ExecAsync("""
                    UPDATE dbo.Agents
                    SET Position = @Position, Name = @Name, Role = @Role, IsModerator = @IsModerator, Color = @Color,
                        Mark = @Mark, Voice = @Voice, Blurb = @Blurb, Instructions = @Instructions, Temper = @Temper,
                        Creativity = @Creativity, ReplyLength = @ReplyLength, ModelName = @ModelName, Extra = @Extra,
                        RowHash = @RowHash
                    WHERE UserId = @UserId AND AgentKey = @AgentKey;
                    DELETE FROM dbo.AgentTools  WHERE AgentId = @AgentId;
                    DELETE FROM dbo.AgentMemory WHERE AgentId = @AgentId;
                    """, [.. columns, ("@AgentId", agentId)]);
            }
            else
            {
                agentId = await db.InsertAsync("""
                    INSERT INTO dbo.Agents (UserId, AgentKey, Position, Name, Role, IsModerator, Color, Mark, Voice, Blurb,
                                            Instructions, Temper, Creativity, ReplyLength, ModelName, Extra, RowHash)
                    OUTPUT INSERTED.AgentId
                    VALUES (@UserId, @AgentKey, @Position, @Name, @Role, @IsModerator, @Color, @Mark, @Voice, @Blurb,
                            @Instructions, @Temper, @Creativity, @ReplyLength, @ModelName, @Extra, @RowHash)
                    """, columns);
            }
            saved[key] = agentId;

            await SaveTextListAsync(db, "dbo.AgentTools", "AgentId", agentId, "ToolName", tools);
            await SaveTextListAsync(db, "dbo.AgentMemory", "AgentId", agentId, "NoteText", memory);
        }

        // Agents the user deleted. Their places in councils go first (those foreign keys are NO ACTION).
        // The database trigger refuses if one of them is the Moderator, which rolls the whole save back.
        foreach (var (key, row) in stored)
        {
            if (!saved.ContainsKey(key))
            {
                await db.ExecAsync("""
                    DELETE FROM dbo.ChatAgents        WHERE AgentId = @AgentId;
                    DELETE FROM dbo.ProjectRoster     WHERE AgentId = @AgentId;
                    DELETE FROM dbo.UserDefaultRoster WHERE AgentId = @AgentId;
                    DELETE FROM dbo.Agents            WHERE AgentId = @AgentId;
                    """, ("@AgentId", row.Id));
            }
        }

        return saved;
    }

    /// <summary>Adds new projects, updates changed ones and deletes removed ones. Returns ProjectKey → ProjectId.</summary>
    private static async Task<Dictionary<string, int>> SaveProjectsAsync(
        Writer db, int userId, JsonArray projects, Dictionary<string, int> agentIds)
    {
        Dictionary<string, StoredRow> stored = await db.ReadStoredAsync(
            "SELECT ProjectKey, ProjectId, Position, RowHash FROM dbo.Projects WHERE UserId = @UserId", userId);

        var saved = new Dictionary<string, int>();
        int position = 0;
        foreach (JsonObject project in projects.OfType<JsonObject>())
        {
            int projectPosition = position++;
            byte[] hash = RowHash(project);
            string key = JsonFields.TakeString(project, "id") ?? "";

            stored.TryGetValue(key, out StoredRow? row);
            if (row is not null && row.HasHash(hash))
            {
                await db.SetPositionAsync("dbo.Projects", "ProjectId", row, projectPosition);
                saved[key] = row.Id;
                continue;
            }

            JsonArray roster = JsonFields.TakeArray(project, "roster");
            JsonArray files = JsonFields.TakeArray(project, "files");
            var columns = new (string, object?)[]
            {
                ("@UserId", userId), ("@ProjectKey", key), ("@Position", projectPosition),
                ("@Name", JsonFields.TakeString(project, "name") ?? ""),
                ("@Description", JsonFields.TakeString(project, "desc")),
                ("@Instructions", JsonFields.TakeString(project, "instructions")),
                ("@MemoryMode", JsonFields.TakeString(project, "memoryMode")),
                ("@UpdatedAt", JsonFields.TakeTime(project, "updated")),
                ("@Extra", JsonFields.Leftover(project)),
                ("@RowHash", hash),
            };

            int projectId;
            if (row is not null)
            {
                projectId = row.Id;
                await db.ExecAsync("""
                    UPDATE dbo.Projects
                    SET Position = @Position, Name = @Name, Description = @Description, Instructions = @Instructions,
                        MemoryMode = @MemoryMode, UpdatedAt = @UpdatedAt, Extra = @Extra, RowHash = @RowHash
                    WHERE ProjectId = @ProjectId;
                    DELETE FROM dbo.ProjectRoster WHERE ProjectId = @ProjectId;
                    DELETE FROM dbo.ProjectFiles  WHERE ProjectId = @ProjectId;
                    """, [.. columns, ("@ProjectId", projectId)]);
            }
            else
            {
                projectId = await db.InsertAsync("""
                    INSERT INTO dbo.Projects (UserId, ProjectKey, Position, Name, Description, Instructions, MemoryMode, UpdatedAt, Extra, RowHash)
                    OUTPUT INSERTED.ProjectId
                    VALUES (@UserId, @ProjectKey, @Position, @Name, @Description, @Instructions, @MemoryMode, @UpdatedAt, @Extra, @RowHash)
                    """, columns);
            }
            saved[key] = projectId;

            await SaveAgentListAsync(db, "dbo.ProjectRoster", "ProjectId", projectId, roster, agentIds);

            int filePosition = 0;
            foreach (JsonObject file in files.OfType<JsonObject>())
            {
                await db.ExecAsync("""
                    INSERT INTO dbo.ProjectFiles (ProjectId, Position, FileName, SizeText, Content, Extra)
                    VALUES (@ProjectId, @Position, @FileName, @SizeText, @Content, @Extra)
                    """,
                    ("@ProjectId", projectId), ("@Position", filePosition++),
                    ("@FileName", JsonFields.TakeString(file, "name") ?? ""),
                    ("@SizeText", JsonFields.TakeString(file, "size")),
                    ("@Content", JsonFields.TakeString(file, "text")),
                    ("@Extra", JsonFields.Leftover(file)));
            }
        }

        // Projects the user deleted. Their chats stay, without a project (Chats.ProjectId is NO ACTION).
        foreach (var (key, row) in stored)
        {
            if (!saved.ContainsKey(key))
            {
                await db.ExecAsync("""
                    UPDATE dbo.Chats SET ProjectId = NULL WHERE ProjectId = @ProjectId;
                    DELETE FROM dbo.Projects WHERE ProjectId = @ProjectId;
                    """, ("@ProjectId", row.Id));
            }
        }

        return saved;
    }

    /// <summary>Adds new chats, updates changed ones and deletes removed ones (with their messages).</summary>
    private static async Task SaveChatsAsync(
        Writer db, int userId, JsonArray chats, Dictionary<string, int> agentIds, Dictionary<string, int> projectIds)
    {
        Dictionary<string, StoredRow> stored = await db.ReadStoredAsync(
            "SELECT ChatKey, ChatId, Position, RowHash FROM dbo.Chats WHERE UserId = @UserId", userId);
        Dictionary<int, Dictionary<int, StoredRow>> storedMessages = await ReadStoredMessagesAsync(db, userId);

        var saved = new HashSet<string>();
        int position = 0;
        foreach (JsonObject chat in chats.OfType<JsonObject>())
        {
            int chatPosition = position++;
            // Messages are compared one by one below, so they are not part of the chat's own hash.
            JsonArray messages = JsonFields.TakeArray(chat, "messages");
            byte[] hash = RowHash(chat);
            string key = JsonFields.TakeString(chat, "id") ?? "";
            saved.Add(key);

            stored.TryGetValue(key, out StoredRow? row);
            int chatId;
            if (row is not null && row.HasHash(hash))
            {
                chatId = row.Id;
                await db.SetPositionAsync("dbo.Chats", "ChatId", row, chatPosition);
            }
            else
            {
                chatId = await SaveChatRowAsync(db, userId, key, chatPosition, chat, hash, row, agentIds, projectIds);
            }

            await SaveMessagesAsync(db, chatId, messages,
                storedMessages.GetValueOrDefault(chatId) ?? new Dictionary<int, StoredRow>());
        }

        // Chats the user deleted. Their messages, votes and files go with them (ON DELETE CASCADE).
        foreach (var (key, row) in stored)
        {
            if (!saved.Contains(key))
            {
                await db.ExecAsync("DELETE FROM dbo.Chats WHERE ChatId = @ChatId", ("@ChatId", row.Id));
            }
        }
    }

    /// <summary>Writes one chat's row, council and pinned memory. Returns its ChatId.</summary>
    private static async Task<int> SaveChatRowAsync(
        Writer db, int userId, string key, int position, JsonObject chat, byte[] hash, StoredRow? row,
        Dictionary<string, int> agentIds, Dictionary<string, int> projectIds)
    {
        string? projectKey = JsonFields.TakeString(chat, "project");
        int? projectId = projectKey != null && projectIds.TryGetValue(projectKey, out int id) ? id : null;
        JsonArray agents = JsonFields.TakeArray(chat, "agents");
        JsonArray memory = JsonFields.TakeArray(chat, "memory");
        var columns = new (string, object?)[]
        {
            ("@UserId", userId), ("@ChatKey", key), ("@Position", position), ("@ProjectId", projectId),
            ("@Title", JsonFields.TakeString(chat, "title")),
            ("@Mode", JsonFields.TakeString(chat, "mode")),
            ("@Rounds", JsonFields.TakeInt(chat, "rounds")),
            ("@Chatty", JsonFields.TakeString(chat, "chatty")),
            ("@Starred", JsonFields.TakeBool(chat, "starred")),
            ("@MemoryMode", JsonFields.TakeString(chat, "memoryMode")),
            ("@Summary", JsonFields.TakeString(chat, "summary")),
            ("@SummarisedUpTo", JsonFields.TakeInt(chat, "summarisedUpTo")),
            ("@UpdatedAt", JsonFields.TakeTime(chat, "updated")),
            ("@Extra", JsonFields.Leftover(chat)),
            ("@RowHash", hash),
        };

        int chatId;
        if (row is not null)
        {
            chatId = row.Id;
            await db.ExecAsync("""
                UPDATE dbo.Chats
                SET Position = @Position, ProjectId = @ProjectId, Title = @Title, Mode = @Mode, Rounds = @Rounds,
                    Chatty = @Chatty, Starred = @Starred, MemoryMode = @MemoryMode, Summary = @Summary,
                    SummarisedUpTo = @SummarisedUpTo, UpdatedAt = @UpdatedAt, Extra = @Extra, RowHash = @RowHash
                WHERE ChatId = @ChatId;
                DELETE FROM dbo.ChatAgents WHERE ChatId = @ChatId;
                DELETE FROM dbo.ChatMemory WHERE ChatId = @ChatId;
                """, [.. columns, ("@ChatId", chatId)]);
        }
        else
        {
            chatId = await db.InsertAsync("""
                INSERT INTO dbo.Chats (UserId, ChatKey, Position, ProjectId, Title, Mode, Rounds, Chatty, Starred,
                                       MemoryMode, Summary, SummarisedUpTo, UpdatedAt, Extra, RowHash)
                OUTPUT INSERTED.ChatId
                VALUES (@UserId, @ChatKey, @Position, @ProjectId, @Title, @Mode, @Rounds, @Chatty, @Starred,
                        @MemoryMode, @Summary, @SummarisedUpTo, @UpdatedAt, @Extra, @RowHash)
                """, columns);
        }

        await SaveAgentListAsync(db, "dbo.ChatAgents", "ChatId", chatId, agents, agentIds);
        await SaveTextListAsync(db, "dbo.ChatMemory", "ChatId", chatId, "NoteText", memory);
        return chatId;
    }

    /// <summary>
    /// Messages are matched by their place in the chat. Unchanged ones are skipped, a changed one is
    /// replaced (its votes and files go with it by cascade), and places past the end are deleted.
    /// In a normal save this writes only the newest message or two.
    /// </summary>
    private static async Task SaveMessagesAsync(Writer db, int chatId, JsonArray messages, Dictionary<int, StoredRow> stored)
    {
        int position = 0;
        foreach (JsonObject message in messages.OfType<JsonObject>())
        {
            int messagePosition = position++;
            byte[] hash = RowHash(message);

            stored.TryGetValue(messagePosition, out StoredRow? row);
            if (row is not null && row.HasHash(hash))
            {
                continue;
            }
            if (row is not null)
            {
                await db.ExecAsync("DELETE FROM dbo.Messages WHERE MessageId = @MessageId", ("@MessageId", row.Id));
            }
            await InsertMessageAsync(db, chatId, messagePosition, message, hash);
        }

        await db.ExecAsync("DELETE FROM dbo.Messages WHERE ChatId = @ChatId AND Position >= @Count",
            ("@ChatId", chatId), ("@Count", position));
    }

    private static async Task InsertMessageAsync(Writer db, int chatId, int position, JsonObject message, byte[] hash)
    {
        JsonArray votes = JsonFields.TakeArray(message, "votes");
        JsonArray files = JsonFields.TakeArray(message, "files");

        int messageId = await db.InsertAsync("""
            INSERT INTO dbo.Messages (ChatId, Position, MessageKey, MessageType, AgentKey, Body, GroupKey,
                                      ReplyToKey, Relation, Stance, SentAt, Extra, RowHash)
            OUTPUT INSERTED.MessageId
            VALUES (@ChatId, @Position, @MessageKey, @MessageType, @AgentKey, @Body, @GroupKey,
                    @ReplyToKey, @Relation, @Stance, @SentAt, @Extra, @RowHash)
            """,
            ("@ChatId", chatId), ("@Position", position),
            ("@MessageKey", JsonFields.TakeString(message, "id")),
            ("@MessageType", JsonFields.TakeString(message, "type")),
            ("@AgentKey", JsonFields.TakeString(message, "agent")),
            ("@Body", JsonFields.TakeString(message, "text")),
            ("@GroupKey", JsonFields.TakeString(message, "group")),
            ("@ReplyToKey", JsonFields.TakeString(message, "replyTo")),
            ("@Relation", JsonFields.TakeString(message, "rel")),
            ("@Stance", JsonFields.TakeString(message, "stance")),
            ("@SentAt", JsonFields.TakeTime(message, "time")),
            ("@Extra", JsonFields.Leftover(message)),
            ("@RowHash", hash));

        int votePosition = 0;
        foreach (JsonObject vote in votes.OfType<JsonObject>())
        {
            await db.ExecAsync("""
                INSERT INTO dbo.MessageVotes (MessageId, Position, AgentKey, Stance, Reason)
                VALUES (@MessageId, @Position, @AgentKey, @Stance, @Reason)
                """,
                ("@MessageId", messageId), ("@Position", votePosition++),
                ("@AgentKey", JsonFields.TakeString(vote, "agent")),
                ("@Stance", JsonFields.TakeString(vote, "stance")),
                ("@Reason", JsonFields.TakeString(vote, "why")));
        }

        int filePosition = 0;
        foreach (JsonObject file in files.OfType<JsonObject>())
        {
            await db.ExecAsync("""
                INSERT INTO dbo.MessageFiles (MessageId, Position, FileName, SizeText, Kind, Content)
                VALUES (@MessageId, @Position, @FileName, @SizeText, @Kind, @Content)
                """,
                ("@MessageId", messageId), ("@Position", filePosition++),
                ("@FileName", JsonFields.TakeString(file, "name") ?? ""),
                ("@SizeText", JsonFields.TakeString(file, "size")),
                ("@Kind", JsonFields.TakeString(file, "kind")),
                ("@Content", JsonFields.TakeString(file, "text")));
        }
    }

    /// <summary>The stored message rows of all the user's chats: ChatId → (Position → row).</summary>
    private static async Task<Dictionary<int, Dictionary<int, StoredRow>>> ReadStoredMessagesAsync(Writer db, int userId)
    {
        var byChat = new Dictionary<int, Dictionary<int, StoredRow>>();
        await using var command = db.Command("""
            SELECT m.ChatId, m.Position, m.MessageId, m.RowHash
            FROM dbo.Messages AS m JOIN dbo.Chats AS c ON c.ChatId = m.ChatId
            WHERE c.UserId = @UserId
            """, ("@UserId", userId));
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int chatId = reader.GetInt32(0);
            int position = reader.GetInt32(1);
            if (!byChat.TryGetValue(chatId, out var messages))
            {
                byChat[chatId] = messages = new Dictionary<int, StoredRow>();
            }
            messages[position] = new StoredRow(reader.GetInt32(2), position, reader.IsDBNull(3) ? null : (byte[])reader[3]);
        }
        return byChat;
    }

    /// <summary>
    /// SHA-256 of a row's JSON (without its "_" on-screen fields), with the keys sorted:
    /// the same content gives the same hash, whether the app built it or loaded it from here.
    /// </summary>
    private static byte[] RowHash(JsonObject row)
    {
        JsonFields.RemoveTemporary(row);
        return SHA256.HashData(Encoding.UTF8.GetBytes(SortedJson(row)));
    }

    private static string SortedJson(JsonNode? node) => node switch
    {
        JsonObject obj => "{" + string.Join(",", obj
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => JsonValue.Create(p.Key).ToJsonString() + ":" + SortedJson(p.Value))) + "}",
        JsonArray array => "[" + string.Join(",", array.Select(SortedJson)) + "]",
        _ => node?.ToJsonString() ?? "null",
    };

    /// <summary>
    /// Saves an ordered list of agent ids (a council) into one of the roster tables.
    /// Ids that no longer match an agent are skipped.
    /// </summary>
    private static async Task SaveAgentListAsync(
        Writer db, string table, string ownerColumn, int ownerId, JsonArray agentKeys, Dictionary<string, int> agentIds)
    {
        int position = 0;
        foreach (JsonNode? node in agentKeys)
        {
            if (JsonFields.AsString(node) is string key && agentIds.TryGetValue(key, out int agentId))
            {
                await db.ExecAsync(
                    $"INSERT INTO {table} ({ownerColumn}, Position, AgentId) VALUES (@OwnerId, @Position, @AgentId)",
                    ("@OwnerId", ownerId), ("@Position", position++), ("@AgentId", agentId));
            }
        }
    }

    /// <summary>Saves an ordered list of strings (tools or memory notes) for one owner row.</summary>
    private static async Task SaveTextListAsync(
        Writer db, string table, string ownerColumn, int ownerId, string textColumn, JsonArray items)
    {
        int position = 0;
        foreach (JsonNode? item in items)
        {
            await db.ExecAsync(
                $"INSERT INTO {table} ({ownerColumn}, Position, {textColumn}) VALUES (@OwnerId, @Position, @Text)",
                ("@OwnerId", ownerId), ("@Position", position++), ("@Text", JsonFields.AsString(item) ?? ""));
        }
    }

    // =====================================================================
    // Reading columns by name (NULL becomes null)
    // =====================================================================

    private static string? Str(SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetString(i);
    }

    private static int? Int(SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : reader.GetInt32(i);
    }

    private static bool Bool(SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return !reader.IsDBNull(i) && reader.GetBoolean(i);
    }

    /// <summary>A DATETIME2 column as JavaScript milliseconds.</summary>
    private static long? Time(SqlDataReader reader, string column)
    {
        int i = reader.GetOrdinal(column);
        return reader.IsDBNull(i) ? null : JsonFields.ToMilliseconds(reader.GetDateTime(i));
    }

    /// <summary>Runs commands inside the save transaction.</summary>
    private sealed class Writer
    {
        private readonly SqlConnection _connection;
        private readonly SqlTransaction _transaction;

        public Writer(SqlConnection connection, SqlTransaction transaction)
        {
            _connection = connection;
            _transaction = transaction;
        }

        public SqlCommand Command(string sql, params (string Name, object? Value)[] parameters) =>
            Database.Command(_connection, _transaction, sql, parameters);

        public async Task ExecAsync(string sql, params (string Name, object? Value)[] parameters)
        {
            await using var command = Command(sql, parameters);
            await command.ExecuteNonQueryAsync();
        }

        /// <summary>Runs an INSERT with OUTPUT INSERTED.&lt;Id&gt; and returns the new id.</summary>
        public async Task<int> InsertAsync(string sql, params (string Name, object? Value)[] parameters)
        {
            await using var command = Command(sql, parameters);
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }

        /// <summary>Reads Key, Id, Position, RowHash for one user's rows of a table, keyed by Key.</summary>
        public async Task<Dictionary<string, StoredRow>> ReadStoredAsync(string sql, int userId)
        {
            var rows = new Dictionary<string, StoredRow>();
            await using var command = Command(sql, ("@UserId", userId));
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows[reader.GetString(0)] = new StoredRow(
                    reader.GetInt32(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : (byte[])reader[3]);
            }
            return rows;
        }

        /// <summary>For an unchanged row: only its place in the list may have moved.</summary>
        public async Task SetPositionAsync(string table, string idColumn, StoredRow row, int position)
        {
            if (row.Position != position)
            {
                await ExecAsync($"UPDATE {table} SET Position = @Position WHERE {idColumn} = @Id",
                    ("@Position", position), ("@Id", row.Id));
            }
        }
    }

    /// <summary>What the database already has for one row: its id, its place in the list and its RowHash.</summary>
    private sealed record StoredRow(int Id, int Position, byte[]? Hash)
    {
        public bool HasHash(byte[] hash) => Hash is not null && Hash.AsSpan().SequenceEqual(hash);
    }
}
