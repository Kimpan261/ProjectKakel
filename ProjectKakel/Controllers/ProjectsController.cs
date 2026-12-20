using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ProjectKakel.Data;
using ProjectKakel.DTOs;
using ProjectKakel.Mappings;
using ProjectKakel.Models;
using ProjectKakel.Repositories;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class ProjectsController : Controller
    {
        private readonly IProjectRepository _projectRepository;
        private readonly IMemoryCache _cache;
        private readonly ApplicationDbContext _context;

        public ProjectsController(IProjectRepository projectRepository, IMemoryCache cache, ApplicationDbContext context)
        {
            _projectRepository = projectRepository;
            _cache = cache;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            const string cacheKey = "ProjectsListDtos";

            if (!_cache.TryGetValue(cacheKey, out List<ProjectDto>? dtos) || dtos == null)
            {
                var projects = await _projectRepository.GetAllProjectsWithDetailsAsync();
                dtos = projects.Select(p => p.ToDto()).ToList();

                _cache.Set(cacheKey, dtos, new MemoryCacheEntryOptions()
                    .SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
            }

            var availableBalance = await GetCurrentUserAvailableBalanceAsync();

            // Create fresh per-request ViewModels so shared cached DTOs are never mutated across users
            var cards = dtos.Select(d => d.ToCardViewModel(availableBalance)).ToList();
            return View(cards);
        }

        public async Task<IActionResult> Details(int id)
        {
            var project = await _projectRepository.GetProjectWithDetailsByIdAsync(id);
            if (project == null) return NotFound();

            var availableBalance = await GetCurrentUserAvailableBalanceAsync();
            var dto = project.ToDto();
            var vm = dto.ToCardViewModel(availableBalance);

            vm.ChartLabelsJson = JsonSerializer.Serialize(new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug" });
            vm.ChartValuesJson = JsonSerializer.Serialize(new[]
            {
                (double)(dto.Risk == "High" ? 100 : 120),
                105.5, 112.0, 115.3, 122.1, 130.5, 134.2,
                (double)(dto.InterestRate > 10 ? 150 : 140)
            });

            return View(vm);
        }

        private async Task<decimal> GetCurrentUserAvailableBalanceAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return 0m;

            return await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.AvailableBalance)
                .FirstOrDefaultAsync();
        }
    }
}
