using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProjectKakel.Repositories
{
    public class ProjectRepository : Repository<Project>, IProjectRepository
    {
        public ProjectRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<IEnumerable<Project>> GetAllProjectsWithDetailsAsync()
        {
            return await _context.Projects
                .Include(p => p.Company)
                .Include(p => p.LoanInformation)
                .Include(p => p.Interest)
                .Include(p => p.Risk)
                .Include(p => p.Area)
                .ToListAsync();
        }
    }
}
