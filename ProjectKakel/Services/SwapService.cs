using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface ISwapService
    {
        Task<SwapViewModel> BuildSwapViewModelAsync(ApplicationUser user);
        Task<ServiceResult> ExecuteMarketSwapAsync(ApplicationUser user, SwapViewModel model, decimal currentPrice);
        Task<ServiceResult> CreateLimitOrderAsync(ApplicationUser user, SwapViewModel model);
    }

    public class SwapService : ISwapService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFinancialCalculationService _calc;
        private readonly ITransactionLedgerService _ledger;
        private readonly IOutboxService _outbox;
        private readonly IPriceOracleService _oracle;

        public SwapService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IFinancialCalculationService calc,
            ITransactionLedgerService ledger,
            IOutboxService outbox,
            IPriceOracleService oracle)
        {
            _context = context;
            _userManager = userManager;
            _calc = calc;
            _ledger = ledger;
            _outbox = outbox;
            _oracle = oracle;
        }

        public async Task<SwapViewModel> BuildSwapViewModelAsync(ApplicationUser user)
        {
            var currentPrice = await _oracle.GetLatestEthPriceUsdAsync();
            return new SwapViewModel
            {
                CurrentFiatBalance = user.AvailableBalance,
                CurrentEthBalance = user.EthereumBalance,
                CurrentExchangeRate = currentPrice,
                Direction = SwapDirection.FiatToEthereum,
                OrderType = OrderType.Market
            };
        }

        public async Task<ServiceResult> ExecuteMarketSwapAsync(ApplicationUser user, SwapViewModel model, decimal currentPrice)
        {
            if (model.Amount <= 0)
                return ServiceResult.Fail("Amount must be greater than zero.");

            await using var transaction = _context.Database.IsRelational()
                ? await _context.Database.BeginTransactionAsync()
                : null;

            try
            {
                string notificationMessage;

                if (model.Direction == SwapDirection.FiatToEthereum)
                {
                    if (user.AvailableBalance < model.Amount)
                        return ServiceResult.Fail("Insufficient fiat balance.");

                    var ethEquivalent = _calc.ConvertFiatToEth(model.Amount, currentPrice);
                    user.AvailableBalance -= model.Amount;
                    user.EthereumBalance += ethEquivalent;

                    await _ledger.AddTransactionAsync(
                        user.Id,
                        model.Amount,
                        TransactionType.Debit,
                        $"Market Buy: {model.Amount:C} → {ethEquivalent:F6} ETH (Price: ${currentPrice:N2})",
                        categoryName: "Swap",
                        statusName: "Completed",
                        impactStatus: "Yes",
                        fallbackCategoryName: "Investment");

                    notificationMessage = $"Swap completed: {model.Amount:C} → {ethEquivalent:F6} ETH";
                }
                else
                {
                    if (user.EthereumBalance < model.Amount)
                        return ServiceResult.Fail("Insufficient Ethereum balance.");

                    var fiatEquivalent = _calc.ConvertEthToFiat(model.Amount, currentPrice);
                    user.EthereumBalance -= model.Amount;
                    user.AvailableBalance += fiatEquivalent;

                    await _ledger.AddTransactionAsync(
                        user.Id,
                        fiatEquivalent,
                        TransactionType.Credit,
                        $"Market Sell: {model.Amount:F6} ETH → {fiatEquivalent:C} (Price: ${currentPrice:N2})",
                        categoryName: "Swap",
                        statusName: "Completed",
                        impactStatus: "Yes",
                        fallbackCategoryName: "Investment");

                    notificationMessage = $"Swap completed: {model.Amount:F6} ETH → {fiatEquivalent:C}";
                }

                await _outbox.PublishAsync("Notification", new NotificationPayload(user.Id, notificationMessage, "Success"));

                await _userManager.UpdateAsync(user);
                await _context.SaveChangesAsync();
                if (transaction != null) await transaction.CommitAsync();

                return ServiceResult.Ok("Market swap successfully executed!");
            }
            catch (DbUpdateConcurrencyException)
            {
                if (transaction != null) await transaction.RollbackAsync();
                return ServiceResult.Fail("Your balance was modified concurrently. Please refresh and try again.");
            }
            catch (Exception ex)
            {
                if (transaction != null) await transaction.RollbackAsync();
                return ServiceResult.Fail("An error occurred while processing the swap: " + ex.Message);
            }
        }

        public async Task<ServiceResult> CreateLimitOrderAsync(ApplicationUser user, SwapViewModel model)
        {
            if (model.Amount <= 0)
                return ServiceResult.Fail("Amount must be greater than zero.");

            if (!model.TargetPrice.HasValue || model.TargetPrice <= 0)
                return ServiceResult.Fail("A valid target price is required for Limit Orders.");

            var limitOrder = new LimitOrder
            {
                UserId = user.Id,
                OrderType = model.Direction == SwapDirection.FiatToEthereum ? LimitOrderType.BuyEth : LimitOrderType.SellEth,
                Amount = model.Amount,
                TargetPrice = model.TargetPrice.Value,
                Status = LimitOrderStatus.Open,
                CreatedAt = DateTime.UtcNow
            };

            _context.LimitOrders.Add(limitOrder);
            await _context.SaveChangesAsync();

            return ServiceResult.Ok($"Limit Order created at target price ${model.TargetPrice:N2}.");
        }
    }
}
