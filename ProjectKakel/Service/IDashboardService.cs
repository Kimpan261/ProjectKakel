using ProjectKakel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProjectKakel.Services
{
    public interface IDashboardService
    {
        Task<IEnumerable<ApplicationUser>> GetDashboardDataAsync();
        Task<ApplicationUser?> GetDetailsAsync(string id);
        Task<IEnumerable<Transactions>> GetTransactionHistoryAsync(string userId);
        Task<IEnumerable<Financials>> GetFinancialsAsync();
        Task<IEnumerable<GraphDataDto>> GetGraphDataAsync();

        // CRUD methods for ApplicationUser
        Task<ApplicationUser?> CreateUserAsync(ApplicationUser user);
        Task<ApplicationUser?> UpdateUserAsync(ApplicationUser user);
        Task<bool> DeleteUserAsync(string userId);

        // CRUD methods for Transactions
        Task<Transactions?> CreateTransactionAsync(Transactions transaction);
        Task<Transactions?> UpdateTransactionAsync(Transactions transaction);
        Task<bool> DeleteTransactionAsync(int transactionId);

        // CRUD methods for Financials
        Task<Financials?> CreateFinancialRecordAsync(Financials financial);
        Task<Financials?> UpdateFinancialRecordAsync(Financials financial);
        Task<bool> DeleteFinancialRecordAsync(int financialId);



    }
}
