using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Filters;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class BorrowController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILoanService _loanService;

        public BorrowController(UserManager<ApplicationUser> userManager, ILoanService loanService)
        {
            _userManager = userManager;
            _loanService = loanService;
        }

        // GET /Borrow
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var viewModel = await _loanService.BuildBorrowViewModelAsync(user, TempData["StatusMessage"]?.ToString());
            return View(viewModel);
        }

        // GET /Borrow/MyLoans
        public async Task<IActionResult> MyLoans()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var loans = await _loanService.GetUserLoansAsync(userId);
            return View(loans);
        }

        // POST /Borrow/RequestLoan
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> RequestLoan(BorrowViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _loanService.RequestLoanAsync(user, model);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(result.Succeeded ? nameof(MyLoans) : nameof(Index));
        }

        // POST /Borrow/RepayLoan
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> RepayLoan(int loanId, decimal amount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var result = await _loanService.RepayLoanAsync(user, loanId, amount);
            TempData["StatusMessage"] = result.Message;
            return RedirectToAction(nameof(MyLoans));
        }
    }
}
