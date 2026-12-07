namespace ProjectKakel.Models
{
    public class InvestmentConditions
    {
        public int Id { get; set; }
        public int? LoanOwnerID { get; set; }
        public string? OrganizationNumber { get; set; }
        public string? LoanAmount { get; set; }
        public int? TrancheID { get; set; }
        public string? Reason { get; set; }
        public string? PaybackPlan { get; set; }
        public string? Interest { get; set; }
        public string? MonthlyInterest { get; set; }
        public string? AmortizationProcedure { get; set; }
        public string? InterestPaymentPlan { get; set; }
        public string? FlexibleTerm { get; set; }
    }
}
