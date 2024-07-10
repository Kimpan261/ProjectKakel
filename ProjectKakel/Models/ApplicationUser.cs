using Microsoft.AspNetCore.Identity;

namespace ProjectKakel.Models
{

    public class ApplicationUser : IdentityUser
    {
        public decimal? AvailableBalance { get; set; }
        public decimal? InvestedBalance { get; set; }
    }
}
