using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Auth;

/// <summary>The "Email" section of appsettings.json (an SMTP server, e.g. Gmail with an app password).</summary>
public sealed class EmailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(From);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}

/// <summary>
/// Sends plain-text emails over SMTP with STARTTLS (port 587).
/// While developing without an SMTP server, the email is written to the server log instead.
/// </summary>
public sealed class EmailSender : IEmailSender
{
    private readonly EmailOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, ILogger<EmailSender> logger)
    {
        _options = options.Value;
        _environment = environment;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (!_options.IsConfigured)
        {
            if (!_environment.IsDevelopment())
            {
                throw new InvalidOperationException("Email is not set up. Fill in the \"Email\" section of appsettings.json.");
            }
            _logger.LogWarning("Email is not set up, so it is shown here instead. To {To}: {Subject} — {Body}", to, subject, body);
            return;
        }

        using var message = new MailMessage(_options.From, to, subject, body);
        using var client = new SmtpClient(_options.Host, _options.Port) { EnableSsl = true };
        if (!string.IsNullOrWhiteSpace(_options.UserName))
        {
            client.Credentials = new NetworkCredential(_options.UserName, _options.Password);
        }
        await client.SendMailAsync(message, cancellationToken);
    }
}
