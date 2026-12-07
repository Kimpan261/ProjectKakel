namespace ProjectKakel.Models
{
    public class TransactionsViewModel
    {
        public List<RecentTransaction> Transactions { get; set; } = new();
        public List<TransactionCategory> Categories { get; set; } = new();
        public string? SelectedType { get; set; }
        public int? SelectedCategoryId { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal TotalDebit { get; set; }
    }
}
