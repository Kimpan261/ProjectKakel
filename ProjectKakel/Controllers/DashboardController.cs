using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Service;
using ProjectKakel.Services;
using System.Threading.Tasks;

namespace ProjectKakel.Controllers
{
    public class DashboardController : Controller
    {
        private readonly IDashboardService _dashboardService;

        public DashboardController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        public async Task<IActionResult> Index()
        {
            var data = await _dashboardService.GetDashboardDataAsync();
            return View(data);
        }

        public async Task<IActionResult> Details(string id)
        {
            var detail = await _dashboardService.GetDetailsAsync(id);
            if (detail == null)
            {
                return NotFound();
            }
            return View(detail);
        }

    }
}
