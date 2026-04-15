namespace ProjectKakel.Models
{
	public class Project
	{
		public int id { get; set; }
		public int? LoanInformationID { get; set; }   // nullable — DB uses ON DELETE SET NULL
		public int? TermsOfConditionID { get; set; }
		public int? InterestID { get; set; }
		public int? SecuritiesID { get; set; }
		public int? CompanyID { get; set; }
		public int? FinancialsID { get; set; }
		public int? AreaID { get; set; }
		public int? RiskID { get; set; }
		public int? AttachmentID { get; set; }
		public int? TrancheID { get; set; }

		// Navigation properties for EF Core / AutoMapper
		public virtual LoanInformation? LoanInformation { get; set; }
		public virtual TermsOfCondition? TermsOfCondition { get; set; }
		public virtual Interest? Interest { get; set; }
		public virtual Securities? Securities { get; set; }
		public virtual Company? Company { get; set; }
		public virtual Financials? Financials { get; set; }
		public virtual Area? Area { get; set; }
		public virtual Risk? Risk { get; set; }
		public virtual Attachment? Attachment { get; set; }
		public virtual Tranche? Tranche { get; set; }
	}
}
