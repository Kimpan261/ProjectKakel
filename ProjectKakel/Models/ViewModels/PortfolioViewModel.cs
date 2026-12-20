using System.Collections.Generic;

namespace ProjectKakel.Models
{
    public class PortfolioViewModel
    {
        public string Period { get; set; } = "1m";
        public List<string> Labels { get; set; } = new();
        public List<decimal> Values { get; set; } = new();

        // Gain statistics
        public decimal StartBalance { get; set; }
        public decimal EndBalance { get; set; }
        public decimal GainAbsolute { get; set; }
        public decimal GainPercent { get; set; }
        public decimal PeakBalance { get; set; }
        public decimal TroughBalance { get; set; }
        public int DataPoints { get; set; }

        public decimal CashPercentage { get; set; }
        public decimal StakedPercentage { get; set; }
        public decimal ProjectsPercentage { get; set; }
        public decimal EthereumPercentage { get; set; }

        public decimal TotalEthUsd { get; set; }

        // Derived helpers
        public bool IsPositive => GainAbsolute >= 0;
    }
}
