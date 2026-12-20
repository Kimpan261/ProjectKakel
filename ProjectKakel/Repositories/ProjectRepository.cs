using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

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
                .AsNoTracking()
                .Include(p => p.Company)
                .Include(p => p.LoanInformation)
                .Include(p => p.Interest)
                .Include(p => p.Risk)
                .Include(p => p.Area)
                .ToListAsync();
        }

        public async Task<Project?> GetProjectWithDetailsByIdAsync(int id)
        {
            return await _context.Projects
                .AsNoTracking()
                .Include(p => p.Company)
                .Include(p => p.LoanInformation)
                .Include(p => p.Interest)
                .Include(p => p.Risk)
                .Include(p => p.Area)
                .FirstOrDefaultAsync(p => p.id == id);
        }
    }
}
