using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers.Api
{
    /// <summary>
    /// API for managing user notifications.
    /// </summary>
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class NotificationApiController : ControllerBase
    {
        private readonly INotificationService _notificationService;
        private readonly UserManager<ApplicationUser> _userManager;

        public NotificationApiController(INotificationService notificationService, UserManager<ApplicationUser> userManager)
        {
            _notificationService = notificationService;
            _userManager = userManager;
        }

        /// <summary>
        /// Gets the first 5 unread notifications for the current authenticated user.
        /// </summary>
        /// <returns>A list of unread notifications.</returns>
        [HttpGet("unread")]
        public async Task<IActionResult> GetUnreadNotifications()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var notifications = await _notificationService.GetRecentForUserAsync(user.Id, 5, unreadOnly: true);

            var formatted = notifications.Select(n => new
            {
                n.Id,
                n.Message,
                n.Type,
                CreatedAt = n.CreatedAt.ToString("MMM dd, HH:mm")
            });

            return Ok(formatted);
        }

        /// <summary>
        /// Marks all unread notifications as read for the current authenticated user.
        /// </summary>
        /// <returns>Success status code.</returns>
        [HttpPost("mark-read")]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            await _notificationService.MarkAllAsReadAsync(user.Id);
            return Ok();
        }
    }
}
