namespace ProjectKakel.Models
{
	public class Interest
	{
		public int Id { get; set; }
		public decimal IntrestRate { get; set; }
		public string InterestType { get; set; }
		public DateTime EffectiveDate { get; set; }
		public DateTime EndDate { get; set; }
	}
}
