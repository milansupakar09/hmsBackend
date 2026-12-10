using HMS.Data;
using HMS.Modules.Notification_Objects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HMS.Services.Notifications
{
    // Background worker:
    //  - every few seconds sends pending email/SMS notifications, retrying with back-off, giving up after MaxAttempts
    //  - once a day queues reminders (supplier bills close to the 180-day ITC payment deadline)
    // Rows are claimed with UPDLOCK + READPAST, so two app instances never send the same message.
    public class NotificationDispatcher : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly NotificationSettings _settings;
        private readonly TimeProvider _time;
        private readonly ILogger<NotificationDispatcher> _logger;
        private DateOnly _lastDailyRun;

        public NotificationDispatcher(IServiceScopeFactory scopes, IOptions<NotificationSettings> settings, TimeProvider time, ILogger<NotificationDispatcher> logger)
        {
            _scopes = scopes;
            _settings = settings.Value;
            _time = time;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await RecoverStuckAsync(stoppingToken);

            var interval = TimeSpan.FromSeconds(Math.Max(1, _settings.DispatchIntervalSeconds));
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    while (await DispatchBatchAsync(stoppingToken) == _settings.BatchSize) { } // drain a backlog quickly

                    var today = DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
                    if (today != _lastDailyRun)
                    {
                        await DailyRemindersAsync(today, stoppingToken);
                        _lastDailyRun = today;
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // e.g. database not reachable yet: try again next round
                    _logger.LogWarning(ex, "Notification dispatcher round failed");
                }

                try { await Task.Delay(interval, _time, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        // Messages left "Sending" by a crash go back in the queue
        private async Task RecoverStuckAsync(CancellationToken ct)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var n = await db.Notifications.Where(x => x.Status == NotificationStatus.Sending)
                                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, NotificationStatus.Pending), ct);
                if (n > 0) _logger.LogInformation("Re-queued {Count} notification(s) interrupted while sending", n);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not re-queue interrupted notifications (database not ready?)");
            }
        }

        private async Task<int> DispatchBatchAsync(CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            var sms = scope.ServiceProvider.GetRequiredService<ISmsSender>();
            var now = DateTime.UtcNow;

            // 1. Claim a batch (short transaction)
            List<NotificationModel> batch;
            await using (var tx = await db.Database.BeginTransactionAsync(ct))
            {
                batch = await db.Notifications
                    .FromSqlInterpolated($@"SELECT TOP ({_settings.BatchSize}) * FROM Notifications WITH (UPDLOCK, READPAST, ROWLOCK)
                                            WHERE Status = 'Pending' AND NextAttemptAt <= {now} ORDER BY Id")
                    .ToListAsync(ct);
                foreach (var n in batch) n.Status = NotificationStatus.Sending;
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            if (batch.Count == 0) return 0;

            // 2. Send each one outside the transaction
            var delays = _settings.EffectiveRetryDelays;
            foreach (var n in batch)
            {
                try
                {
                    switch (n.Channel)
                    {
                        case NotificationChannel.Email:
                            await email.SendAsync(n.To!, n.Subject, n.Body, n.HtmlBody, ct);
                            break;
                        case NotificationChannel.Sms:
                            await sms.SendAsync(n.To!, n.Body, ct);
                            break;
                    }
                    n.Status = NotificationStatus.Sent;
                    n.SentOn = DateTime.UtcNow;
                    n.LastError = null;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    n.Attempts++;
                    n.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                    if (n.Attempts >= _settings.MaxAttempts)
                    {
                        n.Status = NotificationStatus.Failed;
                        _logger.LogWarning("Notification {Id} ({Channel} to {To}) failed for good: {Error}", n.Id, n.Channel, n.To, n.LastError);
                    }
                    else
                    {
                        n.Status = NotificationStatus.Pending;
                        n.NextAttemptAt = DateTime.UtcNow.AddSeconds(delays[Math.Min(n.Attempts - 1, delays.Count - 1)]);
                    }
                }
            }
            await db.SaveChangesAsync(ct);

            var sent = batch.Count(n => n.Status == NotificationStatus.Sent);
            _logger.LogInformation("Notifications dispatched: {Sent} sent, {Other} to retry or failed", sent, batch.Count - sent);
            return batch.Count;
        }

        // Supplier bills with ITC whose 180-day payment deadline is near: remind accountants and managers (once per bill)
        private async Task DailyRemindersAsync(DateOnly today, CancellationToken ct)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var notify = scope.ServiceProvider.GetRequiredService<INotificationService>();
            var templates = scope.ServiceProvider.GetRequiredService<NotificationTemplates>();

            var horizon = today.AddDays(_settings.SupplierPaymentReminderDays);
            var earliestBillDate = today.AddDays(-180);
            var latestBillDate = horizon.AddDays(-180);

            var bills = await db.PurchaseBills.AsNoTracking().Include(b => b.Supplier)
                .Where(b => b.PaidDate == null && b.SupplierGstin != null && b.IgstAmount + b.CgstAmount + b.SgstAmount > 0
                            && b.BillDate >= earliestBillDate && b.BillDate <= latestBillDate)
                .ToListAsync(ct);

            foreach (var b in bills)
            {
                var already = await db.Notifications.AnyAsync(n => n.Event == NotificationEvents.SupplierPaymentDue
                                                                && n.RelatedType == "PurchaseBill" && n.RelatedId == b.Id, ct);
                if (already) continue;

                var message = templates.SupplierPaymentDue(b.Supplier.Name, b.BillNumber, b.PaymentDeadline, b.TotalAmount);
                await notify.NotifyRoleAsync("Accountant", NotificationEvents.SupplierPaymentDue, message, "PurchaseBill", b.Id, ct);
                await notify.NotifyRoleAsync("Manager", NotificationEvents.SupplierPaymentDue, message, "PurchaseBill", b.Id, ct);
            }

            if (bills.Count > 0)
                _logger.LogInformation("Daily reminders: {Count} supplier bill(s) near the 180-day deadline checked", bills.Count);
        }
    }
}
