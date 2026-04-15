using System;
using System.Collections.Generic;
using System.Linq;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface IRiskAnalyticsService
    {
        RiskProfile CalculateRiskProfile(string userId, List<YieldHistory>? yieldHistory, decimal currentPortfolioValue);
    }

    public class RiskProfile
    {
        public decimal SharpeRatio { get; set; }
        public decimal AnnualizedVolatility { get; set; }
        public decimal MaxDrawdown { get; set; }
        public decimal DailyYieldVariability { get; set; }
        public string RiskRating { get; set; } = "Medium"; // Low, Medium, High
    }

    public class RiskAnalyticsService : IRiskAnalyticsService
    {
        public RiskProfile CalculateRiskProfile(string userId, List<YieldHistory>? yieldHistory, decimal currentPortfolioValue)
        {
            if (yieldHistory == null || yieldHistory.Count < 5)
            {
                return new RiskProfile { RiskRating = "Insufficient Data" };
            }

            var dailyReturns = new List<decimal>();
            for (int i = 1; i < yieldHistory.Count; i++)
            {
                var prevBalance = yieldHistory[i - 1].NewBalance;
                if (prevBalance > 0)
                {
                    var dailyRet = yieldHistory[i].YieldAmount / prevBalance;
                    dailyReturns.Add(dailyRet);
                }
            }

            if (!dailyReturns.Any()) return new RiskProfile { RiskRating = "Insufficient Data" };

            // 1. Annualized Volatility (Standard Deviation of daily returns * sqrt(365))
            decimal avg = dailyReturns.Average();
            double sumOfSquares = dailyReturns.Sum(r => Math.Pow((double)(r - avg), 2));
            double dailyStdDev = Math.Sqrt(sumOfSquares / dailyReturns.Count);
            decimal annualizedVol = (decimal)(dailyStdDev * Math.Sqrt(365.25));

            // 2. Sharpe Ratio (Simplified: (Annualized Return - Risk Free Rate) / Annualized Volatility)
            // Assuming 8.5% APY as base and 3% Risk-free rate
            decimal annualizedReturn = avg * 365.25m;
            decimal riskFreeRate = 0.03m;
            decimal sharpe = annualizedVol > 0 ? (annualizedReturn - riskFreeRate) / annualizedVol : (annualizedReturn > riskFreeRate ? 5.0m : 0m);

            // 3. Max Drawdown (Simplified based on yield history points)
            decimal peak = yieldHistory[0].NewBalance;
            decimal maxDd = 0;
            foreach (var h in yieldHistory)
            {
                if (h.NewBalance > peak) peak = h.NewBalance;
                decimal dd = peak > 0 ? (peak - h.NewBalance) / peak : 0;
                if (dd > maxDd) maxDd = dd;
            }

            return new RiskProfile
            {
                SharpeRatio = Math.Round(sharpe, 2),
                AnnualizedVolatility = Math.Round(annualizedVol * 100, 2), // Percentage
                MaxDrawdown = Math.Round(maxDd * 100, 2), // Percentage
                DailyYieldVariability = (decimal)Math.Round(dailyStdDev * 100, 4),
                RiskRating = sharpe > 2 ? "Low" : (sharpe > 1 ? "Medium" : "High")
            };
        }
    }
}
