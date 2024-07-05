using Microsoft.CodeAnalysis;

namespace ProjectKakel.Models
{
	public class Project
	{
		public int id { get; set; }
		public int LoanInformationID { get; set; }
		public int TermsOfConditionID { get; set; }
		public int InterestID { get; set; }
		public int SecuritiesID { get; set; }
		public int CompanyID { get; set; }
		public int FinancialsID { get; set; }
		public int AreaID { get; set; }
		public int RiskID { get; set; }
		public int AttachmentID { get; set; }
		public int TrancheID { get; set; }
	}
}
