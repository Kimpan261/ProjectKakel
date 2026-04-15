using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface ITwoFactorService
    {
        Task<string> GenerateQrCodeUriAsync(ApplicationUser user);
        Task<bool> VerifyCodeAsync(ApplicationUser user, string code);
        Task<string> GetAuthenticatorKeyAsync(ApplicationUser user);
    }

    public class TwoFactorService : ITwoFactorService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly UrlEncoder _urlEncoder;
        private const string AuthenticatorUriFormat = "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6";

        public TwoFactorService(UserManager<ApplicationUser> userManager, UrlEncoder urlEncoder)
        {
            _userManager = userManager;
            _urlEncoder = urlEncoder;
        }

        public async Task<string> GetAuthenticatorKeyAsync(ApplicationUser user)
        {
            var unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(unformattedKey))
            {
                await _userManager.ResetAuthenticatorKeyAsync(user);
                unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
            }
            return unformattedKey!;
        }

        public async Task<string> GenerateQrCodeUriAsync(ApplicationUser user)
        {
            var email = await _userManager.GetEmailAsync(user);
            var unformattedKey = await GetAuthenticatorKeyAsync(user);

            return string.Format(
                AuthenticatorUriFormat,
                _urlEncoder.Encode("ProjectKakel"),
                _urlEncoder.Encode(email!),
                unformattedKey);
        }

        public async Task<bool> VerifyCodeAsync(ApplicationUser user, string code)
        {
            // Remove spaces and hyphens
            var verificationCode = code.Replace(" ", string.Empty).Replace("-", string.Empty);

            return await _userManager.VerifyTwoFactorTokenAsync(
                user, _userManager.Options.Tokens.AuthenticatorTokenProvider, verificationCode);
        }
    }
}
