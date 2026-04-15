using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class TransactionsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TransactionsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(string? type, int? categoryId)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var query = _context.Transactions
                .Where(t => t.UserId == user.Id)
                .Include(t => t.TransactionCategory)
                .Include(t => t.TransactionStatus)
                .AsQueryable();

            if (!string.IsNullOrEmpty(type) && type != "All")
            {
                if (System.Enum.TryParse<TransactionType>(type, true, out var tType))
                {
                    query = query.Where(t => t.Type == tType);
                }
            }

            if (categoryId.HasValue && categoryId.Value > 0)
                query = query.Where(t => t.TransactionCategoryId == categoryId.Value);

            var transactions = await query
                .OrderByDescending(t => t.Date)
                .ToListAsync();

            var categories = await _context.TransactionCategories.ToListAsync();

            var vm = new TransactionsViewModel
            {
                Transactions = transactions.Select(t => new RecentTransaction
                {
                    Date        = t.Date,
                    Type        = t.Type.ToString(),
                    Category    = t.TransactionCategory?.CategoryName ?? "Other",
                    Amount      = t.Amount ?? 0,
                    Status      = t.TransactionStatus?.StatusName ?? "Unknown",
                    Description = t.Description ?? ""
                }).ToList(),
                Categories         = categories,
                SelectedType       = type,
                SelectedCategoryId = categoryId,
                TotalCredit        = transactions.Where(t => t.Type == TransactionType.Credit).Sum(t => t.Amount ?? 0),
                TotalDebit         = transactions.Where(t => t.Type == TransactionType.Debit).Sum(t => t.Amount ?? 0)
            };

            return View(vm);
        }
    }
}
