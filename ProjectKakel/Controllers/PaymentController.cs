using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Data;
using ProjectKakel.Models;
using ProjectKakel.Services;
using Stripe.Checkout;
using Microsoft.AspNetCore.RateLimiting;

namespace ProjectKakel.Controllers
{
    [Authorize]
    public class PaymentController : Controller
    {
        private readonly IPaymentService _payment;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<PaymentController> _logger;
        private readonly IConfiguration _config;

        public PaymentController(
            IPaymentService payment,
            UserManager<ApplicationUser> userManager,
            ILogger<PaymentController> logger,
            IConfiguration config)
        {
            _payment = payment;
            _userManager = userManager;
            _logger = logger;
            _config = config;
        }

        // GET /Payment/Deposit
        public async Task<IActionResult> Deposit()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            ViewBag.AvailableBalance = user.AvailableBalance;
            ViewBag.PublishableKey = _config["Stripe:PublishableKey"];
            return View();
        }

        // POST /Payment/CreateSession
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSession(decimal amount)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            if (amount < 10 || amount > 50000)
            {
                TempData["ErrorMessage"] = "Deposit amount must be between $10 and $50,000.";
                return RedirectToAction(nameof(Deposit));
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var successUrl = $"{baseUrl}/Payment/Success";
            var cancelUrl = $"{baseUrl}/Payment/Deposit";

            var checkoutUrl = await _payment.CreateDepositSessionAsync(user.Id, amount, successUrl, cancelUrl);
            return Redirect(checkoutUrl);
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

        // POST /Payment/Webhook  — Stripe posts here, no CSRF/auth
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
