using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Data;
using ProjectKakel.Models;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class OrganizationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public OrganizationController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var userOrgs = await _context.OrganizationUsers
                .Include(ou => ou.Organization)
                .Where(ou => ou.UserId == user.Id)
                .Select(ou => ou.Organization)
                .ToListAsync();

            return View(userOrgs);
        }

        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Organization model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (!ModelState.IsValid) return View(model);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                model.CreatedAt = DateTime.UtcNow;
                _context.Organizations.Add(model);
                await _context.SaveChangesAsync();

                var orgUser = new OrganizationUser
                {
                    OrganizationId = model.Id,
                    UserId = user.Id,
                    Role = OrganizationRole.Admin,
                    JoinedAt = DateTime.UtcNow
                };

                _context.OrganizationUsers.Add(orgUser);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = "Organization created successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError("", "Error creating organization.");
                return View(model);
            }
        }

        public async Task<IActionResult> Details(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var org = await _context.Organizations
                .Include(o => o.OrganizationUsers)
                    .ThenInclude(ou => ou.User)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (org == null) return NotFound();

            // Security check
            if (!org.OrganizationUsers.Any(ou => ou.UserId == user.Id))
                return Forbid();

            return View(org);
        }
    }
}
