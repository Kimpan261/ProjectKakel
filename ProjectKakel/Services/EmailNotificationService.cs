using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using ProjectKakel.Models;

namespace ProjectKakel.Services;

/// <summary>
/// Wraps IEmailSender with pre-styled HTML email templates for key platform events.
/// </summary>
public interface IEmailNotificationService
{
    Task SendDepositConfirmedAsync(string toEmail, decimal amount);
    Task SendLoanApprovedAsync(string toEmail, decimal amount, decimal collateralEth);
    Task SendLoanRepaidAsync(string toEmail, decimal amount, bool fullRepayment, decimal remaining);
    Task SendKycStatusChangedAsync(string toEmail, KycStatus newStatus, string? rejectionReason = null);
    Task SendGeneralNotificationAsync(string toEmail, string subject, string message);
}

public class EmailNotificationService : IEmailNotificationService
{
    private readonly IEmailSender _emailSender;
    private readonly ILogger<EmailNotificationService> _logger;
    private readonly string _baseUrl;

    private const string From = "BlockLend";
    private const string PrimaryColor = "#6c63ff";
    private const string SuccessColor = "#28dc8c";
    private const string DangerColor = "#ff5f5f";

    public EmailNotificationService(
        IEmailSender emailSender,
        ILogger<EmailNotificationService> logger,
        IConfiguration? configuration = null)
    {
        _emailSender = emailSender;
        _logger = logger;
        _baseUrl = (configuration?["App:BaseUrl"] ?? "https://projektliquidity-web-fjfnfjaugdggffbr.swedencentral-01.azurewebsites.net").TrimEnd('/');
    }

    public async Task SendDepositConfirmedAsync(string toEmail, decimal amount)
    {
        var subject = $"✅ Deposit of ${amount:N2} Confirmed — BlockLend";
        var body = BuildTemplate(
            iconEmoji: "💳",
            title: "Deposit Confirmed",
            color: SuccessColor,
            body: $"""
                Your deposit of <strong>${amount:N2}</strong> has been received and credited to your BlockLend account.
                <br/><br/>
                Your new balance is ready to invest, borrow against, or swap to Ethereum.
            """,
            cta: ("Go to Dashboard", $"{_baseUrl}/Dashboard"));
        await TrySendAsync(toEmail, subject, body);
    }

    public async Task SendLoanApprovedAsync(string toEmail, decimal amount, decimal collateralEth)
    {
        var subject = $"🏦 Loan of ${amount:N2} Disbursed — BlockLend";
        var body = BuildTemplate(
            iconEmoji: "🏦",
            title: "Loan Disbursed",
            color: PrimaryColor,
            body: $"""
                Your crypto-backed loan of <strong>${amount:N2}</strong> has been disbursed to your account.
                <br/><br/>
                <strong>{collateralEth:F4} ETH</strong> has been locked as collateral at a 50% LTV ratio.
                You can track and repay your loan from the <em>My Loans</em> page.
            """,
            cta: ("View My Loans", $"{_baseUrl}/Borrow/MyLoans"));
        await TrySendAsync(toEmail, subject, body);
    }

    public async Task SendLoanRepaidAsync(string toEmail, decimal amount, bool fullRepayment, decimal remaining)
    {
        var subject = fullRepayment
            ? "🎉 Loan Fully Repaid — BlockLend"
            : $"✅ Repayment of ${amount:N2} Applied — BlockLend";
        var body = BuildTemplate(
            iconEmoji: fullRepayment ? "🎉" : "✅",
            title: fullRepayment ? "Loan Fully Repaid!" : "Repayment Applied",
            color: SuccessColor,
            body: fullRepayment
                ? "Congratulations — your loan has been fully repaid! Your ETH collateral has been released back to your account."
                : $"""
                    Your repayment of <strong>${amount:N2}</strong> has been applied.
                    <br/>Remaining balance: <strong>${remaining:N2}</strong>
                  """,
            cta: ("View My Loans", $"{_baseUrl}/Borrow/MyLoans"));
        await TrySendAsync(toEmail, subject, body);
    }

    public async Task SendKycStatusChangedAsync(string toEmail, KycStatus newStatus, string? rejectionReason = null)
    {
        var (emoji, title, color, message) = newStatus switch
        {
            KycStatus.Approved => ("✅", "Identity Verified", SuccessColor,
                "Your identity has been verified by our compliance team. Your account is now fully activated — you can now access all platform features."),
            KycStatus.Rejected => ("❌", "KYC Submission Not Approved", DangerColor,
                $"Unfortunately your KYC submission was not approved.<br/><br/><strong>Reason:</strong> {rejectionReason ?? "Please contact support"}<br/><br/>Please re-submit with the correct documents."),
            _ => ("📋", "KYC Submission Received", PrimaryColor,
                "We've received your KYC documents. Our compliance team will review your submission within 1-2 business days.")
        };
        var body = BuildTemplate(emoji, title, color, message, ("Verification Center", $"{_baseUrl}/Verification"));
        await TrySendAsync(toEmail, $"{emoji} {title} — BlockLend", body);
    }

    public async Task SendGeneralNotificationAsync(string toEmail, string subject, string message)
    {
        var body = BuildTemplate(
            iconEmoji: "🔔",
            title: "Notification",
            color: PrimaryColor,
            body: message);
        await TrySendAsync(toEmail, subject, body);
    }

    private async Task TrySendAsync(string toEmail, string subject, string html)
    {
        try { await _emailSender.SendEmailAsync(toEmail, subject, html); }
        catch (Exception ex) { _logger.LogError(ex, "Failed to send email to {Email}: {Subject}", toEmail, subject); }
    }

    private static string BuildTemplate(string iconEmoji, string title, string color, string body, (string Label, string Url)? cta = null)
    {
        var ctaHtml = cta.HasValue
            ? $"""<div style="text-align:center;margin-top:28px"><a href="{cta.Value.Url}" style="background:{color};color:#fff;padding:12px 32px;border-radius:10px;text-decoration:none;font-weight:600;font-size:0.95rem">{cta.Value.Label}</a></div>"""
            : "";
        return $"""
            <div style="font-family:Inter,sans-serif;background:#0d0d1e;color:#fff;padding:40px;max-width:520px;margin:0 auto;border-radius:20px;border:1px solid rgba(255,255,255,0.08)">
                <div style="text-align:center;font-size:2.5rem;margin-bottom:12px">{iconEmoji}</div>
                <h2 style="text-align:center;color:{color};margin:0 0 20px">{title}</h2>
                <div style="color:rgba(255,255,255,0.75);line-height:1.8;font-size:0.95rem">
                    {body}
                </div>
                {ctaHtml}
                <p style="text-align:center;color:rgba(255,255,255,0.3);font-size:0.75rem;margin-top:32px">⬡ BlockLend · Crypto-Backed Liquidity Platform</p>
            </div>
            """;
    }
}
