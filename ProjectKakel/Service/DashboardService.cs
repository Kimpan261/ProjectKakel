using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Service;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace ProjectKakel.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _context;

        public DashboardService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<ApplicationUser>> GetDashboardDataAsync()
        {
            return await _context.Users.Include(u => u.Transactions).ToListAsync();
        }

        public async Task<ApplicationUser?> GetDetailsAsync(string id)
        {
            return await _context.Users.Include(u => u.Transactions).FirstOrDefaultAsync(u => u.Id == id);
        }

        // New method to get transaction history
        public async Task<IEnumerable<Transaction>> GetTransactionHistoryAsync(string userId)
        {
            return await _context.Transactions
                                 .Where(t => t.UserId == userId)
                                 .OrderBy(t => t.Date)
                                 .ToListAsync();
        }
    }
}
