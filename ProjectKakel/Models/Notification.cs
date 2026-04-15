using System;
using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public class Notification
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string? UserId { get; set; }
        public ApplicationUser? User { get; set; }

        [Required]
        [MaxLength(500)]
        public string Message { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public bool IsRead { get; set; } = false;

        // Optional: Type of notification (Success, Warning, Info)
        public string Type { get; set; } = "Info";
    }
}
