using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class EarnController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public EarnController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var viewModel = new EarnViewModel
            {
                AvailableBalance = user.AvailableBalance,
                InvestedBalance = user.InvestedBalance,
                EthereumBalance = user.EthereumBalance,
                StakedEthereum = user.StakedEthereum,
                AutoInvestEnabled = user.AutoInvestEnabled,
                AMLPassed = user.AMLPassed,
                NeedsRegulatoryAcceptance = user.RegulatoryTermsAcceptedAt == null,
                StatusMessage = TempData["StatusMessage"]?.ToString()
            };

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptTerms()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            user.RegulatoryTermsAcceptedAt = DateTime.UtcNow;
            user.AMLPassed = true; // Simulated AML check pass upon terms acceptance for demo
            await _userManager.UpdateAsync(user);

            _context.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Message = "Regulatory terms accepted. MiCA compliance verified.",
                Type = "Success"
            });
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Regulatory compliance confirmed. Professional features fully unlocked.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StakeEth(decimal stakeEthAmount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (user.RegulatoryTermsAcceptedAt == null)
            {
                TempData["StatusMessage"] = "Error: You must accept regulatory terms before staking crypto-assets.";
                return RedirectToAction(nameof(Index));
            }

            if (stakeEthAmount <= 0)
            {
                TempData["StatusMessage"] = "Error: ETH amount must be positive.";
                return RedirectToAction(nameof(Index));
            }

            if (stakeEthAmount > user.EthereumBalance)
            {
                TempData["StatusMessage"] = "Error: Insufficient ETH balance.";
                return RedirectToAction(nameof(Index));
            }

            // 1. Update User Balances
            user.EthereumBalance -= stakeEthAmount;
            user.StakedEthereum += stakeEthAmount;

            // 2. Record Transaction
            var investCategory = await _context.TransactionCategories.FirstOrDefaultAsync(c => c.CategoryName == "Investment");
            var completedStatus = await _context.TransactionStatuses.FirstOrDefaultAsync(s => s.StatusName == "Completed");
            var yesImpact = await _context.AssetImpacts.FirstOrDefaultAsync(i => i.ImpactStatus == "Yes");

            _context.Transactions.Add(new Transactions
            {
                UserId = user.Id,
                Amount = stakeEthAmount, // Amount in ETH for this transaction
                Date = DateTime.UtcNow,
                Type = TransactionType.Debit,
                Description = $"Ethereum Staking (ETH {stakeEthAmount:N4})",
                TransactionCategoryId = investCategory?.Id ?? 0,
                TransactionStatusId = completedStatus?.Id ?? 0,
                IsAssetImpactingId = yesImpact?.Id ?? 0
            });

            // 3. Add Notification
            _context.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Message = $"Successfully staked {stakeEthAmount:N4} ETH. Earning 4.2% APR.",
                Type = "Success"
            });

            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = $"Successfully staked {stakeEthAmount:N4} ETH";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deposit(decimal depositAmount)
        {
            if (depositAmount <= 0)
            {
                TempData["StatusMessage"] = "Error: Deposit amount must be positive.";
                return RedirectToAction(nameof(Index));
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            // 1. Update User Balance
            user.AvailableBalance = user.AvailableBalance + depositAmount;

            // 2. Record Transaction
            var depositCategory = await _context.TransactionCategories.FirstOrDefaultAsync(c => c.CategoryName == "Deposit");
            var completedStatus = await _context.TransactionStatuses.FirstOrDefaultAsync(s => s.StatusName == "Completed");
            var noImpact = await _context.AssetImpacts.FirstOrDefaultAsync(i => i.ImpactStatus == "No");

            var transaction = new Transactions
            {
                UserId = user.Id,
                Amount = depositAmount,
                Date = DateTime.UtcNow,
                Type = TransactionType.Credit,
                Description = "Cash Deposit",
                TransactionCategoryId = depositCategory?.Id ?? 0,
                TransactionStatusId = completedStatus?.Id ?? 0,
                IsAssetImpactingId = noImpact?.Id ?? 0
            };

            _context.Transactions.Add(transaction);

            // 3. Add Notification
            _context.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Message = $"Successfully deposited ${depositAmount:N2} to your account.",
                Type = "Success"
            });

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Successfully deposited ${depositAmount:N2}";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Stake(decimal stakeAmount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (stakeAmount <= 0)
            {
                TempData["StatusMessage"] = "Error: Staking amount must be positive.";
                return RedirectToAction(nameof(Index));
            }

            if (stakeAmount > user.AvailableBalance)
            {
                TempData["StatusMessage"] = "Error: Insufficient available balance.";
                return RedirectToAction(nameof(Index));
            }

            // 1. Update User Balances
            user.AvailableBalance -= stakeAmount;
            user.InvestedBalance = user.InvestedBalance + stakeAmount;

            // 2. Record Transaction (Investment)
            var investCategory = await _context.TransactionCategories.FirstOrDefaultAsync(c => c.CategoryName == "Investment");
            var completedStatus = await _context.TransactionStatuses.FirstOrDefaultAsync(s => s.StatusName == "Completed");
            var yesImpact = await _context.AssetImpacts.FirstOrDefaultAsync(i => i.ImpactStatus == "Yes");

            var transaction = new Transactions
            {
                UserId = user.Id,
                Amount = stakeAmount,
                Date = DateTime.UtcNow,
                Type = TransactionType.Debit,
                Description = "Capital Stake (Internal Move)",
                TransactionCategoryId = investCategory?.Id ?? 0,
                TransactionStatusId = completedStatus?.Id ?? 0,
                IsAssetImpactingId = yesImpact?.Id ?? 0
            };

            _context.Transactions.Add(transaction);

            // 3. Add Notification
            _context.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Message = $"Successfully staked ${stakeAmount:N2}. Your capital is now earning rewards.",
                Type = "Success"
            });

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Successfully staked ${stakeAmount:N2}";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAutoInvest(bool enabled)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            user.AutoInvestEnabled = enabled;
            await _userManager.UpdateAsync(user);

            var status = enabled ? "enabled" : "disabled";
            _context.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Message = $"Auto-Invest has been {status}.",
                Type = "Info"
            });
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Auto-Invest {status} successfully.";
            return RedirectToAction(nameof(Index));
        }
    }
}
