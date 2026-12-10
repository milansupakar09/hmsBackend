using HMS.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HMS.Modules.Security_Objects
{
    // Runs at startup:
    //  1. syncs the Permissions table with Permissions.All (adds new, updates text, removes ones no longer in code)
    //  2. creates any missing default roles (Roles.Defaults) with their starting permissions
    //  3. makes sure the Admin system role has every permission
    //  4. creates the first Admin user when there are no users, using the "SeedAdmin" section of appsettings
    public static class SecuritySeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

            try
            {
                await SyncPermissionsAsync(db);
                var allPermissions = await db.Permissions.ToListAsync();

                foreach (var def in Roles.Defaults)
                {
                    if (await roleManager.RoleExistsAsync(def.Name))
                        continue;

                    var role = new ApplicationRole(def.Name)
                    {
                        Description = def.Description,
                        IsSystem = def.Name == Roles.Admin
                    };
                    await roleManager.CreateAsync(role);

                    foreach (var permission in allPermissions.Where(p => def.Permissions.Contains(p.Name)))
                        db.RolePermissions.Add(new RolePermissionModel { RoleId = role.Id, PermissionId = permission.Id });
                    await db.SaveChangesAsync();

                    logger.LogInformation("Created role '{Role}'", def.Name);
                }

                await GrantAdminEverythingAsync(db, allPermissions);
                await SeedAdminUserAsync(userManager, config, logger);
            }
            catch (Exception ex)
            {
                // Usually means the database or the security tables don't exist yet
                logger.LogWarning(ex, "Security seeding skipped. Run Update-Database first.");
            }
        }

        private static async Task SyncPermissionsAsync(AppDbContext db)
        {
            var existing = await db.Permissions.ToListAsync();

            foreach (var def in Permissions.All)
            {
                var row = existing.FirstOrDefault(p => p.Name == def.Name);
                if (row is null)
                {
                    db.Permissions.Add(new PermissionModel { Name = def.Name, Group = def.Group, Description = def.Description });
                }
                else
                {
                    row.Group = def.Group;
                    row.Description = def.Description;
                }
            }

            // Permissions removed from code; their RolePermissions rows go by cascade
            var stale = existing.Where(p => !Permissions.All.Any(d => d.Name == p.Name)).ToList();
            db.Permissions.RemoveRange(stale);

            await db.SaveChangesAsync();
        }

        private static async Task GrantAdminEverythingAsync(AppDbContext db, List<PermissionModel> allPermissions)
        {
            var admin = await db.Roles.Include(r => r.RolePermissions).FirstOrDefaultAsync(r => r.Name == Roles.Admin);
            if (admin is null) return;

            admin.IsSystem = true;
            admin.IsActive = true;
            foreach (var permission in allPermissions.Where(p => !admin.RolePermissions.Any(rp => rp.PermissionId == p.Id)))
                admin.RolePermissions.Add(new RolePermissionModel { RoleId = admin.Id, PermissionId = permission.Id });

            await db.SaveChangesAsync();
        }

        private static async Task SeedAdminUserAsync(UserManager<ApplicationUser> userManager, IConfiguration config, ILogger logger)
        {
            var username = config["SeedAdmin:Username"];
            var password = config["SeedAdmin:Password"];
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                return;

            if (await userManager.Users.AnyAsync())
                return;

            var admin = new ApplicationUser { UserName = username };
            var created = await userManager.CreateAsync(admin, password);
            if (!created.Succeeded)
            {
                logger.LogWarning("Could not seed admin: {Errors}", string.Join(" ", created.Errors.Select(e => e.Description)));
                return;
            }

            await userManager.AddToRoleAsync(admin, Roles.Admin);
            logger.LogInformation("Seeded admin user '{Username}'. Change its password before going live.", username);
        }
    }
}
