using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace ProjectKakel.Services
{
    public class EmailSender : IEmailSender
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmailSender> _logger;

        public EmailSender(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<EmailSender> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            var smtpHost = _configuration["Smtp:Host"];
            var smtpPort = int.TryParse(_configuration["Smtp:Port"], out var parsedPort) ? parsedPort : 587;
            var smtpUser = _configuration["Smtp:Username"];
            var smtpPass = _configuration["Smtp:Password"];
            var fromAddress = _configuration["Smtp:FromAddress"];

            var isResend =
                (!string.IsNullOrWhiteSpace(smtpPass) && smtpPass.StartsWith("re_", StringComparison.Ordinal)) ||
                string.Equals(smtpHost, "smtp.resend.com", StringComparison.OrdinalIgnoreCase);

            if (isResend && !string.IsNullOrWhiteSpace(smtpPass))
            {
                if (string.IsNullOrWhiteSpace(fromAddress))
                    fromAddress = "onboarding@resend.dev";

                await SendViaResendApiAsync(smtpPass, fromAddress, email, subject, htmlMessage);
                return;
            }

            if (string.IsNullOrWhiteSpace(smtpHost) || smtpHost.Contains("SET_VIA_ENV_VAR"))
            {
                _logger.LogWarning("Email skipped for {Email} ({Subject}) — SMTP is not configured.", email, subject);
                return;
            }

            if (string.IsNullOrWhiteSpace(fromAddress))
                fromAddress = "hello@demomailtrap.com";

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(smtpUser, smtpPass),
                EnableSsl = true
            };

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(fromAddress, "BlockLend"),
                Subject = subject,
                Body = htmlMessage,
                IsBodyHtml = true
            };
            mailMessage.To.Add(email);

            try
            {
                await client.SendMailAsync(mailMessage);
                _logger.LogInformation("SMTP email sent to {Email}: {Subject}", email, subject);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMTP error sending email to {Email}: {Subject}", email, subject);
                throw;
            }
        }

        private async Task SendViaResendApiAsync(string apiKey, string fromAddress, string toEmail, string subject, string htmlMessage)
        {
            var client = _httpClientFactory.CreateClient("Resend");
            var fromHeader = fromAddress.Contains('<') ? fromAddress : $"BlockLend <{fromAddress}>";

            var payload = JsonSerializer.Serialize(new
            {
                from = fromHeader,
                to = new[] { toEmail },
                subject,
                html = htmlMessage
            });

            using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var resp = await client.SendAsync(req);
            var body = await resp.Content.ReadAsStringAsync();

            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogError("Resend API returned HTTP {Status} for {Email}: {Body}", (int)resp.StatusCode, toEmail, body);
                throw new InvalidOperationException($"Resend API failed (HTTP {(int)resp.StatusCode}): {body}");
            }

            _logger.LogInformation("Resend email sent to {Email}: {Subject} ({Response})", toEmail, subject, body);
        }
    }
}
