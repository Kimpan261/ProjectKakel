using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace ProjectKakel.Models
{

    public class ApplicationUser : IdentityUser
    {
        public decimal AvailableBalance { get; set; } = 0.0m;
        public decimal InvestedBalance { get; set; } = 0.0m;
        public decimal CurrentDebt { get; set; } = 0.0m;
        public bool IdentityVerified { get; set; } = false;
        public bool AutoInvestEnabled { get; set; } = false;

        // Ethereum Staking
        public decimal EthereumBalance { get; set; } = 0.0m;
        public decimal StakedEthereum { get; set; } = 0.0m;
        public decimal EthereumCostBasisUsd { get; set; } = 0.0m;

        // Yield Features (Savings Vaults)
        public decimal StakedVaultBalance { get; set; } = 0.0m;
        public decimal StakingYieldEarned { get; set; } = 0.0m;
        public bool IsDripEnabled { get; set; } = true; // Dividend Reinvestment Plan

        // Regulatory & Compliance (MiCA / Sweden)
        public bool AMLPassed { get; set; } = false;
        public bool IsNotPoliticalPerson { get; set; } = false;
        public DateTime? RegulatoryTermsAcceptedAt { get; set; }

        // KYC Verification
        public KycStatus KycStatus { get; set; } = KycStatus.NotSubmitted;
        public string? KycDocumentPath { get; set; }
        public string? KycRejectionReason { get; set; }

        // JWT Authentication
        public string? RefreshToken { get; set; }
        public DateTime? RefreshTokenExpiryTime { get; set; }

        // Navigation property for transactions
        public ICollection<Transactions>? Transactions { get; set; } = new List<Transactions>();
        public ICollection<Notification>? Notifications { get; set; } = new List<Notification>();

        // Profile Customization
        public byte[]? ProfilePicture { get; set; }
        public string? ProfileIcon { get; set; }

        // Optimistic Concurrency Token (SQL Server rowversion)
        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
    }
}
