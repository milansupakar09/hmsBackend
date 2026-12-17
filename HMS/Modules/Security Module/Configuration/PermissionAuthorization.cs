using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace HMS.Modules.Security_Objects
{
    // Usage: [HasPermission(Permissions.Rooms.Create)]
    // The user passes if ANY of their (active) roles has this permission in the RolePermissions table.
    public sealed class HasPermissionAttribute : AuthorizeAttribute
    {
        public const string PolicyPrefix = "Permission:";

        // One permission, or several meaning "any of them": [HasPermission(A, B)] passes with A or B
        public HasPermissionAttribute(params string[] permissions) : base(PolicyPrefix + string.Join(AnySeparator, permissions)) { }

        public const char AnySeparator = '|';
    }

    public sealed class PermissionRequirement : IAuthorizationRequirement
    {
        public PermissionRequirement(string permission) => Permission = permission;

        public string Permission { get; }
    }

    // Builds a policy on the fly for every "Permission:xxx" name, so no policy has to be registered by hand
    public sealed class PermissionPolicyProvider : DefaultAuthorizationPolicyProvider
    {
        public PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : base(options) { }

        public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
        {
            if (policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
            {
                var permission = policyName[HasPermissionAttribute.PolicyPrefix.Length..];
                return new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(permission))
                    .Build();
            }

            return await base.GetPolicyAsync(policyName);
        }
    }

    public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
    {
        private readonly IPermissionService _permissionService;

        public PermissionHandler(IPermissionService permissionService)
        {
            _permissionService = permissionService;
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
        {
            var roles = context.User.FindAll(TokenService.RoleClaim).Select(c => c.Value);
            var permissions = await _permissionService.GetPermissionsForRolesAsync(roles);

            if (requirement.Permission.Split(HasPermissionAttribute.AnySeparator).Any(permissions.Contains))
                context.Succeed(requirement);
        }
    }
}
