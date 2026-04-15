using Xunit;
using ProjectKakel.Models;
using ProjectKakel.Services;
using System;
using System.Collections.Generic;

namespace ProjectKakel.Tests.Unit
{
    public class RiskAnalyticsServiceTests
    {
        private readonly RiskAnalyticsService _service;

        public RiskAnalyticsServiceTests()
        {
            _service = new RiskAnalyticsService();
        }

        [Fact]
        public void CalculateRiskProfile_WithEmptyHistory_ReturnsInsufficientData()
        {
            // Act
            var result = _service.CalculateRiskProfile("user1", new List<YieldHistory>(), 1000m);

            // Assert
            Assert.Equal("Insufficient Data", result.RiskRating);
        }

        [Fact]
        public void CalculateRiskProfile_WithNullHistory_ReturnsInsufficientData()
        {
            // Act
            var result = _service.CalculateRiskProfile("user1", null, 1000m);

            // Assert
            Assert.Equal("Insufficient Data", result.RiskRating);
        }

        [Fact]
        public void CalculateRiskProfile_WithStableYield_ReturnsLowRisk()
        {
            // Arrange
            var history = new List<YieldHistory>();
            decimal balance = 1000m;
            for (int i = 0; i < 10; i++)
            {
                decimal yield = balance * 0.0002m; // Very stable 0.02% daily
                balance += yield;
                history.Add(new YieldHistory { NewBalance = balance, YieldAmount = yield, Timestamp = DateTime.UtcNow.AddDays(i) });
            }

            // Act
            var result = _service.CalculateRiskProfile("user1", history, balance);

            // Assert
            Assert.Equal("Low", result.RiskRating);
            Assert.True(result.SharpeRatio > 2);
        }

        [Fact]
        public void CalculateRiskProfile_WithVolatileYield_ReturnsHighRisk()
        {
            // Arrange
            var history = new List<YieldHistory>();
            decimal balance = 1000m;
            var random = new Random(42);
            for (int i = 0; i < 10; i++)
            {
                decimal yield = (decimal)(random.NextDouble() * 10 - 5); // Highly volatile
                balance += yield;
                history.Add(new YieldHistory { NewBalance = balance, YieldAmount = yield, Timestamp = DateTime.UtcNow.AddDays(i) });
            }

            // Act
            var result = _service.CalculateRiskProfile("user1", history, balance);

            // Assert
            Assert.Equal("High", result.RiskRating);
        }
    }
}
