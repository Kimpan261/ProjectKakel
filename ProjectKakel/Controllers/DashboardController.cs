using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System.Text;
using System.Globalization;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IDashboardService _dashboardService;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(
            ApplicationDbContext context, 
            UserManager<ApplicationUser> userManager,
            IDashboardService dashboardService,
            ILogger<DashboardController> logger)
        {
            _context = context;
            _userManager = userManager;
            _dashboardService = dashboardService;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            _logger.LogCritical("DASHBOARD_CONTROLLER_ENTERED: User {User}", User.Identity?.Name);
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null) return RedirectToAction("Login", "Account");

                var vm = await _dashboardService.GetDashboardViewModelAsync(user);
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "FATAL: Dashboard failed for user {User}", User.Identity?.Name);
                throw;
            }
        }

        [HttpGet]
        public async Task<IActionResult> ExportTransactions()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var transactions = await _context.Transactions
                .Where(t => t.UserId == user.Id)
                .OrderByDescending(t => t.Date)
                .Include(t => t.TransactionCategory)
                .Include(t => t.TransactionStatus)
                .ToListAsync();

            var csv = new StringBuilder();
            csv.AppendLine("Date,Type,Category,Description,Amount,Status");

            foreach (var t in transactions)
            {
                var line = string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm},{1},{2},\"{3}\",{4:F2},{5}",
                    t.Date,
                    t.Type,
                    t.TransactionCategory?.CategoryName ?? "General",
                    (t.Description ?? "").Replace("\"", "\"\""),
                    t.Amount ?? 0,
                    t.TransactionStatus?.StatusName ?? "Completed");
                csv.AppendLine(line);
            }

            var bytes = Encoding.UTF8.GetBytes(csv.ToString());
            return File(bytes, "text/csv", $"ProjectKakel_Transactions_{DateTime.UtcNow:yyyyMMdd}.csv");
        }
    }
}
