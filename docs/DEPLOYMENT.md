# Deployment and second-PC setup

The checked-in defaults are intentionally local-only: the server listens on
`http://localhost:5080`, and the desktop app connects to that same address. On another
computer, `localhost` means that client computer, not the computer running the server.

## Server host

1. Install the .NET 8 runtime (or a newer .NET runtime; the server enables major roll
   forward), SQL Server connectivity, and the Windows WebView2 Runtime if this host also
   runs the desktop client.
2. Apply the database scripts in order using the backup and migration procedure described
   below. Configure `ConnectionStrings__Legatus` to the intended SQL Server and database.
   The Windows identity running the service must have only the database permissions it
   needs. If SQL Server is on another PC, allow the SQL port only between the app host and
   database host.
3. Set the listen address explicitly. For example, for private-network HTTP testing:

   ```powershell
   $env:ASPNETCORE_URLS = "http://0.0.0.0:5080"
   ```

   `ASPNETCORE_URLS` overrides the checked-in loopback `Urls` value. Allow inbound traffic
   through Windows Firewall only on the intended private/domain network and only from the
   client subnet. Do not expose this development HTTP setup to the public internet.
4. Use HTTPS for real accounts. Configure a trusted Kestrel certificate or terminate HTTPS
   at a properly configured reverse proxy. For direct Kestrel HTTPS, configure
   `Kestrel__Endpoints__Https__Url`, `Kestrel__Endpoints__Https__Certificate__Path`, and
   `Kestrel__Endpoints__Https__Certificate__Password` via the service environment/secret
   store. Keep certificate passwords and SQL credentials out of checked-in settings.
5. In Production, the server refuses to start unless Data Protection has both a persistent
   absolute key-ring directory and a certificate thumbprint:

   ```powershell
   $env:DataProtection__KeyRingPath = "D:\Legatus\protected-keys"
   $env:DataProtection__CertificateThumbprint = "<certificate-thumbprint>"
   ```

   Install that certificate with its private key in `Cert:\LocalMachine\My`, grant the
   service identity read access to the private key and write access to the key-ring
   directory, and restrict that directory to the service identity and administrators.
   Back up the key ring and certificate together. All app instances sharing authentication
   cookies or encrypted provider keys must use the same durable key ring and certificate.
6. Set other runtime settings through environment variables or a secret manager, for
   example `Admin__Email`, `Email__Host`, `Email__UserName`, `Email__Password`,
   `Email__From`, `Authentication__Google__ClientId`,
   `Authentication__Google__ClientSecret`, and `Billing__BankAccountNumber`.
7. Start the service and verify its actual `Now listening on:` address, then open
   `/api/ai/status` and `/` from a second computer before distributing the desktop client.

## Desktop client

Set `ServerUrl` in `src\Legatus.Desktop\appsettings.json` to the reachable server base URL,
for example `https://legatus.example.internal`. For a copied/published client, update the
`appsettings.json` beside the desktop executable (or rebuild so the configured file is
copied). Verify that the URL resolves from the client PC and that its certificate is
trusted. Do not use `localhost` for a remote server.

## SQL backup and migration 10

Before applying database migration 10 to an existing database, save a verified backup to
a protected location with sufficient disk space. Example for a local default SQL Server
instance, run in PowerShell as an account with SQL backup permissions:

```powershell
$backup = "D:\SQLBackups\Legatus-before-migration-10-$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
sqlcmd -S localhost -d master -E -b -Q "BACKUP DATABASE [Legatus] TO DISK = N'$backup' WITH COPY_ONLY, INIT, CHECKSUM, STATS = 10; RESTORE VERIFYONLY FROM DISK = N'$backup' WITH CHECKSUM;"
if ($LASTEXITCODE -ne 0) { throw "Backup or backup verification failed; do not apply migration 10." }
```

For SQL Express use `-S localhost\SQLEXPRESS`; choose a backup path writable by the SQL
Server service account. This command was prepared for review and has not been run.

Exact contents of `database\10_login_lockout.sql`:

```sql
USE Legatus;
GO

IF COL_LENGTH('dbo.Users', 'FailedLoginAttempts') IS NULL
    ALTER TABLE dbo.Users ADD FailedLoginAttempts INT NOT NULL
        CONSTRAINT DF_Users_FailedLoginAttempts DEFAULT (0);
GO
```

Migration 10 has not been applied to the existing `Legatus` database. Do not run it until
the backup succeeds and the database owner explicitly approves.

## Integration tests

The server integration tests run against a newly created, uniquely named database and drop
only that database when complete. They refuse to start unless
`LEGATUS_TEST_SQL_CONNECTION_STRING` has `Database=master`; never point it at the existing
application database. The SQL login must be permitted to create and drop databases.

```powershell
$env:LEGATUS_TEST_SQL_CONNECTION_STRING = "Server=localhost;Database=master;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test Legatus.sln -c Release
```

When SQL Server is not configured, those integration tests are reported as skipped. The
test fixture applies migrations 02 through 10 only to its disposable database, provides
email through a local in-memory test double, and uses a temporary isolated Data Protection
key ring.

## Second-PC verification checklist

- [ ] Confirm server and client PC clocks, DNS/name resolution, and network reachability.
- [ ] Confirm server URL is bound to the intended interface; check Windows Firewall scope.
- [ ] Confirm HTTPS certificate trust and that no client configuration still points to localhost.
- [ ] Confirm server runtime and Windows service account permissions (SQL, key-ring directory,
      certificate private key, log/output directories).
- [ ] Confirm the configured SQL instance/database and verified backup; do not run migration
      10 without explicit approval.
- [ ] Sign up and verify a test account using the configured email provider; check password
      reset and lockout/admin approval with test accounts.
- [ ] Verify admin dashboard access, provider-key add/read-status/remove, and billing evidence
      submit/review using test data.
- [ ] Restart the server and verify authentication cookies/provider keys remain usable,
      demonstrating key-ring persistence.
- [ ] Install/run the desktop client and verify navigation, login, state save/load, microphone
      permissions if applicable, and its configured API server URL.
