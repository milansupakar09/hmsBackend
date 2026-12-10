namespace HMS.Services
{
    public interface IPermissionService
    {
        // Union of the permissions of the given roles. Inactive roles contribute nothing. Cached per role.
        Task<HashSet<string>> GetPermissionsForRolesAsync(IEnumerable<string> roleNames, CancellationToken ct = default);

        // Call after a role's permissions, name or active flag change
        void Invalidate(string roleName);
    }
}
