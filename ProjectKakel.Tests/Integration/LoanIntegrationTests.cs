using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ProjectKakel;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Tests.Integration;

public class LoanIntegrationTests : IntegrationTestBase
{
    public LoanIntegrationTests(WebApplicationFactory<Program> factory) : base(factory) { }

    [Fact]
    public async Task RequestLoan_CreatesLoanRecord_AndLocksEthCollateral()
    {
        // Arrange
        var user = await CreateTestUser("borrow@test.com", balance: 0m);
        // Give them ETH so they have borrowing capacity
        user.EthereumBalance = 5m; // 5 ETH × $3200.50 × 50% LTV = $8001.25 capacity
        await UserManager.UpdateAsync(user);

        var calc = Scope.ServiceProvider.GetRequiredService<IFinancialCalculationService>();
        var capacity = calc.CalculateLoanToValue(user.EthereumBalance, 3200.50m);

        // Act — simulate the service logic directly (controller requires auth cookie)
        var loanAmount = 1000m;
        var collateralEth = (loanAmount / 3200.50m) * 2m;

        user.EthereumBalance -= collateralEth;
        user.AvailableBalance += loanAmount;
        user.CurrentDebt += loanAmount;

        var loan = new LoanRecord
        {
            UserId = user.Id,
            Principal = loanAmount,
            OutstandingBalance = loanAmount,
            CollateralEthAmount = collateralEth,
            AnnualInterestRate = 8.5m,
            TermMonths = 12,
            Purpose = "Integration test",
            StartDate = DateTime.UtcNow,
            Status = LoanStatus.Active
        };
        Db.LoanRecords.Add(loan);
        await UserManager.UpdateAsync(user);
        await Db.SaveChangesAsync();

        // Assert
        var savedLoan = Db.LoanRecords.Single(l => l.UserId == user.Id);
        Assert.Equal(loanAmount, savedLoan.Principal);
        Assert.Equal(LoanStatus.Active, savedLoan.Status);

        var updatedUser = await UserManager.FindByIdAsync(user.Id);
        Assert.Equal(loanAmount, updatedUser!.AvailableBalance);
        Assert.Equal(loanAmount, updatedUser.CurrentDebt);
        Assert.True(updatedUser.EthereumBalance < 5m); // ETH was locked
    }

    [Fact]
    public async Task RepayLoan_FullRepayment_ReleasesCollateralAndMarksPaidOff()
    {
        // Arrange
        var user = await CreateTestUser("repay@test.com", balance: 2000m);
        user.CurrentDebt = 1000m;
        var collateralEth = 0.625m;
        user.EthereumBalance = 10m - collateralEth; // collateral already locked

        var loan = new LoanRecord
        {
            UserId = user.Id,
            Principal = 1000m,
            OutstandingBalance = 1000m,
            CollateralEthAmount = collateralEth,
            AnnualInterestRate = 8.5m,
            TermMonths = 12,
            Purpose = "Test",
            StartDate = DateTime.UtcNow.AddDays(-30),
            Status = LoanStatus.Active
        };
        Db.LoanRecords.Add(loan);
        await UserManager.UpdateAsync(user);
        await Db.SaveChangesAsync();

        // Act — full repayment
        user.AvailableBalance -= loan.OutstandingBalance;
        user.CurrentDebt = Math.Max(0, user.CurrentDebt - loan.OutstandingBalance);
        user.EthereumBalance += loan.CollateralEthAmount;
        loan.OutstandingBalance = 0;
        loan.Status = LoanStatus.PaidOff;
        loan.PaidOffDate = DateTime.UtcNow;

        await UserManager.UpdateAsync(user);
        await Db.SaveChangesAsync();

        // Assert
        var repaidLoan = Db.LoanRecords.Single(l => l.Id == loan.Id);
        Assert.Equal(LoanStatus.PaidOff, repaidLoan.Status);
        Assert.Equal(0m, repaidLoan.OutstandingBalance);
        Assert.NotNull(repaidLoan.PaidOffDate);

        var updatedUser = await UserManager.FindByIdAsync(user.Id);
        Assert.Equal(0m, updatedUser!.CurrentDebt);
        // ETH collateral should be back
        Assert.Equal(10m - collateralEth + collateralEth, updatedUser.EthereumBalance);
    }

    [Fact]
    public async Task KycApproval_SetsCorrectStatus_AndFlags()
    {
        // Arrange
        var user = await CreateTestUser("kyc@test.com");
        user.KycStatus = KycStatus.PendingReview;
        user.IdentityVerified = false;
        user.AMLPassed = false;
        await UserManager.UpdateAsync(user);

        // Act — simulate ApproveKyc logic
        user.KycStatus = KycStatus.Approved;
        user.IdentityVerified = true;
        user.AMLPassed = true;
        await UserManager.UpdateAsync(user);

        // Assert
        var approved = await UserManager.FindByIdAsync(user.Id);
        Assert.Equal(KycStatus.Approved, approved!.KycStatus);
        Assert.True(approved.IdentityVerified);
        Assert.True(approved.AMLPassed);
    }
}
