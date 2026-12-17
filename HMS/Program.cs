using System.Text;
using HMS.Data;
using HMS.Modules.Security_Objects;
using HMS.Services;
using HMS.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Swagger groups = the "X Module" folder each controller lives in (read once from the debug symbols)
var moduleFolders = new HMS.Controllers.ModuleFolders(typeof(Program).Assembly);
builder.Services.AddControllers(options => options.Conventions.Add(new HMS.Controllers.ModuleFolderConvention(moduleFolders)));
builder.Services.AddSingleton(typeof(ILoggerService<>), typeof(LoggerService<>));


// Register image service
builder.Services.AddScoped<IHotelRoomImageService,HotelRoomImageService>();
// Secrets (connection string, Jwt:Key, SeedAdmin:Password) are NOT in appsettings:
//   development -> user-secrets:   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "..."
//   servers     -> environment:    ConnectionStrings__DefaultConnection, Jwt__Key, SeedAdmin__Password
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
//if (string.IsNullOrWhiteSpace(connectionString))
//    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not set. Use user-secrets in development or the ConnectionStrings__DefaultConnection environment variable on a server.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

// Resolve the interface to the same scoped instance
builder.Services.AddScoped<IDbContextService>(sp => sp.GetRequiredService<AppDbContext>());
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IBedRoomService, BedRoomService>();
builder.Services.AddScoped<IMeetingHallService, MeetingHallService>();
builder.Services.AddScoped<IPartyHallService, PartyHallService>();
builder.Services.AddScoped<IRestaurantService, RestaurantService>();
builder.Services.AddScoped<IRestaurantOperationsService, RestaurantOperationsService>();   // menu, tables, orders, kitchen
builder.Services.Configure<RestaurantSettings>(builder.Configuration.GetSection("Restaurant"));
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.Configure<GstSettings>(builder.Configuration.GetSection("Gst"));
builder.Services.AddSingleton<BookingPricing>(); // GST + discount maths
builder.Services.Configure<InvoiceSettings>(builder.Configuration.GetSection("Invoice"));
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<ICreditNoteService, CreditNoteService>();
builder.Services.AddScoped<IDebitNoteService, DebitNoteService>();
builder.Services.Configure<ChargeSettings>(builder.Configuration.GetSection("Charges"));
builder.Services.AddScoped<IChargeService, ChargeService>();
builder.Services.AddScoped<IGstReturnService, GstReturnService>();
builder.Services.AddScoped<IPurchaseService, PurchaseService>();

// Notifications: rows are queued in the database (outbox) and sent by a background worker with retries
builder.Services.Configure<HMS.Services.Notifications.NotificationSettings>(builder.Configuration.GetSection("Notifications"));
builder.Services.Configure<HMS.Services.Notifications.EmailSettings>(builder.Configuration.GetSection("Email"));
builder.Services.AddSingleton<HMS.Services.Notifications.NotificationTemplates>();
builder.Services.AddScoped<HMS.Services.Notifications.INotificationService, HMS.Services.Notifications.NotificationService>();
builder.Services.AddSingleton<HMS.Services.Notifications.IEmailSender, HMS.Services.Notifications.EmailSender>();
builder.Services.AddSingleton<HMS.Services.Notifications.ISmsSender, HMS.Services.Notifications.LogSmsSender>(); // swap for a real SMS provider
builder.Services.AddHostedService<HMS.Services.Notifications.NotificationDispatcher>();
builder.Services.AddSingleton(TimeProvider.System); // "today" for bookings; swap in tests

// ---- Security: JWT authentication + role-based authorization ----
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwt = jwtSection.Get<JwtSettings>() ?? new JwtSettings();
//if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
//    throw new InvalidOperationException("Jwt:Key is missing or shorter than 32 characters. Set it with user-secrets in development or the Jwt__Key environment variable on a server.");

builder.Services.Configure<JwtSettings>(jwtSection);
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IUserService, UserService>();

// ASP.NET Identity: user/role store in AppDbContext, password hashing, lockout.
// AddIdentityCore (not AddIdentity) so Identity doesn't add cookie auth; JWT is used instead.
builder.Services
    .AddIdentityCore<ApplicationUser>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = true;

        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;

        options.User.RequireUniqueEmail = false;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // Reject tokens of users who were deactivated, or whose roles/password changed after the token was issued
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
                var userId = context.Principal?.FindFirst(TokenService.UserIdClaim)?.Value;
                var stamp = context.Principal?.FindFirst(TokenService.SecurityStampClaim)?.Value;

                var user = userId is null ? null : await userManager.FindByIdAsync(userId);
                if (user is null || !user.IsActive || user.SecurityStamp != stamp)
                    context.Fail("Token is no longer valid. Please log in again.");
            }
        };
        options.MapInboundClaims = false; // keep claim names exactly as TokenService writes them
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = TokenService.NameClaim,
            RoleClaimType = TokenService.RoleClaim   // makes [Authorize(Roles = ...)] work
        };
    });
// Permission-based authorization: [HasPermission(Permissions.Rooms.Create)] checks the RolePermissions table
builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IRoleService, RoleService>();

// Rate limiting: global per-user/per-IP limit + stricter "login" policy (see Services/RateLimiting.cs)
builder.Services.AddHmsRateLimiting(builder.Configuration);

// CORS for the React front end (hms-web) when it's served from another origin.
// In development the Vite dev server proxies /api, so no CORS is needed. Off unless origins are listed.
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    if (corsOrigins.Length > 0)
        policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("Content-Disposition");
}));

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// One OpenAPI document per "X Module" folder: Swagger UI shows them in a dropdown.
// Each document only contains its own endpoints and the models they use. (Module of each controller = see ModuleFolders.)
var apiModules = moduleFolders.Documents();
foreach (var (name, title) in apiModules)
{
    builder.Services.AddOpenApi(name, options =>
    {
        options.ShouldInclude = api => api.GroupName == name;
        options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = $"HMS API - {title}";
            return Task.CompletedTask;
        });
    });
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        // "Select a definition" dropdown (top right): one entry per "X Module" folder
        foreach (var (name, title) in apiModules)
            options.SwaggerEndpoint($"/openapi/{name}.json", title);

        options.DocumentTitle = "HMS API";
        options.DisplayRequestDuration();
        options.EnableFilter();                 // search box to filter operations by tag within a definition
        options.EnablePersistAuthorization();  // keep the pasted JWT when switching definitions / reloading
    });
}

app.UseHttpsRedirection();

app.UseCors();           // before authentication so browser pre-flight requests get through
app.UseAuthentication(); // must come before UseAuthorization
app.UseRateLimiter();    // after authentication so limits can be per user
app.UseAuthorization();

app.MapControllers();

await SecuritySeeder.SeedAsync(app.Services);

app.Run();
