namespace HMS.Services.Notifications
{
    // "Notifications" section of appsettings.json
    public class NotificationSettings
    {
        public bool EmailEnabled { get; set; } = true;
        public bool SmsEnabled { get; set; } = false;       // turn on once an SMS provider is plugged in

        public int DispatchIntervalSeconds { get; set; } = 15;
        public int BatchSize { get; set; } = 20;
        public int MaxAttempts { get; set; } = 5;

        // Wait before retry 1, 2, 3...; the last value repeats. (No initial items: the binder would append.)
        public List<int> RetryDelaysSeconds { get; set; } = new();
        public IReadOnlyList<int> EffectiveRetryDelays => RetryDelaysSeconds.Count > 0 ? RetryDelaysSeconds : new List<int> { 60, 300, 900, 3600 };

        // Daily reminder to Accountants: supplier bills whose 180-day ITC payment deadline is this close
        public int SupplierPaymentReminderDays { get; set; } = 7;
    }

    // "Email" section of appsettings.json
    public class EmailSettings
    {
        // Pickup = write .eml files to PickupDirectory (development, nothing is sent)
        // Smtp   = send through Host/Port
        // Log    = only write to the log
        public string Mode { get; set; } = "Pickup";
        public string PickupDirectory { get; set; } = "App_Data/mail-outbox";

        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public bool EnableSsl { get; set; } = true;
        public string? Username { get; set; }
        public string? Password { get; set; }                // keep in user-secrets / environment, not appsettings

        public string FromAddress { get; set; } = "no-reply@hotel.local";
        public string FromName { get; set; } = "Hotel";
    }
}
