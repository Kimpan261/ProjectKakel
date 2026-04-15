using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public class SystemSetting
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Key { get; set; } = string.Empty;

        [Required]
        public string Value { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Type { get; set; } = "Text"; // Text, Number, Boolean

        [StringLength(255)]
        public string? Description { get; set; }

        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
    }
}
