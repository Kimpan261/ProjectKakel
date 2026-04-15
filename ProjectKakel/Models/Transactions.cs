using ProjectKakel.Models;
using System;
using System.ComponentModel.DataAnnotations;

public class Transactions
{
    [Key]
    public int Id { get; set; } // Primary key for the transaction

    [Required]
    public ApplicationUser? User { get; set; } // Navigation property representing the user involved in the transaction

    [Required]
    public string? UserId { get; set; } // Foreign key reference to the ApplicationUser (stored in AspNetUsers)

    [Required]
    [Range(0.01, Double.MaxValue, ErrorMessage = "Amount must be greater than 0.")]
    public decimal? Amount { get; set; } // The amount of the transaction (either credit or debit)

    [Required]
    public DateTime Date { get; set; } = DateTime.Now; // The date when the transaction was made, defaulting to the current date/time

    [Required]
    public TransactionType Type { get; set; } = TransactionType.Credit; // The type of transaction

    [MaxLength(500)]
    public string? Description { get; set; } // A brief description or note about the transaction

    [Required]
    public int TransactionCategoryId { get; set; } // Foreign key // The category of the transaction (e.g., "Investment", "Withdrawal")
    public TransactionCategory? TransactionCategory { get; set; }

    [Required]
    public int TransactionStatusId { get; set; } // Foreign key // The current status of the transaction (e.g., "Pending", "Completed")
    public TransactionStatus? TransactionStatus { get; set; }

    [Required]
    public int IsAssetImpactingId { get; set; } // Foreign key // Indicator if the transaction affects liabilities
    public AssetImpact? IsAssetImpacting { get; set; } // Indicator if the transaction affects assets
}

public class TransactionCategory
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string? CategoryName { get; set; }
}

public class TransactionStatus
{
    public int Id { get; set; }
    [MaxLength(100)]
    public string? StatusName { get; set; }
}

public class AssetImpact
{
    public int Id { get; set; }
    [MaxLength(10)]
    public string? ImpactStatus { get; set; } // Yes or No
}

public enum TransactionType
{
    Credit,
    Debit
}
