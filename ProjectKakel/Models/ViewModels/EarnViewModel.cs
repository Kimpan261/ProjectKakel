using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public class EarnViewModel
    {
        public decimal AvailableBalance { get; set; }
        public decimal InvestedBalance { get; set; }

        public decimal EthereumBalance { get; set; }
        public decimal StakedEthereum { get; set; }

        [Range(0.0001, double.MaxValue, ErrorMessage = "Amount must be greater than 0.")]
        public decimal DepositAmount { get; set; }

        [Range(0.0001, double.MaxValue, ErrorMessage = "Amount must be greater than 0.")]
        public decimal StakeAmount { get; set; }

        [Range(0.0001, double.MaxValue, ErrorMessage = "Amount must be greater than 0.")]
        public decimal StakeEthAmount { get; set; }
        
        public bool AutoInvestEnabled { get; set; }
        public bool AMLPassed { get; set; }
        public bool NeedsRegulatoryAcceptance { get; set; }
        public string? StatusMessage { get; set; }
    }
}
