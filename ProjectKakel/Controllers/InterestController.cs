using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System.Threading.Tasks;
using System.Linq;

namespace ProjectKakel.Controllers
{
    [Authorize(Roles = "Manager,Admin")]
    public class InterestController : Controller
    {
        private readonly ApplicationDbContext _context;

        public InterestController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var interests = await _context.Interests
                .AsNoTracking()
                .OrderByDescending(i => i.EffectiveDate)
                .ToListAsync();
            return View(interests);
        }

        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,IntrestRate,InterestType,EffectiveDate,EndDate")] Interest interest)
        {
            if (ModelState.IsValid)
            {
                _context.Add(interest);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(interest);
        }
    }
}
