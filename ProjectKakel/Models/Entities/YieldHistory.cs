using System;

namespace ProjectKakel.Models
{
    public class YieldHistory
    {
        public int Id { get; set; }
        public string? UserId { get; set; }
        public ApplicationUser? User { get; set; }
        public decimal YieldAmount { get; set; }
        public decimal NewBalance { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
