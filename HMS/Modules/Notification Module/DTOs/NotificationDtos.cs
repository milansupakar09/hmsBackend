using System.ComponentModel.DataAnnotations;

namespace HMS.Modules.Notification_Objects.DTOs
{
    // What a notification says. Text is used in-app, for SMS and as the email's plain-text part.
    public record NotificationMessage(string Subject, string Text, string? Html = null, string? SmsText = null);

    public class NotificationResponseDto
    {
        public int Id { get; set; }
        public string Channel { get; set; } = string.Empty;
        public string Event { get; set; } = string.Empty;
        public string? To { get; set; }
        public int? UserId { get; set; }
        public int? CustomerId { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? RelatedType { get; set; }
        public int? RelatedId { get; set; }
        public string Status { get; set; } = string.Empty;
        public int Attempts { get; set; }
        public string? LastError { get; set; }
        public DateTime CreatedOn { get; set; }
        public DateTime? SentOn { get; set; }
        public DateTime? ReadOn { get; set; }
        public bool IsRead => ReadOn.HasValue;
    }

    // GET api/notifications (admin) filters
    public class NotificationQuery
    {
        public NotificationChannel? Channel { get; set; }
        public NotificationStatus? Status { get; set; }
        public string? Event { get; set; }
        public int? CustomerId { get; set; }
        public DateTime? From { get; set; }
        [Range(1, 500)] public int Take { get; set; } = 100;
    }

    // POST api/notifications/test-email
    public class TestEmailDto
    {
        [Required, EmailAddress] public string To { get; set; } = string.Empty;
    }

    public static class NotificationMappings
    {
        public static NotificationResponseDto ToResponse(this NotificationModel n) => new()
        {
            Id = n.Id,
            Channel = n.Channel.ToString(),
            Event = n.Event,
            To = n.To,
            UserId = n.UserId,
            CustomerId = n.CustomerId,
            Subject = n.Subject,
            Body = n.Body,
            RelatedType = n.RelatedType,
            RelatedId = n.RelatedId,
            Status = n.Status.ToString(),
            Attempts = n.Attempts,
            LastError = n.LastError,
            CreatedOn = n.CreatedOn,
            SentOn = n.SentOn,
            ReadOn = n.ReadOn
        };
    }
}
