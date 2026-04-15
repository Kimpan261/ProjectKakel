using System;
using System.Collections.Generic;

namespace ProjectKakel.Models
{
    public class DashboardViewModel
    {
        public string UserEmail { get; set; } = "";
        public decimal AvailableBalance { get; set; }
        public decimal InvestedBalance { get; set; }
        public decimal StakedVaultBalance { get; set; }
        public decimal EthereumValueUsd { get; set; }
        public decimal TotalPortfolio => AvailableBalance + InvestedBalance + StakedVaultBalance + EthereumValueUsd;

        // Growth chart data (last 30 data points)
        public List<string> GrowthLabels { get; set; } = new();
        public List<decimal> GrowthValues { get; set; } = new();

        // Spending by category (donut chart)
        public List<string> CategoryLabels { get; set; } = new();
        public List<decimal> CategoryAmounts { get; set; } = new();

        // Recent transactions
        public List<RecentTransaction> RecentTransactions { get; set; } = new();

        // Stats
        public decimal TotalEarned { get; set; }
        public decimal TotalSpent { get; set; }
        public int ActiveProjects { get; set; }

        // PnL & Yield Analytics
        public decimal EthereumPnL { get; set; }
        public double EthereumPnLPercent { get; set; }
        public List<YieldRecord> YieldHistory { get; set; } = new();
        public Services.RiskProfile? RiskProfile { get; set; }
    }

    public class YieldRecord
    {
        public DateTime Timestamp { get; set; }
        public decimal Amount { get; set; }
        public decimal BalanceAfter { get; set; }
    }

    public class RecentTransaction
    {
        public DateTime Date { get; set; }
        public string Type { get; set; } = "";
        public string Category { get; set; } = "";
        public decimal Amount { get; set; }
        public string Status { get; set; } = "";
        public string Description { get; set; } = "";
    }
}
