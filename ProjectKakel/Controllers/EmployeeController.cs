using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize(Roles = "Employee,Manager,Admin")]
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EmployeeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var vm = new EmployeeDashboardViewModel();

            vm.TotalActiveUsers = await _context.Users.CountAsync();
            vm.TotalVerifiedUsers = await _context.Users.CountAsync(u => u.IdentityVerified && u.AMLPassed);
            
            // Pending KYC
            var pending = await _context.Users
                .Where(u => !u.IdentityVerified || !u.AMLPassed)
                .OrderByDescending(u => u.Id)
                .Take(20)
                .ToListAsync();

            vm.PendingKycUsers = pending;
            vm.TotalPendingKyc = await _context.Users.CountAsync(u => !u.IdentityVerified || !u.AMLPassed);

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReviewUser(string id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound();

            user.IdentityVerified = true;
            user.AMLPassed = true;

            _context.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Message = "Your account has been fully verified by our team. Welcome to premium access.",
                Type = "Success"
            });

            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = $"User {user.Email} has been successfully verified.";

            return RedirectToAction(nameof(Index));
        }
    }
}
