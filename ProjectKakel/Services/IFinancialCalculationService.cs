namespace ProjectKakel.Services
{
    /// <summary>
    /// Centralises all financial business calculations, making them unit-testable
    /// and decoupled from HTTP/EF concerns.
    /// </summary>
    public interface IFinancialCalculationService
    {
        /// <summary>Converts an ETH amount to its fiat (USD) equivalent.</summary>
        decimal ConvertEthToFiat(decimal ethAmount, decimal ethPriceUsd);

        /// <summary>Converts a fiat (USD) amount to its ETH equivalent.</summary>
        decimal ConvertFiatToEth(decimal fiatAmount, decimal ethPriceUsd);

        /// <summary>
        /// Calculates the maximum borrowing capacity based on ETH collateral and LTV ratio.
        /// </summary>
        /// <param name="ethBalance">User's available ETH balance.</param>
        /// <param name="ethPriceUsd">Current ETH price in USD.</param>
        /// <param name="ltvRatio">Loan-to-Value ratio (default 50%).</param>
        decimal CalculateLoanToValue(decimal ethBalance, decimal ethPriceUsd, decimal ltvRatio = 0.5m);

        /// <summary>
        /// Calculates the yield earned on staked principal over a given number of days.
        /// </summary>
        /// <param name="principal">Staked amount.</param>
        /// <param name="annualRatePercent">Annual yield as a percentage (e.g. 4.2 for 4.2%).</param>
        /// <param name="days">Number of days elapsed.</param>
        decimal CalculateStakingYield(decimal principal, decimal annualRatePercent, int days);

        /// <summary>
        /// Calculates the fiat amount to auto-invest when the threshold is met.
        /// </summary>
        /// <param name="availableBalance">User's current fiat balance.</param>
        /// <param name="thresholdPercent">Fraction to invest automatically (default 10%).</param>
        decimal CalculateAutoInvestAmount(decimal availableBalance, decimal thresholdPercent = 0.1m);
    }
}
