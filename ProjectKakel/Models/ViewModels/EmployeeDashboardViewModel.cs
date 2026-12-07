using System.Collections.Generic;

namespace ProjectKakel.Models
{
    public class EmployeeDashboardViewModel
    {
        public List<ApplicationUser> PendingKycUsers { get; set; } = new List<ApplicationUser>();
        public int TotalVerifiedUsers { get; set; }
        public int TotalPendingKyc { get; set; }
        public int TotalActiveUsers { get; set; }
    }
}
