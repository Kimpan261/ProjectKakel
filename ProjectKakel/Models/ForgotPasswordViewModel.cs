using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public class ForgotPasswordViewModel
    {
        [Required]
        [EmailAddress]
        [Display(Name = "Email")]
        public string? Email { get; set; }
    }

}
