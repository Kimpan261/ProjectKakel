using System.Collections.Generic;

namespace ProjectKakel.Models.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int VerifiedUsers { get; set; }
        public int UnverifiedUsers { get; set; }

        public decimal TotalAvailableFiat { get; set; }
        public decimal TotalInvestedFiat { get; set; }
        public decimal TotalOutstandingDebt { get; set; }

        public decimal TotalPlatformEthereum { get; set; }
        public decimal TotalStakedEthereum { get; set; }

        public IEnumerable<AuditLog> RecentActivity { get; set; } = new List<AuditLog>();

        // Phase 2 metrics
        public int KycPendingCount { get; set; }
        public int TotalActiveLoans { get; set; }
        public decimal TotalLoanOutstanding { get; set; }
    }
}
