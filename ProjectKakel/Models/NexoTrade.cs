using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ProjectKakel.Models
{
    public class NexoTrade
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string TransactionId { get; set; } // Map to Nexo Id
        
        public DateTimeOffset Timestamp { get; set; } // Map from unix ms Timestamp
        
        public string Symbol { get; set; } // Map from Symbol (e.g. ETHUSDT)
        
        public string Type { get; set; } // Map from Type (e.g. REALIZED_PNL, FUNDING_FEE)
        
        [Column(TypeName = "decimal(18,8)")]
        public decimal Amount { get; set; } // Map from Amount ($)
        
        public string Asset { get; set; } // Map from Asset (e.g. USDT)
        
        public string Side { get; set; } // Map from Side (long/short)
        
        public string DealId { get; set; } // Map from DealId to track positions
    }
}
