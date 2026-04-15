namespace ProjectKakel.Models
{
	public class Attachment
	{
		public int Id { get; set; }
		public string FileName { get; set; } = string.Empty;
		public string FilePath { get; set; } = string.Empty;
		public string? Description { get; set; }
		public DateTime UploadDate { get; set; }  // was string — must be DateTime to match DB
	}
}
