using System.Collections.Generic;

namespace ProjectKakel.Models
{
    public class ManagerTradingViewModel
    {
        public decimal TotalFundingCosts { get; set; }
        public decimal TotalPositiveFunding { get; set; }
        public decimal TotalNegativeFunding { get; set; }
        public decimal TotalRealizedPnL { get; set; }
        public int WinningTrades { get; set; }
        public int LosingTrades { get; set; }
        public decimal WinRate { get; set; }
        
        public List<NexoTrade> RecentTrades { get; set; } = new List<NexoTrade>();
    }
}
