using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System.Diagnostics;

namespace ProjectKakel.BackgroundJobs
{
    public class LimitOrderJob
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPriceOracleService _oracle;
        private readonly ILogger<LimitOrderJob> _logger;
        private readonly IOutboxService _outbox;

        public LimitOrderJob(
            ApplicationDbContext context, 
            UserManager<ApplicationUser> userManager, 
            IPriceOracleService oracle,
            ILogger<LimitOrderJob> logger,
            IOutboxService outbox)
        {
            _context = context;
            _userManager = userManager;
            _oracle = oracle;
            _logger = logger;
            _outbox = outbox;
        }

        public async Task ProcessAsync()
        {
            var currentPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var openOrders = await _context.LimitOrders
                .Include(o => o.User)
                .Where(o => o.Status == LimitOrderStatus.Open)
                .ToListAsync();

            if (!openOrders.Any()) return;

            int executedCount = 0;

            foreach (var order in openOrders)
            {
                bool shouldExecute = false;

                if (order.OrderType == LimitOrderType.BuyEmail && currentPrice <= order.TargetPrice)
                {
                    shouldExecute = true;
                }
                else if (order.OrderType == LimitOrderType.SellEth && currentPrice >= order.TargetPrice)
                {
                    shouldExecute = true;
                }

                if (shouldExecute)
                {
                    try 
                    {
                        await ExecuteOrderAsync(order, currentPrice);
                        executedCount++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to execute Limit Order #{Id}", order.Id);
                    }
                }
            }

            if (executedCount > 0)
            {
                await _context.SaveChangesAsync();
                _logger.LogInformation("Executed {Count} Limit Orders at price ${Price}", executedCount, currentPrice);
            }
        }

        private async Task ExecuteOrderAsync(LimitOrder order, decimal currentPrice)
        {
            var user = order.User;
            if (user == null) return;

            if (order.OrderType == LimitOrderType.BuyEmail)
            {
                decimal usdCost = order.Amount * currentPrice;
                if (user.AvailableBalance < usdCost)
                {
                    _logger.LogWarning("Execution failed for Order #{Id}: Insufficient balance.", order.Id);
                    order.Status = LimitOrderStatus.Cancelled; // Or keep open? Let's cancel for safety
                    return;
                }

                user.AvailableBalance -= usdCost;
                user.EthereumBalance += order.Amount;
                
                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Limit Buy Executed: {order.Amount:F4} ETH at ${currentPrice:N2}",
                    "Success"));
            }
            else
            {
                if (user.EthereumBalance < order.Amount)
                {
                    _logger.LogWarning("Execution failed for Order #{Id}: Insufficient ETH.", order.Id);
                    order.Status = LimitOrderStatus.Cancelled;
                    return;
                }

                decimal usdProceeds = order.Amount * currentPrice;
                user.EthereumBalance -= order.Amount;
                user.AvailableBalance += usdProceeds;

                await _outbox.PublishAsync("Notification", new NotificationPayload(
                    user.Id,
                    $"Limit Sell Executed: {order.Amount:F4} ETH at ${currentPrice:N2}",
                    "Success"));
            }

            order.Status = LimitOrderStatus.Filled;
            order.ExecutedAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);
        }
    }
}
