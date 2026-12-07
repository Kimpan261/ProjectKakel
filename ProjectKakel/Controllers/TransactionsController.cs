using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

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
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var query = _context.Transactions
                .AsNoTracking()
                .Where(t => t.UserId == userId);

            if (!string.IsNullOrEmpty(type) && type != "All" &&
                Enum.TryParse<TransactionType>(type, true, out var tType))
            {
                query = query.Where(t => t.Type == tType);
            }

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(t => t.TransactionCategoryId == categoryId.Value);
            }

            var projected = await query
                .OrderByDescending(t => t.Date)
                .Select(t => new
                {
                    t.Date,
                    t.Type,
                    Category = t.TransactionCategory != null ? (t.TransactionCategory.CategoryName ?? "Other") : "Other",
                    Amount = t.Amount ?? 0m,
                    Status = t.TransactionStatus != null ? (t.TransactionStatus.StatusName ?? "Unknown") : "Unknown",
                    Description = t.Description ?? string.Empty
                })
                .ToListAsync();

            var categories = await _context.TransactionCategories.AsNoTracking().ToListAsync();

            var vm = new TransactionsViewModel
            {
                Transactions = projected.Select(t => new RecentTransaction
                {
                    Date        = t.Date,
                    Type        = t.Type.ToString(),
                    Category    = t.Category,
                    Amount      = t.Amount,
                    Status      = t.Status,
                    Description = t.Description
                }).ToList(),
                Categories         = categories,
                SelectedType       = type,
                SelectedCategoryId = categoryId,
                TotalCredit        = projected.Where(t => t.Type == TransactionType.Credit).Sum(t => t.Amount),
                TotalDebit         = projected.Where(t => t.Type == TransactionType.Debit).Sum(t => t.Amount)
            };

            return View(vm);
        }
    }
}
