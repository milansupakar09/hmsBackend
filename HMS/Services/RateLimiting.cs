using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace HMS.Services
{
    // Values come from the "RateLimiting" section of appsettings.json
    public class RateLimitSettings
    {
        // Every endpoint: requests per window, per signed-in user (or per IP when anonymous)
        public int GlobalPermitLimit { get; set; } = 100;
        public int GlobalWindowSeconds { get; set; } = 60;

        // POST api/auth/login: attempts per window, per IP (slows down password guessing)
        public int LoginPermitLimit { get; set; } = 5;
        public int LoginWindowSeconds { get; set; } = 60;
    }

    public static class RateLimitPolicies
    {
        // Use with [EnableRateLimiting(RateLimitPolicies.Login)]
        public const string Login = "login";

        public static IServiceCollection AddHmsRateLimiting(this IServiceCollection services, IConfiguration config)
        {
            var settings = config.GetSection("RateLimiting").Get<RateLimitSettings>() ?? new RateLimitSettings();

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Applies to every request. Sliding window = no burst allowed right at a window boundary.
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    RateLimitPartition.GetSlidingWindowLimiter(GetClientKey(context), _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = settings.GlobalPermitLimit,
                        Window = TimeSpan.FromSeconds(settings.GlobalWindowSeconds),
                        SegmentsPerWindow = 6,
                        QueueLimit = 0
                    }));

                // Extra, stricter limit on login, always per IP (the caller isn't signed in yet)
                options.AddPolicy(Login, context =>
                    RateLimitPartition.GetFixedWindowLimiter("ip:" + GetIp(context), _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.LoginPermitLimit,
                        Window = TimeSpan.FromSeconds(settings.LoginWindowSeconds),
                        QueueLimit = 0
                    }));

                options.OnRejected = async (context, ct) =>
                {
                    var http = context.HttpContext;

                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                        http.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

                    http.RequestServices.GetRequiredService<ILogger<RateLimitSettings>>()
                        .LogWarning("Rate limit hit by {Client} on {Path}", GetClientKey(http), http.Request.Path);

                    await http.Response.WriteAsJsonAsync(new { Message = "Too many requests. Please wait and try again." }, ct);
                };
            });

            return services;
        }

        // Signed-in users get their own bucket (so users behind one office IP don't share it);
        // anonymous callers are grouped by IP
        private static string GetClientKey(HttpContext context)
        {
            var userId = context.User.FindFirst(TokenService.UserIdClaim)?.Value;
            return userId is not null ? "user:" + userId : "ip:" + GetIp(context);
        }

        private static string GetIp(HttpContext context) =>
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
