using System.Net.Mail;
using System.Net;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Configuration;

namespace ProjectKakel.Services
{
    public class EmailSender : IEmailSender
    {
        private readonly IConfiguration _configuration;

        public EmailSender(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            // Read SMTP settings from appsettings.json
            var smtpHost = _configuration["Smtp:Host"];
            var smtpPort = int.TryParse(_configuration["Smtp:Port"], out var parsedPort) ? parsedPort : 587;
            var smtpUser = _configuration["Smtp:Username"];
            var smtpPass = _configuration["Smtp:Password"];

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                Credentials = new NetworkCredential(smtpUser, smtpPass),
                EnableSsl = true
            };

            var fromAddress = _configuration["Smtp:FromAddress"];
            if (string.IsNullOrWhiteSpace(fromAddress)) fromAddress = "hello@demomailtrap.com";

            var mailMessage = new MailMessage()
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
                System.Console.WriteLine($"Email successfully sent to {email}");
            }
            catch (SmtpException ex)
            {
                // Log the error but don't crash the request if we hit a rate limit or SMTP error
                System.Console.WriteLine($"SMTP Error sending email to {email}: {ex.Message}");
            }
            catch (Exception ex)
            {
                System.Console.WriteLine($"Error sending email to {email}: {ex.Message}");
            }
        }
    }
}
