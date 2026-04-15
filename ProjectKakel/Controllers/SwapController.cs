using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class SwapController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFinancialCalculationService _calc;
        private readonly IOutboxService _outbox;
        private readonly IPriceOracleService _oracle;

        public SwapController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IFinancialCalculationService calc,
            IOutboxService outbox,
            IPriceOracleService oracle)
        {
            _context = context;
            _userManager = userManager;
            _calc = calc;
            _outbox = outbox;
            _oracle = oracle;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            decimal currentPrice = await _oracle.GetLatestEthPriceUsdAsync();

            var model = new SwapViewModel
            {
                CurrentFiatBalance = user.AvailableBalance,
                CurrentEthBalance = user.EthereumBalance,
                CurrentExchangeRate = currentPrice,
                Direction = SwapDirection.FiatToEthereum,
                OrderType = OrderType.Market
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExecuteSwap(SwapViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            decimal currentPrice = await _oracle.GetLatestEthPriceUsdAsync();
            model.CurrentFiatBalance = user.AvailableBalance;
            model.CurrentEthBalance = user.EthereumBalance;
            model.CurrentExchangeRate = currentPrice;

            if (!ModelState.IsValid) return View("Index", model);

            if (model.Amount <= 0)
            {
                ModelState.AddModelError("Amount", "Amount must be greater than zero.");
                return View("Index", model);
            }

            if (model.OrderType == OrderType.Limit)
            {
                if (!model.TargetPrice.HasValue || model.TargetPrice <= 0)
                {
                    ModelState.AddModelError("TargetPrice", "A valid target price is required for Limit Orders.");
                    return View("Index", model);
                }

                return await CreateLimitOrderAsync(user, model);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                string notificationMessage;

                if (model.Direction == SwapDirection.FiatToEthereum)
                {
                    if (user.AvailableBalance < model.Amount)
                    {
                        ModelState.AddModelError("Amount", "Insufficient fiat balance.");
                        return View("Index", model);
                    }

                    var ethEquivalent = _calc.ConvertFiatToEth(model.Amount, currentPrice);
                    user.AvailableBalance -= model.Amount;
                    user.EthereumBalance += ethEquivalent;

                    _context.Transactions.Add(new Transactions
                    {
                        Amount = model.Amount,
                        Date = DateTime.UtcNow,
                        Type = TransactionType.Debit,
                        TransactionStatusId = 2,
                        TransactionCategoryId = 4,
                        Description = $"Market Buy: {model.Amount:C} → {ethEquivalent:F6} ETH (Price: ${currentPrice:N2})",
                        IsAssetImpactingId = 1,
                        UserId = user.Id
                    });

                    notificationMessage = $"Swap completed: {model.Amount:C} → {ethEquivalent:F6} ETH";
                }
                else
                {
                    if (user.EthereumBalance < model.Amount)
                    {
                        ModelState.AddModelError("Amount", "Insufficient Ethereum balance.");
                        return View("Index", model);
                    }

                    var fiatEquivalent = _calc.ConvertEthToFiat(model.Amount, currentPrice);
                    user.EthereumBalance -= model.Amount;
                    user.AvailableBalance += fiatEquivalent;

                    _context.Transactions.Add(new Transactions
                    {
                        Amount = fiatEquivalent,
                        Date = DateTime.UtcNow,
                        Type = TransactionType.Credit,
                        TransactionStatusId = 2,
                        TransactionCategoryId = 4,
                        Description = $"Market Sell: {model.Amount:F6} ETH → {fiatEquivalent:C} (Price: ${currentPrice:N2})",
                        IsAssetImpactingId = 1,
                        UserId = user.Id
                    });

                    notificationMessage = $"Swap completed: {model.Amount:F6} ETH → {fiatEquivalent:C}";
                }

                await _outbox.PublishAsync("Notification", new NotificationPayload(user.Id, notificationMessage, "Success"));

                await _userManager.UpdateAsync(user);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = "Market swap successfully executed!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "An error occurred while processing the swap: " + ex.Message);
                return View("Index", model);
            }
        }

        private async Task<IActionResult> CreateLimitOrderAsync(ApplicationUser user, SwapViewModel model)
        {
            // For limit orders, we don't deduct funds yet (standard practice for simple implementation, 
            // though some platforms lock the funds).
            
            var limitOrder = new LimitOrder
            {
                UserId = user.Id,
                OrderType = model.Direction == SwapDirection.FiatToEthereum ? LimitOrderType.BuyEmail : LimitOrderType.SellEth,
                Amount = model.Amount,
                TargetPrice = model.TargetPrice!.Value,
                Status = LimitOrderStatus.Open,
                CreatedAt = DateTime.UtcNow
            };

            _context.LimitOrders.Add(limitOrder);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Limit Order created at target price ${model.TargetPrice:N2}.";
            return RedirectToAction(nameof(Index));
        }
    }
}
