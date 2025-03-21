using System.Net.Mail;
using System.Net;
using Microsoft.AspNetCore.Identity.UI.Services;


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
        var smtpPort = int.Parse(_configuration["Smtp:Port"]);
        var smtpUser = _configuration["Smtp:Username"];
        var smtpPass = _configuration["Smtp:Password"];

        using var client = new SmtpClient(smtpHost, smtpPort)
        {
            Credentials = new NetworkCredential(smtpUser, smtpPass),
            EnableSsl = true
        };

        var mailMessage = new MailMessage()
        {
            From = new MailAddress("hello@demomailtrap.com"),
            Subject = subject,
            Body = htmlMessage,
            IsBodyHtml = true
        };
        mailMessage.To.Add(email);


        client.Send("from@example.com", "to@example.com", mailMessage.Body, "testbody" );
        System.Console.WriteLine("Sent");


        await client.SendMailAsync(mailMessage);
    }
}
