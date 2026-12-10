namespace HMS.Controllers
{
    using HMS.Modules.Security_Objects;
    using HMS.Modules.Security_Objects.DTOs;
    using HMS.Services;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class RolesController : ControllerBase
    {
        private readonly IRoleService _roleService;

        public RolesController(IRoleService roleService)
        {
            _roleService = roleService;
        }

        // GET api/roles
        [HttpGet]
        [HasPermission(Permissions.Roles.View)]
        public async Task<ActionResult<List<RoleResponseDto>>> GetAll(CancellationToken ct)
        {
            return Ok(await _roleService.GetAllAsync(ct));
        }

        // GET api/roles/5
        [HttpGet("{id:int}")]
        [HasPermission(Permissions.Roles.View)]
        public async Task<ActionResult<RoleResponseDto>> GetById(int id, CancellationToken ct)
        {
            var role = await _roleService.GetByIdAsync(id, ct);
            return role is null ? NotFound() : Ok(role);
        }

        // GET api/roles/permissions  -> every permission that can be given to a role
        [HttpGet("permissions")]
        [HasPermission(Permissions.Roles.View)]
        public async Task<ActionResult<List<PermissionDto>>> GetPermissions(CancellationToken ct)
        {
            return Ok(await _roleService.GetAllPermissionsAsync(ct));
        }

        // POST api/roles
        [HttpPost]
        [HasPermission(Permissions.Roles.Manage)]
        public Task<ActionResult<RoleResponseDto>> Create(CreateRoleDto request, CancellationToken ct) =>
            Run(async () =>
            {
                var role = await _roleService.CreateAsync(request, ct);
                return CreatedAtAction(nameof(GetById), new { id = role.Id }, role);
            });

        // PUT api/roles/5  -> name, description, active
        [HttpPut("{id:int}")]
        [HasPermission(Permissions.Roles.Manage)]
        public Task<ActionResult<RoleResponseDto>> Update(int id, UpdateRoleDto request, CancellationToken ct) =>
            Run(async () =>
            {
                var role = await _roleService.UpdateAsync(id, request, ct);
                return role is null ? NotFound() : Ok(role);
            });

        // PUT api/roles/5/permissions  -> replaces the role's permission list
        [HttpPut("{id:int}/permissions")]
        [HasPermission(Permissions.Roles.Manage)]
        public Task<ActionResult<RoleResponseDto>> SetPermissions(int id, UpdateRolePermissionsDto request, CancellationToken ct) =>
            Run(async () =>
            {
                var role = await _roleService.SetPermissionsAsync(id, request, ct);
                return role is null ? NotFound() : Ok(role);
            });

        // DELETE api/roles/5
        [HttpDelete("{id:int}")]
        [HasPermission(Permissions.Roles.Manage)]
        public Task<ActionResult<RoleResponseDto>> Delete(int id, CancellationToken ct) =>
            Run(async () => await _roleService.DeleteAsync(id, ct) ? NoContent() : NotFound());

        // Maps service errors to HTTP status codes
        private async Task<ActionResult<RoleResponseDto>> Run(Func<Task<ActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }
    }
}
