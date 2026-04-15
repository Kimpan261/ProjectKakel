using System;
using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public enum LimitOrderStatus
    {
        Open,
        Filled,
        Cancelled,
        Expired
    }

    public enum LimitOrderType
    {
        BuyEmail, // Buy ETH with USD
        SellEth    // Sell ETH for USD
    }

    public class LimitOrder
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        [Required]
        public LimitOrderType OrderType { get; set; }

        [Required]
        public decimal TargetPrice { get; set; } // Price in USD

        [Required]
        public decimal Amount { get; set; } // Amount of ETH to buy/sell

        public decimal TotalUsdValue => TargetPrice * Amount;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ExecutedAt { get; set; }

        public LimitOrderStatus Status { get; set; } = LimitOrderStatus.Open;

        public string? TransactionHash { get; set; } // Internal reference
    }
}
