using ProjectKakel.Services;
using Xunit;

namespace ProjectKakel.Tests.Services
{
    public class FinancialCalculationServiceTests
    {
        private readonly IFinancialCalculationService _sut = new FinancialCalculationService();

        // ── ConvertEthToFiat ──────────────────────────────────────────────────

        [Fact]
        public void ConvertEthToFiat_ReturnsCorrectAmount()
        {
            var result = _sut.ConvertEthToFiat(2m, 3200m);
            Assert.Equal(6400.00m, result);
        }

        [Fact]
        public void ConvertEthToFiat_ThrowsWhenProceZero()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.ConvertEthToFiat(1m, 0m));
        }

        [Fact]
        public void ConvertEthToFiat_ReturnsZeroForZeroEth()
        {
            var result = _sut.ConvertEthToFiat(0m, 3200m);
            Assert.Equal(0m, result);
        }

        // ── ConvertFiatToEth ──────────────────────────────────────────────────

        [Fact]
        public void ConvertFiatToEth_ReturnsCorrectAmount()
        {
            // 3200 USD at 3200 USD/ETH = 1 ETH
            var result = _sut.ConvertFiatToEth(3200m, 3200m);
            Assert.Equal(1.000000m, result);
        }

        [Fact]
        public void ConvertFiatToEth_RoundsToSixDecimalPlaces()
        {
            // 100 USD at 3000 USD/ETH = 0.033333... ETH → rounded to 0.033333
            var result = _sut.ConvertFiatToEth(100m, 3000m);
            Assert.Equal(0.033333m, result);
        }

        [Fact]
        public void ConvertFiatToEth_ThrowsWhenPriceNegative()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.ConvertFiatToEth(100m, -1m));
        }

        // ── CalculateLoanToValue ──────────────────────────────────────────────

        [Fact]
        public void CalculateLoanToValue_DefaultFiftyPercentLtv()
        {
            // 2 ETH at $3000 = $6000 collateral → 50% LTV = $3000 max loan
            var result = _sut.CalculateLoanToValue(2m, 3000m);
            Assert.Equal(3000.00m, result);
        }

        [Fact]
        public void CalculateLoanToValue_CustomLtvRatio()
        {
            // 1 ETH at $4000 = $4000 collateral → 75% LTV = $3000
            var result = _sut.CalculateLoanToValue(1m, 4000m, 0.75m);
            Assert.Equal(3000.00m, result);
        }

        [Fact]
        public void CalculateLoanToValue_ThrowsWhenLtvOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.CalculateLoanToValue(1m, 3000m, 0m));
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.CalculateLoanToValue(1m, 3000m, 1.1m));
        }

        // ── CalculateStakingYield ─────────────────────────────────────────────

        [Fact]
        public void CalculateStakingYield_ReturnsCorrectAnnualYield()
        {
            // $1000 at 4.2% for 365 days = $42
            var result = _sut.CalculateStakingYield(1000m, 4.2m, 365);
            Assert.Equal(42.000000m, result);
        }

        [Fact]
        public void CalculateStakingYield_ReturnsZeroForZeroDays()
        {
            var result = _sut.CalculateStakingYield(1000m, 4.2m, 0);
            Assert.Equal(0m, result);
        }

        [Fact]
        public void CalculateStakingYield_ThrowsWhenDaysNegative()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.CalculateStakingYield(1000m, 4.2m, -1));
        }

        // ── CalculateAutoInvestAmount ─────────────────────────────────────────

        [Fact]
        public void CalculateAutoInvestAmount_DefaultTenPercent()
        {
            var result = _sut.CalculateAutoInvestAmount(5000m);
            Assert.Equal(500.00m, result);
        }

        [Fact]
        public void CalculateAutoInvestAmount_CustomThreshold()
        {
            var result = _sut.CalculateAutoInvestAmount(1000m, 0.25m);
            Assert.Equal(250.00m, result);
        }

        [Fact]
        public void CalculateAutoInvestAmount_ThrowsWhenThresholdInvalid()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.CalculateAutoInvestAmount(1000m, 0m));
            Assert.Throws<ArgumentOutOfRangeException>(() => _sut.CalculateAutoInvestAmount(1000m, 1.5m));
        }
    }
}
