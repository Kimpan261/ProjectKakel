using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class CryptoController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public CryptoController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /Crypto/Deposit
        public async Task<IActionResult> Deposit()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            ViewBag.EthereumBalance = user.EthereumBalance;
            ViewBag.StatusMessage = TempData["StatusMessage"]?.ToString();
            
            return View();
        }

        // POST: /Crypto/ProcessDeposit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessDeposit(decimal depositAmount)
        {
            if (depositAmount <= 0)
            {
                TempData["StatusMessage"] = "Error: Deposit amount must be greater than zero.";
                return RedirectToAction(nameof(Deposit));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // Update user balance
            user.EthereumBalance += depositAmount;

            // Ensure the category exists (fallback to "Deposit" if "Crypto Deposit" is missing)
            var category = await _context.TransactionCategories
                .FirstOrDefaultAsync(c => c.CategoryName == "Crypto Deposit") 
                ?? await _context.TransactionCategories.FirstOrDefaultAsync(c => c.CategoryName == "Deposit");

            var status = await _context.TransactionStatuses
                .FirstOrDefaultAsync(s => s.StatusName == "Completed");

            var impact = await _context.AssetImpacts
                .FirstOrDefaultAsync(i => i.ImpactStatus == "Yes");

            // Register in database
            var transaction = new Transactions
            {
                UserId = user.Id,
                Amount = depositAmount,
                Date = DateTime.UtcNow,
                Type = TransactionType.Credit,
                Description = $"Simulated Deposit of {depositAmount} ETH",
                TransactionCategoryId = category?.Id ?? 0,
                TransactionStatusId = status?.Id ?? 0,
                IsAssetImpactingId = impact?.Id ?? 0
            };

            _context.Transactions.Add(transaction);

            await _userManager.UpdateAsync(user);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Success: Successfully deposited {depositAmount} ETH into your wallet.";
            return RedirectToAction(nameof(Deposit));
        }
    }
}
