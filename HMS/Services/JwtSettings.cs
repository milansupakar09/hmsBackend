namespace HMS.Services
{
    // Bound from the "Jwt" section of appsettings
    public class JwtSettings
    {
        public string Issuer { get; set; } = "HMS";
        public string Audience { get; set; } = "HMS.Client";

        // At least 32 characters. Keep it out of source control in production
        // (user-secrets or an environment variable: Jwt__Key).
        public string Key { get; set; } = string.Empty;

        public int ExpiryMinutes { get; set; } = 60;
    }
}
