using ProjectKakel.Models;
using ProjectKakel.Data;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic;

namespace ProjectKakel.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _context;

        public DashboardService(ApplicationDbContext context)
        {
            _context = context;
        }

        // Existing methods for fetching user data
        public async Task<IEnumerable<ApplicationUser>> GetDashboardDataAsync()
        {
            var userData  = await _context.Users.Include(u => u.Transactions).ToListAsync();
            return userData;
        }

        public async Task<ApplicationUser?> GetDetailsAsync(string id)
        {
            var getDetails = await _context.Users.Include(u => u.Transactions).FirstOrDefaultAsync(u => u.Id == id);
            return getDetails; 
        }

        public async Task<IEnumerable<Transactions>> GetTransactionHistoryAsync(string userId)
        {
            var transactionsHistory = await _context.Transactions
                                 .Where(t => t.UserId == userId)
                                 .OrderBy(t => t.Date)
                                 .ToListAsync();

            return transactionsHistory;  
        }

        // New method to fetch financials data
        public async Task<IEnumerable<Financials>> GetFinancialsAsync()
        {
            var getFinancials = await _context.Financials
                                 .OrderBy(f => f.ReportDate)  
                                 .ToListAsync();
            return getFinancials;  
        }

        // This method fetches the data from the Transactions table and processes it for the graph
        public async Task<IEnumerable<GraphDataDto>> GetGraphDataAsync()
        {
            // Fetch the raw data and project it to GraphDataDto without null checking in the query
            var rawGraphData = await _context.Transactions
                .GroupBy(t => t.TransactionCategory != null ? t.TransactionCategory.CategoryName : "Unknown Category") // Group by CategoryName or default
                .Select(g => new GraphDataDto
                {
                    Category = g.Key ?? "Unknown Category", // Assign default value if g.Key is null
                    TotalAmount = g.Sum(t => t.Amount ?? 0.0m)
                })
                .ToListAsync();

            // Post-process null values in CategoryName
            var graphData = rawGraphData.Select(g => new GraphDataDto
            {
                Category = g.Category ?? "Unknown Category",
                TotalAmount = g.TotalAmount
            });

            return graphData;
        }


        // CRUD for ApplicationUser
        public async Task<ApplicationUser?> CreateUserAsync(ApplicationUser user)
        {
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<ApplicationUser?> UpdateUserAsync(ApplicationUser user)
        {
            _context.Users.Update(user);
            await _context.SaveChangesAsync();
            return user;
        }

        public async Task<bool> DeleteUserAsync(string userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            return true;
        }

        // CRUD for Transactions
        public async Task<Transactions?> CreateTransactionAsync(Transactions transaction)
        {
            _context.Transactions.Add(transaction);
            await _context.SaveChangesAsync();
            return transaction;
        }

        public async Task<Transactions?> UpdateTransactionAsync(Transactions transaction)
        {
            _context.Transactions.Update(transaction);
            await _context.SaveChangesAsync();
            return transaction;
        }

        public async Task<bool> DeleteTransactionAsync(int transactionId)
        {
            var transaction = await _context.Transactions.FindAsync(transactionId);
            if (transaction == null) return false;

            _context.Transactions.Remove(transaction);
            await _context.SaveChangesAsync();
            return true;
        }

        // CRUD for Financials
        public async Task<Financials?> CreateFinancialRecordAsync(Financials financial)
        {
            _context.Financials.Add(financial);
            await _context.SaveChangesAsync();
            return financial;
        }

        public async Task<Financials?> UpdateFinancialRecordAsync(Financials financial)
        {
            _context.Financials.Update(financial);
            await _context.SaveChangesAsync();
            return financial;
        }

        public async Task<bool> DeleteFinancialRecordAsync(int financialId)
        {
            var financial = await _context.Financials.FindAsync(financialId);
            if (financial == null) return false;

            _context.Financials.Remove(financial);
            await _context.SaveChangesAsync();
            return true;
        }
    }


}

