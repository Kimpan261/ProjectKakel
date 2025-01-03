using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace ProjectKakel.Models
{

    public class ApplicationUser : IdentityUser
    {
        public decimal? AvailableBalance { get; set; } = 0.0m;
        public decimal? InvestedBalance { get; set; } = 0.0m;

        // Navigation property for transactions
        public ICollection<Transactions>? Transactions { get; set; } = new List<Transactions>();
    }
}
