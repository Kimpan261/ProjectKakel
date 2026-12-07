namespace ProjectKakel.Models
{
    public class ProjectCardViewModel
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = "";
        public string CompanyDescription { get; set; } = "";
        public string LoanAmount { get; set; } = "—";
        public string LoanOwner { get; set; } = "—";
        public string Risk { get; set; } = "—";
        public string LTV { get; set; } = "—";
        public string Securities { get; set; } = "—";
        public string ExtensionPossibility { get; set; } = "—";
        public string DateOfSign { get; set; } = "—";
        public decimal InterestRate { get; set; }
        public string InterestType { get; set; } = "—";
        public string AreaName { get; set; } = "—";

        // User Context
        public decimal AvailableBalance { get; set; }

        // Chart Data
        public string ChartLabelsJson { get; set; } = "[]";
        public string ChartValuesJson { get; set; } = "[]";
    }
}
