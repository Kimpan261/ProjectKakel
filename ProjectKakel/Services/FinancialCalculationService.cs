namespace ProjectKakel.Services
{
    /// <summary>
    /// Pure, stateless implementation of all financial business calculations.
    /// No DB or HTTP dependencies — fully unit-testable.
    /// </summary>
    public class FinancialCalculationService : IFinancialCalculationService
    {
        /// <inheritdoc/>
        public decimal ConvertEthToFiat(decimal ethAmount, decimal ethPriceUsd)
        {
            if (ethPriceUsd <= 0) throw new ArgumentOutOfRangeException(nameof(ethPriceUsd), "ETH price must be positive.");
            return Math.Round(ethAmount * ethPriceUsd, 2, MidpointRounding.ToEven);
        }

        /// <inheritdoc/>
        public decimal ConvertFiatToEth(decimal fiatAmount, decimal ethPriceUsd)
        {
            if (ethPriceUsd <= 0) throw new ArgumentOutOfRangeException(nameof(ethPriceUsd), "ETH price must be positive.");
            // Preserve 6 decimal places of precision for ETH amounts
            return Math.Round(fiatAmount / ethPriceUsd, 6, MidpointRounding.ToEven);
        }

        /// <inheritdoc/>
        public decimal CalculateLoanToValue(decimal ethBalance, decimal ethPriceUsd, decimal ltvRatio = 0.5m)
        {
            if (ltvRatio is <= 0 or > 1) throw new ArgumentOutOfRangeException(nameof(ltvRatio), "LTV ratio must be between 0 and 1.");
            var ethValueInFiat = ConvertEthToFiat(ethBalance, ethPriceUsd);
            return Math.Round(ethValueInFiat * ltvRatio, 2, MidpointRounding.ToEven);
        }

        /// <inheritdoc/>
        public decimal CalculateStakingYield(decimal principal, decimal annualRatePercent, int days)
        {
            if (days < 0) throw new ArgumentOutOfRangeException(nameof(days), "Days cannot be negative.");
            if (annualRatePercent < 0) throw new ArgumentOutOfRangeException(nameof(annualRatePercent), "Rate cannot be negative.");

            // Simple interest: Principal × Rate × (Days / 365)
            var dailyRate = annualRatePercent / 100m / 365m;
            return Math.Round(principal * dailyRate * days, 6, MidpointRounding.ToEven);
        }

        /// <inheritdoc/>
        public decimal CalculateAutoInvestAmount(decimal availableBalance, decimal thresholdPercent = 0.1m)
        {
            if (thresholdPercent is <= 0 or > 1) throw new ArgumentOutOfRangeException(nameof(thresholdPercent), "Threshold must be between 0 and 1.");
            return Math.Round(availableBalance * thresholdPercent, 2, MidpointRounding.ToEven);
        }
    }
}
