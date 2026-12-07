namespace ProjectKakel.Models
{
	public class LoanInformation
	{
		public int Id { get; set; }
		public string? Risk { get; set; }
		public string? LoanAmount { get; set; }
		public int? TrancheID { get; set; }
		public string? LoanOwner { get; set; }
		public string? Reason { get; set; }
		public string? Securities { get; set; }
		public string? LTV { get; set; }
		public int? InterestID { get; set; }
		public string? DateOfSign { get; set; }
		public string? ExtensionPossibility { get; set; }
	}
}
