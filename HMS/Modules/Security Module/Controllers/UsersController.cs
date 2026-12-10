namespace HMS.Controllers
{
    using HMS.Modules.Security_Objects;
    using HMS.Modules.Security_Objects.DTOs;
    using HMS.Services;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    // User management: needs Users.View / Users.Manage permissions
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly IUserService _userService;

        public UsersController(IUserService userService)
        {
            _userService = userService;
        }

        // GET api/users
        [HttpGet]
        [HasPermission(Permissions.Users.View)]
        public async Task<ActionResult<List<UserResponseDto>>> GetAll(CancellationToken ct)
        {
            return Ok(await _userService.GetAllAsync(ct));
        }

        // GET api/users/5
        [HttpGet("{id:int}")]
        [HasPermission(Permissions.Users.View)]
        public async Task<ActionResult<UserResponseDto>> GetById(int id)
        {
            var user = await _userService.GetByIdAsync(id);
            return user is null ? NotFound() : Ok(user);
        }

        // POST api/users
        [HttpPost]
        [HasPermission(Permissions.Users.Manage)]
        public async Task<ActionResult<UserResponseDto>> Create(CreateUserDto request)
        {
            try
            {
                var user = await _userService.CreateAsync(request);
                return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        // PUT api/users/5/roles
        [HttpPut("{id:int}/roles")]
        [HasPermission(Permissions.Users.Manage)]
        public async Task<ActionResult<UserResponseDto>> UpdateRoles(int id, UpdateUserRolesDto request)
        {
            if (IsCurrentUser(id) && !request.Roles.Contains(Roles.Admin, StringComparer.OrdinalIgnoreCase))
                return BadRequest(new { Message = "You cannot remove the Admin role from yourself." });

            try
            {
                var user = await _userService.UpdateRolesAsync(id, request);
                return user is null ? NotFound() : Ok(user);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        // PUT api/users/5/reset-password
        [HttpPut("{id:int}/reset-password")]
        [HasPermission(Permissions.Users.Manage)]
        public async Task<IActionResult> ResetPassword(int id, ResetPasswordDto request)
        {
            try
            {
                return await _userService.ResetPasswordAsync(id, request.NewPassword) ? NoContent() : NotFound();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        // PUT api/users/5/unlock  -> clears a lockout from too many failed logins
        [HttpPut("{id:int}/unlock")]
        [HasPermission(Permissions.Users.Manage)]
        public async Task<IActionResult> Unlock(int id)
        {
            return await _userService.UnlockAsync(id) ? NoContent() : NotFound();
        }

        // PUT api/users/5/deactivate
        [HttpPut("{id:int}/deactivate")]
        [HasPermission(Permissions.Users.Manage)]
        public async Task<IActionResult> Deactivate(int id)
        {
            if (IsCurrentUser(id))
                return BadRequest(new { Message = "You cannot deactivate yourself." });

            return await _userService.SetActiveAsync(id, false) ? NoContent() : NotFound();
        }

        // PUT api/users/5/activate
        [HttpPut("{id:int}/activate")]
        [HasPermission(Permissions.Users.Manage)]
        public async Task<IActionResult> Activate(int id)
        {
            return await _userService.SetActiveAsync(id, true) ? NoContent() : NotFound();
        }

        private bool IsCurrentUser(int id) => User.FindFirst(TokenService.UserIdClaim)?.Value == id.ToString();
    }
}
