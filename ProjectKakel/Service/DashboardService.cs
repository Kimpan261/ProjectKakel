using ProjectKakel.Data;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Models;
using ProjectKakel.Service;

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
            return await _context.Users.ToListAsync();
        }

        public async Task<ApplicationUser?> GetDetailsAsync(string id)
        {
            return await _context.Users.FindAsync(id);
        }
    }
}
