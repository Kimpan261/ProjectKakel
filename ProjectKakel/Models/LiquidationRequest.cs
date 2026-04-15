using System;
using System.ComponentModel.DataAnnotations;
using ProjectKakel.Models;

namespace ProjectKakel.Models
{
    public enum LiquidationRequestStatus
    {
        Pending,
        Approved,
        Rejected,
        Executed
    }

    public class LiquidationRequest
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        [Required]
        public decimal DebtAmount { get; set; }

        [Required]
        public decimal CollateralEthAmount { get; set; }

        [Required]
        public decimal EthPriceAtRequest { get; set; }

        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

        [Required]
        public string RequestedByAdminId { get; set; } = string.Empty;

        public string? ApprovedByAdminId { get; set; }

        public DateTime? ActedAt { get; set; }

        public LiquidationRequestStatus Status { get; set; } = LiquidationRequestStatus.Pending;

        public string? Notes { get; set; }
    }
}
