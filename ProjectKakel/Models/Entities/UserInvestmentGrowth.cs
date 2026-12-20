using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ProjectKakel.Models
{
    public class UserInvestmentGrowth
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey("User")]
        public string ApplicationUserId { get; set; } = string.Empty;

        public ApplicationUser? User { get; set; } // Navigation property

        [Required]
        public DateTime Date { get; set; } = DateTime.UtcNow;

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal InvestedBalance { get; set; }
    }
}
