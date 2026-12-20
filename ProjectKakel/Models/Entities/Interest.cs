namespace ProjectKakel.Models
{
	public class Interest
	{
		public int Id { get; set; }
		public decimal IntrestRate { get; set; }   // typo kept as-is from original
		public string? InterestType { get; set; }
		public DateTime EffectiveDate { get; set; }
		public DateTime? EndDate { get; set; }     // nullable — DB column allows NULL
	}
}
