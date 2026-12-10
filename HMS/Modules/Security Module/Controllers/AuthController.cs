namespace HMS.Controllers
{
    using HMS.Modules.Security_Objects.DTOs;
    using HMS.Services;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.RateLimiting;

    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IPermissionService _permissionService;

        public AuthController(IUserService userService, IPermissionService permissionService)
        {
            _userService = userService;
            _permissionService = permissionService;
        }

        // POST api/auth/login  -> returns a JWT to send as "Authorization: Bearer <token>"
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(RateLimitPolicies.Login)] // 5 attempts per minute per IP (appsettings "RateLimiting")
        public async Task<ActionResult<LoginResponseDto>> Login(LoginRequestDto request)
        {
            var (result, error) = await _userService.LoginAsync(request);
            return result is null ? Unauthorized(new { Message = error }) : Ok(result);
        }

        // GET api/auth/me  -> who am I, according to my token
        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> Me()
        {
            var roles = User.FindAll(TokenService.RoleClaim).Select(c => c.Value).ToList();
            var permissions = await _permissionService.GetPermissionsForRolesAsync(roles);

            return Ok(new
            {
                Id = User.FindFirst(TokenService.UserIdClaim)?.Value,
                Username = User.Identity?.Name,
                Roles = roles,
                Permissions = permissions.OrderBy(p => p)
            });
        }

        // POST api/auth/change-password  -> signed-in user changes their own password.
        // Their current token stops working afterwards; log in again.
        [HttpPost("change-password")]
        [Authorize]
        public async Task<IActionResult> ChangePassword(ChangePasswordDto request)
        {
            if (!int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var userId))
                return Unauthorized();

            try
            {
                await _userService.ChangePasswordAsync(userId, request);
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
