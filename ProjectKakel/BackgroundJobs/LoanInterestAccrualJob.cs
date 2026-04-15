using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.BackgroundJobs;

/// <summary>
/// Daily Hangfire job that compounds interest on all active loans.
/// Rate: AnnualInterestRate / 365 per day (simple daily compound).
/// Triggered automatically by Hangfire at midnight UTC.
/// </summary>
public class LoanInterestAccrualJob
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<LoanInterestAccrualJob> _logger;

    public LoanInterestAccrualJob(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        ILogger<LoanInterestAccrualJob> logger)
    {
        _db = db;
        _userManager = userManager;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 3)]
    public async Task AccrueInterestAsync()
    {
        var activeLoans = await _db.LoanRecords
            .Where(l => l.Status == LoanStatus.Active)
            .ToListAsync();

        if (!activeLoans.Any())
        {
            _logger.LogInformation("LoanInterestAccrual: No active loans to process.");
            return;
        }

        int processed = 0;
        foreach (var loan in activeLoans)
        {
            // Daily compound: balance × (rate / 365)
            var dailyRate = loan.AnnualInterestRate / 100m / 365m;
            var interestToday = Math.Round(loan.OutstandingBalance * dailyRate, 2);

            loan.OutstandingBalance += interestToday;

            // Check if loan has exceeded 30 days past the term end — mark as defaulted
            var termEnd = loan.StartDate.AddMonths(loan.TermMonths);
            if (DateTime.UtcNow > termEnd.AddDays(30))
            {
                loan.Status = LoanStatus.Defaulted;
                _logger.LogWarning("Loan #{LoanId} marked as defaulted for user {UserId}", loan.Id, loan.UserId);
            }

            processed++;
        }

        await _db.SaveChangesAsync();
        _logger.LogInformation("LoanInterestAccrual: Accrued interest on {Count} active loans.", processed);
    }
}
