using ProjectKakel.Models;

namespace ProjectKakel.Repositories
{
    public interface IProjectRepository : IRepository<Project>
    {
        Task<IEnumerable<Project>> GetAllProjectsWithDetailsAsync();
        Task<Project?> GetProjectWithDetailsByIdAsync(int id);
    }
}
