using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;


namespace ProjectKakel.Services
{
    public class StoredProcedureService : IStoredProcedureService
    {
        private readonly ApplicationDbContext _context;

        public StoredProcedureService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task ExecuteStoredProcedureAsync(string storedProcedureName)
        {
            var sql = $"EXEC {storedProcedureName}";
            await _context.Database.ExecuteSqlRawAsync(sql);
        }
    }
}
