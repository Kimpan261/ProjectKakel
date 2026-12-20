using System.Collections.Generic;

namespace ProjectKakel.Models
{
    public class FinancialsViewModel
    {
        public List<Financials> Financials { get; set; } = new List<Financials>();
        public List<InvestmentConditions> Conditions { get; set; } = new List<InvestmentConditions>();

        public decimal TotalRevenue { get; set; }
        public decimal TotalProfit { get; set; }
    }
}
