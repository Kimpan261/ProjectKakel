using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    /// <summary>
    /// Tracks an individual user's loan. Replaces the ad-hoc CurrentDebt simulation.
    /// </summary>
    public class LoanRecord
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public required string UserId { get; set; }
        public ApplicationUser? User { get; set; }

        /// <summary>Original loan amount disbursed.</summary>
        [Required]
        public decimal Principal { get; set; }

        /// <summary>Outstanding balance (principal + accrued interest).</summary>
        public decimal OutstandingBalance { get; set; }

        /// <summary>Annual interest rate as a percentage (e.g. 8.5 = 8.5% p.a.).</summary>
        public decimal AnnualInterestRate { get; set; } = 8.5m;

        /// <summary>Loan term in months.</summary>
        public int TermMonths { get; set; } = 12;

        /// <summary>ETH locked as collateral at origination.</summary>
        public decimal CollateralEthAmount { get; set; }

        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime? PaidOffDate { get; set; }

        public LoanStatus Status { get; set; } = LoanStatus.Active;

        /// <summary>User-provided reason for the loan (from BorrowViewModel.LoanReason).</summary>
        [MaxLength(500)]
        public string? Purpose { get; set; }
    }

    public enum LoanStatus
    {
        Active,
        PaidOff,
        Defaulted
    }
}
