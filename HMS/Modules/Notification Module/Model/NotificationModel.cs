using HMS.Models.BaseObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Notification_Objects
{
    public enum NotificationChannel
    {
        InApp,   // shown in the app to a user with a login (staff or guest)
        Email,
        Sms
    }

    public enum NotificationStatus
    {
        Pending,  // waiting for the dispatcher (email / SMS)
        Sending,  // picked up by the dispatcher
        Sent,     // delivered (in-app notifications are "Sent" as soon as they're created)
        Failed    // gave up after the maximum attempts
    }

    // One message to one recipient on one channel. Rows are written in the same request as the
    // business change (outbox pattern); a background worker sends email/SMS with retries.
    public class NotificationModel : BaseObject
    {
        public NotificationChannel Channel { get; set; }
        public string Event { get; set; } = string.Empty;      // "BookingConfirmed", "RoomNeedsCleaning", ...

        public int? UserId { get; set; }                       // in-app recipient
        public int? CustomerId { get; set; }                   // guest it's about / sent to
        public string? To { get; set; }                        // email address or phone number

        public string Subject { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;       // plain text (in-app, SMS, email text part)
        public string? HtmlBody { get; set; }                  // email HTML part

        // What it's about, e.g. ("Booking", 12): used for links and to avoid duplicate reminders
        public string? RelatedType { get; set; }
        public int? RelatedId { get; set; }

        public NotificationStatus Status { get; set; } = NotificationStatus.Pending;
        public int Attempts { get; set; }
        public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;
        public string? LastError { get; set; }

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
        public DateTime? SentOn { get; set; }
        public DateTime? ReadOn { get; set; }                  // in-app only
    }

    public class NotificationConfiguration : IEntityTypeConfiguration<NotificationModel>
    {
        public void Configure(EntityTypeBuilder<NotificationModel> b)
        {
            b.ToTable("Notifications");
            b.Property(x => x.Channel).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.Event).IsRequired().HasMaxLength(50);
            b.Property(x => x.To).HasMaxLength(256);
            b.Property(x => x.Subject).IsRequired().HasMaxLength(200);
            b.Property(x => x.Body).IsRequired();
            b.Property(x => x.RelatedType).HasMaxLength(30);
            b.Property(x => x.LastError).HasMaxLength(500);

            b.HasIndex(x => new { x.Status, x.NextAttemptAt });   // dispatcher queue
            b.HasIndex(x => new { x.UserId, x.ReadOn });          // "my notifications" / unread count
            b.HasIndex(x => new { x.Event, x.RelatedType, x.RelatedId });
        }
    }
}
