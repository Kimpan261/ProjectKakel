using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProjectKakel.Filters;
using ProjectKakel.Models;
using ProjectKakel.Services;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class PaymentController : Controller
    {
        private readonly IPaymentService _payment;
        private readonly IWithdrawalService _withdrawals;
        private readonly ILoanService _loanService;
        private readonly IPriceOracleService _oracle;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConfiguration _config;

        public PaymentController(
            IPaymentService payment,
            IWithdrawalService withdrawals,
            ILoanService loanService,
            IPriceOracleService oracle,
            UserManager<ApplicationUser> userManager,
            IConfiguration config)
        {
            _payment = payment;
            _withdrawals = withdrawals;
            _loanService = loanService;
            _oracle = oracle;
            _userManager = userManager;
            _config = config;
        }

        // GET /Payment/Deposit
        public async Task<IActionResult> Deposit()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var ethPrice = await _oracle.GetLatestEthPriceUsdAsync();
            var loans = await _loanService.GetUserLoansAsync(user.Id);

            ViewBag.AvailableBalance = user.AvailableBalance;
            ViewBag.EthereumBalance = user.EthereumBalance;
            ViewBag.CurrentDebt = user.CurrentDebt;
            ViewBag.EthPriceUsd = ethPrice;
            ViewBag.PlatformEthWallet = _payment.PlatformEthCustodyAddress;
            ViewBag.ActiveLoans = loans.Where(l => l.Status == LoanStatus.Active).ToList();
            ViewBag.PublishableKey = _config["Stripe:PublishableKey"];
            return View(user);
        }

        // POST /Payment/CreateSession
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSession(
            decimal amount,
            PaymentPurpose purpose = PaymentPurpose.FiatDeposit,
            int? loanId = null)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            decimal minAmount = purpose == PaymentPurpose.LendingFee ? 1m : 10m;
            if (amount < minAmount || amount > 50000m)
            {
                TempData["ErrorMessage"] = $"Amount must be between ${minAmount:N0} and $50,000.";
                return RedirectToAction(nameof(Deposit));
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var successUrl = $"{baseUrl}/Payment/Success";
            var cancelUrl = $"{baseUrl}/Payment/Deposit";

            var checkoutUrl = await _payment.CreateCheckoutSessionAsync(userId, amount, purpose, successUrl, cancelUrl, loanId);
            return Redirect(checkoutUrl);
        }

        // POST /Payment/DepositEthCollateral
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> DepositEthCollateral(decimal ethAmount, string txHash, string? fromWalletAddress)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await _payment.DepositEthereumCollateralAsync(userId, ethAmount, txHash, fromWalletAddress ?? string.Empty);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Deposit));
        }

        // POST /Payment/WithdrawFiat
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> WithdrawFiat(decimal amount, string destinationAccount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var result = await _withdrawals.RequestFiatWithdrawalAsync(user, amount, destinationAccount);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Deposit));
        }

        // POST /Payment/WithdrawEth
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ServiceFilter(typeof(IdempotencyActionFilter))]
        public async Task<IActionResult> WithdrawEth(decimal ethAmount, string destinationWalletAddress)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Unauthorized();

            var result = await _withdrawals.WithdrawEthCollateralAsync(user, ethAmount, destinationWalletAddress);
            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Deposit));
        }

        // GET /Payment/Success?session_id=...
        public async Task<IActionResult> Success(string? session_id)
        {
            var userId = _userManager.GetUserId(User);
            if (!string.IsNullOrEmpty(session_id) && !string.IsNullOrEmpty(userId))
            {
                var confirmed = await _payment.ConfirmCheckoutSessionAsync(session_id, userId);
                ViewBag.PaymentConfirmed = confirmed;
            }

            ViewBag.SessionId = session_id;
            return View();
        }

        // POST /Payment/Webhook — Stripe posts here, no CSRF/auth
        [HttpPost]
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [EnableRateLimiting("WebhookPolicy")]
        public async Task<IActionResult> Webhook()
        {
            var json = await new StreamReader(Request.Body).ReadToEndAsync();
            var signature = Request.Headers["Stripe-Signature"];

            var ok = await _payment.HandleWebhookAsync(json, signature!);
            return ok ? Ok() : BadRequest("Webhook processing failed.");
        }
    }
}
