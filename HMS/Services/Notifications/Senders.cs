using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace HMS.Services.Notifications
{
    public interface IEmailSender
    {
        Task SendAsync(string to, string subject, string textBody, string? htmlBody, CancellationToken ct);
    }

    public interface ISmsSender
    {
        Task SendAsync(string phone, string message, CancellationToken ct);
    }

    // Email through System.Net.Mail. Mode "Pickup" writes .eml files instead of sending (open them in Outlook/Thunderbird).
    public class EmailSender : IEmailSender
    {
        private readonly EmailSettings _settings;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(IOptions<EmailSettings> settings, IWebHostEnvironment env, ILogger<EmailSender> logger)
        {
            _settings = settings.Value;
            _env = env;
            _logger = logger;
        }

        public async Task SendAsync(string to, string subject, string textBody, string? htmlBody, CancellationToken ct)
        {
            if (_settings.Mode.Equals("Log", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Email (log only) to {To}: {Subject}", to, subject);
                return;
            }

            using var message = new MailMessage
            {
                From = new MailAddress(_settings.FromAddress, _settings.FromName),
                Subject = subject,
                Body = textBody,
                IsBodyHtml = false
            };
            message.To.Add(to);
            if (htmlBody is not null)
                message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, null, "text/html"));

            using var client = new SmtpClient();
            if (_settings.Mode.Equals("Pickup", StringComparison.OrdinalIgnoreCase))
            {
                var dir = Path.IsPathRooted(_settings.PickupDirectory)
                    ? _settings.PickupDirectory
                    : Path.Combine(_env.ContentRootPath, _settings.PickupDirectory);
                Directory.CreateDirectory(dir);
                client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                client.PickupDirectoryLocation = dir;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(_settings.Host))
                    throw new InvalidOperationException("Email:Host is not set.");
                client.Host = _settings.Host;
                client.Port = _settings.Port;
                client.EnableSsl = _settings.EnableSsl;
                if (!string.IsNullOrEmpty(_settings.Username))
                    client.Credentials = new NetworkCredential(_settings.Username, _settings.Password);
            }

            await client.SendMailAsync(message, ct);
        }
    }

    // Placeholder until an SMS provider (MSG91, Twilio, ...) is chosen: implement ISmsSender and register it instead.
    public class LogSmsSender : ISmsSender
    {
        private readonly ILogger<LogSmsSender> _logger;
        public LogSmsSender(ILogger<LogSmsSender> logger) => _logger = logger;

        public Task SendAsync(string phone, string message, CancellationToken ct)
        {
            _logger.LogInformation("SMS (log only) to {Phone}: {Message}", phone, message);
            return Task.CompletedTask;
        }
    }
}
