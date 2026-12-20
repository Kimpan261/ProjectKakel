using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    [Authorize(Roles = "Manager,Admin")]
    public class FinancialsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FinancialsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var financials = await _context.Financials.AsNoTracking().ToListAsync();
            var conditions = await _context.InvestmentConditions.AsNoTracking().ToListAsync();

            var vm = new FinancialsViewModel
            {
                Financials = financials,
                Conditions = conditions,
                TotalRevenue = financials.Sum(f => f.Revenue),
                TotalProfit = financials.Sum(f => f.Profit)
            };

            return View(vm);
        }
    }
}
