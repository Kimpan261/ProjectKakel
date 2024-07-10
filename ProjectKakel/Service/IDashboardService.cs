using ProjectKakel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProjectKakel.Services
{
    public interface IDashboardService
    {
        Task<IEnumerable<ApplicationUser>> GetDashboardDataAsync();
        Task<ApplicationUser?> GetDetailsAsync(string id);
    }
}
