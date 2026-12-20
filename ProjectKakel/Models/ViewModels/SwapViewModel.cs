using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public enum SwapDirection
    {
        FiatToEthereum,
        EthereumToFiat
    }

    public enum OrderType
    {
        Market,
        Limit
    }

    public class SwapViewModel
    {
        [Required]
        [Display(Name = "Direction")]
        public SwapDirection Direction { get; set; }

        [Required]
        [Display(Name = "Order Type")]
        public OrderType OrderType { get; set; } = OrderType.Market;

        [Required]
        [Range(0.00000001, double.MaxValue, ErrorMessage = "Amount must be greater than 0")]
        [Display(Name = "Amount to Swap")]
        public decimal Amount { get; set; }

        [Display(Name = "Target Price (USD)")]
        public decimal? TargetPrice { get; set; }

        // Read-only properties for UI display
        public decimal CurrentFiatBalance { get; set; }
        public decimal CurrentEthBalance { get; set; }
        public decimal CurrentExchangeRate { get; set; }
    }
}
