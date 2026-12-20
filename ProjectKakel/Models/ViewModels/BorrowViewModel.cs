using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public class BorrowViewModel
    {
        public decimal AvailableBalance { get; set; }
        public decimal CurrentDebt { get; set; }
        public decimal BorrowingCapacity { get; set; }
        public decimal EthereumBalance { get; set; }

        [Range(100, 50000, ErrorMessage = "Loan amount must be between $100 and $50,000.")]
        public decimal LoanRequestAmount { get; set; }

        [Required]
        [MinLength(10, ErrorMessage = "Please provide a more detailed reason (min 10 chars).")]
        public string LoanReason { get; set; } = string.Empty;

        public string? StatusMessage { get; set; }

        [Required]
        [Range(typeof(bool), "true", "true", ErrorMessage = "You must accept the terms and conditions.")]
        public bool HasAcceptedContract { get; set; }

        [Required(ErrorMessage = "Digital signature is required to accept the loan terms.")]
        [MinLength(2, ErrorMessage = "Please enter your full name as signature.")]
        public string Signature { get; set; } = string.Empty;
    }
}
