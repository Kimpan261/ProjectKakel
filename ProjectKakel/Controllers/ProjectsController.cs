using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ProjectKakel.DTOs;
using ProjectKakel.Models;
using ProjectKakel.Data;
using ProjectKakel.Repositories;
using AutoMapper;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class ProjectsController : Controller
    {
        private readonly IProjectRepository _projectRepository;
        private readonly IMemoryCache _cache;
        private readonly IMapper _mapper;
        private readonly ApplicationDbContext _context;

        public ProjectsController(IProjectRepository projectRepository, IMemoryCache cache, IMapper mapper, ApplicationDbContext context)
        {
            _projectRepository = projectRepository;
            _cache = cache;
            _mapper = mapper;
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            const string cacheKey = "ProjectsListCards";
            
            if (!_cache.TryGetValue(cacheKey, out List<ProjectCardViewModel>? cards) || cards == null)
            {
                var projects = await _projectRepository.GetAllProjectsWithDetailsAsync();

                // Map the included Entities to the View Model using AutoMapper
                var dtos = _mapper.Map<List<ProjectDto>>(projects);
                
                cards = dtos.Select(d => new ProjectCardViewModel
                {
                    Id = d.Id,
                    CompanyName = d.CompanyName,
                    CompanyDescription = d.CompanyDescription,
                    LoanAmount = d.LoanAmount,
                    LoanOwner = d.LoanOwner,
                    Risk = d.Risk,
                    LTV = d.LTV,
                    Securities = d.Securities,
                    ExtensionPossibility = d.ExtensionPossibility,
                    DateOfSign = d.DateOfSign,
                    InterestRate = d.InterestRate,
                    InterestType = d.InterestType,
                    AreaName = d.AreaName,
                    AvailableBalance = 0 // Will be set below per-request
                }).ToList();
                
                var cacheOptions = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5));
                _cache.Set(cacheKey, cards, cacheOptions);
            }

            var userName = User.Identity?.Name;
            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserName == userName || u.Email == userName);
            foreach(var c in cards) { c.AvailableBalance = user?.AvailableBalance ?? 0; }

            return View(cards);
        }

        public async Task<IActionResult> Details(int id)
        {
            var p = await _context.Projects.FirstOrDefaultAsync(x => x.id == id);
            if (p == null) return NotFound();

            var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == p.CompanyID);
            var loan = await _context.LoanInformations.FirstOrDefaultAsync(l => l.Id == p.LoanInformationID);
            var interest = await _context.Interests.FirstOrDefaultAsync(i => i.Id == p.InterestID);
            var risk = await _context.Risks.FirstOrDefaultAsync(r => r.Id == p.RiskID);
            var area = await _context.Areas.FirstOrDefaultAsync(a => a.Id == p.AreaID);

            var vm = new ProjectCardViewModel
            {
                Id                   = p.id,
                CompanyName          = company?.Name ?? "Unknown",
                CompanyDescription   = company?.Description ?? "",
                LoanAmount           = loan?.LoanAmount ?? "—",
                LoanOwner            = loan?.LoanOwner ?? "—",
                Risk                 = loan?.Risk ?? risk?.Name ?? "—",
                LTV                  = loan?.LTV ?? "—",
                Securities           = loan?.Securities ?? "—",
                ExtensionPossibility = loan?.ExtensionPossibility ?? "—",
                DateOfSign           = loan?.DateOfSign ?? "—",
                InterestRate         = interest?.IntrestRate ?? 0,
                InterestType         = interest?.InterestType ?? "—",
                AreaName             = area?.Name ?? "—",
                AvailableBalance     = (await _context.Users.FirstOrDefaultAsync(u => u.UserName == User.Identity!.Name || u.Email == User.Identity!.Name))?.AvailableBalance ?? 0,
                ChartLabelsJson      = System.Text.Json.JsonSerializer.Serialize(new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug" }),
                ChartValuesJson      = System.Text.Json.JsonSerializer.Serialize(new[] { 
                    (double)(loan?.Risk == "High" ? 100 : 120), 
                    105.5, 112.0, 115.3, 122.1, 130.5, 134.2, 
                    (double)(interest?.IntrestRate > 10 ? 150 : 140) 
                })
            };

            return View(vm);
        }
    }
}
