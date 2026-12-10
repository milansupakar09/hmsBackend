using HMS.Modules.Notification_Objects.DTOs;
using HMS.Modules.Security_Objects;
using HMS.Services;
using HMS.Services.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("api/notifications")]
    [Authorize]
    public class NotificationsController : ControllerBase
    {
        private readonly INotificationService _notifications;

        public NotificationsController(INotificationService notifications)
        {
            _notifications = notifications;
        }

        // ---------- My inbox (any signed-in staff member or guest) ----------

        // GET api/notifications/my?unreadOnly=true&take=50
        [HttpGet("my")]
        public async Task<ActionResult<List<NotificationResponseDto>>> Mine([FromQuery] bool unreadOnly = false, [FromQuery] int take = 50, CancellationToken ct = default) =>
            CurrentUserId() is int userId ? Ok(await _notifications.GetMineAsync(userId, unreadOnly, take, ct)) : Unauthorized();

        // GET api/notifications/my/unread-count  -> for a bell badge
        [HttpGet("my/unread-count")]
        public async Task<ActionResult<object>> UnreadCount(CancellationToken ct) =>
            CurrentUserId() is int userId ? Ok(new { Unread = await _notifications.UnreadCountAsync(userId, ct) }) : Unauthorized();

        // POST api/notifications/my/7/read
        [HttpPost("my/{id:int}/read")]
        public async Task<IActionResult> MarkRead(int id, CancellationToken ct) =>
            CurrentUserId() is int userId
                ? (await _notifications.MarkReadAsync(userId, id, ct) ? NoContent() : NotFound())
                : Unauthorized();

        // POST api/notifications/my/read-all
        [HttpPost("my/read-all")]
        public async Task<ActionResult<object>> MarkAllRead(CancellationToken ct) =>
            CurrentUserId() is int userId ? Ok(new { Marked = await _notifications.MarkAllReadAsync(userId, ct) }) : Unauthorized();

        // ---------- Admin ----------

        // GET api/notifications?channel=1&status=3  (e.g. failed emails)
        [HttpGet]
        [HasPermission(Permissions.Notifications.View)]
        public async Task<ActionResult<List<NotificationResponseDto>>> All([FromQuery] NotificationQuery query, CancellationToken ct) =>
            Ok(await _notifications.GetAllAsync(query, ct));

        // POST api/notifications/12/retry  -> put a failed email/SMS back in the queue
        [HttpPost("{id:int}/retry")]
        [HasPermission(Permissions.Notifications.Manage)]
        public async Task<ActionResult<NotificationResponseDto>> Retry(int id, CancellationToken ct)
        {
            try
            {
                var n = await _notifications.RetryAsync(id, ct);
                return n is null ? NotFound() : Ok(n);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }

        // POST api/notifications/test-email  { "to": "me@example.com" }  -> check the email settings
        [HttpPost("test-email")]
        [HasPermission(Permissions.Notifications.Manage)]
        public async Task<ActionResult<NotificationResponseDto>> TestEmail(TestEmailDto request, CancellationToken ct) =>
            Accepted(await _notifications.QueueTestEmailAsync(request.To, ct));

        private int? CurrentUserId() =>
            int.TryParse(User.FindFirst(TokenService.UserIdClaim)?.Value, out var id) ? id : null;
    }
}
