using ProjectKakel.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ProjectKakel.Repositories
{
    public interface IProjectRepository : IRepository<Project>
    {
        // Add specific methods for Projects that the generic repository doesn't cover
        Task<IEnumerable<Project>> GetAllProjectsWithDetailsAsync();
    }
}
