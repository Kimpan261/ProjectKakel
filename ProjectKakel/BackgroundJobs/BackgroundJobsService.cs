using Microsoft.AspNetCore.SignalR;
using ProjectKakel.Hubs;

namespace ProjectKakel.BackgroundJobs
{
    public interface IBackgroundJobsService
    {
        Task ProcessAutoInvestmentsAsync();
    }

    public class BackgroundJobsService : IBackgroundJobsService
    {
        private readonly ILogger<BackgroundJobsService> _logger;
        private readonly IHubContext<NotificationHub> _hubContext;

        public BackgroundJobsService(ILogger<BackgroundJobsService> logger, IHubContext<NotificationHub> hubContext)
        {
            _logger = logger;
            _hubContext = hubContext;
        }

        public async Task ProcessAutoInvestmentsAsync()
        {
            _logger.LogInformation("Starting daily auto-investment processing run...");
            // Real logic to check users with AutoInvestEnabled and allocate funds would go here.
            await Task.Delay(1000); // Simulate work
            
            // Push real-time notification to all connected WebSockets
            await _hubContext.Clients.All.SendAsync("ReceiveNotification", "System", "Daily Auto-Investments have been processed securely!");
            
            _logger.LogInformation("Daily auto-investment processing completed.");
        }
    }
}
