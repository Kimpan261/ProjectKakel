namespace ProjectKakel.Models
{
    public class Financials
    {
        public int Id { get; set; }
        public string? Role { get; set; }
        public string? Name { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Email { get; set; }
        public string? Description { get; set; }
        public DateTime ReportDate { get; set; }
        public decimal TotalAssets { get; set; }
        public decimal TotalLiabilities { get; set; }
        public decimal NetWorth { get; set; }
        public decimal Revenue { get; set; } 
        public decimal Expenses { get; set; } 
        public decimal Profit { get; set; } 
    }
}
