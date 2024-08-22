using ProjectKakel.Models;
using System;
using System.ComponentModel.DataAnnotations;

public class Transaction
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    [Required]
    public decimal Amount { get; set; } = 0.0m;

    [Required]
    public DateTime Date { get; set; } = DateTime.Now;

    [Required]
    public string Type { get; set; } = string.Empty; // e.g., "Credit", "Debit"
}
