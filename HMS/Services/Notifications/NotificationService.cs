using HMS.Modules.Notification_Objects;
using HMS.Modules.Notification_Objects.DTOs;
using HMS.Modules.Security_Objects;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services.Notifications
{
    public interface INotificationService
    {
        // To a guest: email (if they have an address), in-app (if they have a login), SMS (if enabled).
        // buildForName gets the guest's name and returns the message.
        Task NotifyCustomerAsync(int customerId, string evt, Func<string, NotificationMessage> buildForName, string? relatedType = null, int? relatedId = null, CancellationToken ct = default);

        // To every active user in a role (in-app, plus email if the user has one)
        Task NotifyRoleAsync(string role, string evt, NotificationMessage message, string? relatedType = null, int? relatedId = null, CancellationToken ct = default);

        // In-app inbox of the signed-in user
        Task<List<NotificationResponseDto>> GetMineAsync(int userId, bool unreadOnly, int take, CancellationToken ct = default);
        Task<int> UnreadCountAsync(int userId, CancellationToken ct = default);
        Task<bool> MarkReadAsync(int userId, int id, CancellationToken ct = default);
        Task<int> MarkAllReadAsync(int userId, CancellationToken ct = default);

        // Admin
        Task<List<NotificationResponseDto>> GetAllAsync(NotificationQuery query, CancellationToken ct = default);
        Task<NotificationResponseDto?> RetryAsync(int id, CancellationToken ct = default);
        Task<NotificationResponseDto> QueueTestEmailAsync(string to, CancellationToken ct = default);
    }

    // Writes notification rows (outbox). Email/SMS are sent later by NotificationDispatcher.
    // A failure here is logged and never breaks the booking/payment that triggered it.
    public class NotificationService : INotificationService
    {
        private readonly IDbContextService _db;
        private readonly UserManager<ApplicationUser> _users;
        private readonly NotificationSettings _settings;
        private readonly NotificationTemplates _templates;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(IDbContextService db, UserManager<ApplicationUser> users, IOptions<NotificationSettings> settings,
                                   NotificationTemplates templates, ILogger<NotificationService> logger)
        {
            _db = db;
            _users = users;
            _settings = settings.Value;
            _templates = templates;
            _logger = logger;
        }

        public async Task NotifyCustomerAsync(int customerId, string evt, Func<string, NotificationMessage> buildForName, string? relatedType = null, int? relatedId = null, CancellationToken ct = default)
        {
            try
            {
                var c = await _db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == customerId, ct);
                if (c is null) return;
                var message = buildForName(c.Name);

                var rows = new List<NotificationModel>();
                if (c.UserId is int userId)
                    rows.Add(InApp(userId, evt, message, relatedType, relatedId, customerId));
                if (_settings.EmailEnabled && !string.IsNullOrWhiteSpace(c.Email))
                    rows.Add(Queued(NotificationChannel.Email, c.Email, evt, message, relatedType, relatedId, customerId));
                if (_settings.SmsEnabled && !string.IsNullOrWhiteSpace(c.PhoneNumber))
                    rows.Add(Queued(NotificationChannel.Sms, c.PhoneNumber, evt, message with { Text = message.SmsText ?? message.Text }, relatedType, relatedId, customerId));

                await SaveAsync(rows, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not queue {Event} for customer {CustomerId}", evt, customerId);
            }
        }

        public async Task NotifyRoleAsync(string role, string evt, NotificationMessage message, string? relatedType = null, int? relatedId = null, CancellationToken ct = default)
        {
            try
            {
                var users = (await _users.GetUsersInRoleAsync(role)).Where(u => u.IsActive).ToList();
                var rows = new List<NotificationModel>();
                foreach (var u in users)
                {
                    rows.Add(InApp(u.Id, evt, message, relatedType, relatedId, null));
                    if (_settings.EmailEnabled && !string.IsNullOrWhiteSpace(u.Email))
                        rows.Add(Queued(NotificationChannel.Email, u.Email, evt, message, relatedType, relatedId, null, u.Id));
                }
                await SaveAsync(rows, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not queue {Event} for role {Role}", evt, role);
            }
        }

        private static NotificationModel InApp(int userId, string evt, NotificationMessage m, string? type, int? id, int? customerId) => new()
        {
            Channel = NotificationChannel.InApp,
            Event = evt,
            UserId = userId,
            CustomerId = customerId,
            Subject = Trim(m.Subject, 200),
            Body = m.Text,
            RelatedType = type,
            RelatedId = id,
            Status = NotificationStatus.Sent,   // delivered by being stored
            SentOn = DateTime.UtcNow
        };

        private static NotificationModel Queued(NotificationChannel channel, string to, string evt, NotificationMessage m,
                                                string? type, int? id, int? customerId, int? userId = null) => new()
        {
            Channel = channel,
            Event = evt,
            To = to,
            UserId = userId,
            CustomerId = customerId,
            Subject = Trim(m.Subject, 200),
            Body = m.Text,
            HtmlBody = channel == NotificationChannel.Email ? m.Html : null,
            RelatedType = type,
            RelatedId = id
        };

        // Saves only the notification rows; if that fails they're dropped so the caller's work isn't affected
        private async Task SaveAsync(List<NotificationModel> rows, CancellationToken ct)
        {
            if (rows.Count == 0) return;
            _db.Notifications.AddRange(rows);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch
            {
                foreach (var r in rows)
                    _db.Notifications.Entry(r).State = EntityState.Detached;
                throw;
            }
        }

        private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];

        // ---------- In-app inbox ----------

        public async Task<List<NotificationResponseDto>> GetMineAsync(int userId, bool unreadOnly, int take, CancellationToken ct = default) =>
            (await _db.Notifications.AsNoTracking()
                .Where(n => n.Channel == NotificationChannel.InApp && n.UserId == userId && (!unreadOnly || n.ReadOn == null))
                .OrderByDescending(n => n.Id).Take(Math.Clamp(take, 1, 200)).ToListAsync(ct))
            .Select(n => n.ToResponse()).ToList();

        public Task<int> UnreadCountAsync(int userId, CancellationToken ct = default) =>
            _db.Notifications.CountAsync(n => n.Channel == NotificationChannel.InApp && n.UserId == userId && n.ReadOn == null, ct);

        public async Task<bool> MarkReadAsync(int userId, int id, CancellationToken ct = default)
        {
            var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId && x.Channel == NotificationChannel.InApp, ct);
            if (n is null) return false;
            n.ReadOn ??= DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return true;
        }

        public Task<int> MarkAllReadAsync(int userId, CancellationToken ct = default) =>
            _db.Notifications
                .Where(n => n.Channel == NotificationChannel.InApp && n.UserId == userId && n.ReadOn == null)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadOn, DateTime.UtcNow), ct);

        // ---------- Admin ----------

        public async Task<List<NotificationResponseDto>> GetAllAsync(NotificationQuery q, CancellationToken ct = default)
        {
            var query = _db.Notifications.AsNoTracking().AsQueryable();
            if (q.Channel is not null) query = query.Where(n => n.Channel == q.Channel);
            if (q.Status is not null) query = query.Where(n => n.Status == q.Status);
            if (!string.IsNullOrWhiteSpace(q.Event)) query = query.Where(n => n.Event == q.Event);
            if (q.CustomerId is not null) query = query.Where(n => n.CustomerId == q.CustomerId);
            if (q.From is not null) query = query.Where(n => n.CreatedOn >= q.From);
            return (await query.OrderByDescending(n => n.Id).Take(Math.Clamp(q.Take, 1, 500)).ToListAsync(ct))
                .Select(n => n.ToResponse()).ToList();
        }

        public async Task<NotificationResponseDto?> RetryAsync(int id, CancellationToken ct = default)
        {
            var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (n is null) return null;
            if (n.Channel == NotificationChannel.InApp)
                throw new InvalidOperationException("In-app notifications are delivered when created; nothing to retry.");
            if (n.Status != NotificationStatus.Failed)
                throw new InvalidOperationException($"Only failed notifications can be retried (this one is {n.Status}).");

            n.Status = NotificationStatus.Pending;
            n.Attempts = 0;
            n.NextAttemptAt = DateTime.UtcNow;
            n.LastError = null;
            await _db.SaveChangesAsync(ct);
            return n.ToResponse();
        }

        public async Task<NotificationResponseDto> QueueTestEmailAsync(string to, CancellationToken ct = default)
        {
            var row = Queued(NotificationChannel.Email, to, NotificationEvents.Test, _templates.Test(), null, null, null);
            _db.Notifications.Add(row);
            await _db.SaveChangesAsync(ct);
            return row.ToResponse();
        }
    }
}
