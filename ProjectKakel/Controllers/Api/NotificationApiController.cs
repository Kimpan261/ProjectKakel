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
        [HttpGet("unread")]
        public async Task<IActionResult> GetUnreadNotifications()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var notifications = await _notificationService.GetRecentForUserAsync(userId, 5, unreadOnly: true);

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
        /// Marks a single notification as read for the current authenticated user.
        /// </summary>
        [HttpPost("{id:int}/mark-read")]
        public async Task<IActionResult> MarkAsRead(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _notificationService.MarkAsReadAsync(userId, id);
            return Ok();
        }

        /// <summary>
        /// Marks all unread notifications as read for the current authenticated user.
        /// </summary>
        [HttpPost("mark-read")]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _notificationService.MarkAllAsReadAsync(userId);
            return Ok();
        }
    }
}
