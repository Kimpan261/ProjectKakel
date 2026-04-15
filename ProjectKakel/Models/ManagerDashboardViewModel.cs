using System.Collections.Generic;

namespace ProjectKakel.Models
{
    public class ManagerDashboardViewModel
    {
        public List<Project> ActiveProjects { get; set; } = new List<Project>();
        public List<Risk> RiskProfiles { get; set; } = new List<Risk>();
        public List<Transactions> PendingApprovals { get; set; } = new List<Transactions>();
        
        public int TotalProjects { get; set; }
        public int TotalRiskProfiles { get; set; }
        public int TotalApprovalsPending { get; set; }
    }
}
