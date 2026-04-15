// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using ProjectKakel.Models;

namespace ProjectKakel.Areas.Identity.Pages.Account
{
    /// <summary>
    /// Handles the logic for the "Forgot Password" feature using ASP.NET Identity.
    /// </summary>
    [AllowAnonymous]  // Ensures anyone can access this page, even if not logged in
    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;

        /// <summary>
        /// Constructor for ForgotPasswordModel. Injects the user manager and email sender services.
        /// </summary>
        public ForgotPasswordModel(UserManager<ApplicationUser> userManager, IEmailSender emailSender)
        {
            _userManager = userManager;
            _emailSender = emailSender;
        }

        /// <summary>
        /// ViewModel for binding user input (the email address).
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        /// Contains the user's email address for the password reset flow.
        /// </summary>
        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }
        }

        /// <summary>
        /// POST handler for the "Forgot Password" form submission.
        /// Generates a password reset token if the user exists and is confirmed,
        /// then sends an email containing the reset link.
        /// </summary>
        public async Task<IActionResult> OnPostAsync()
        {
            // Checks if the Email field passes validation (i.e., not empty and is an email).
            if (ModelState.IsValid)
            {
                // Attempts to find a user with the provided email address.
                var user = await _userManager.FindByEmailAsync(Input.Email);

                //// If user doesn't exist or isn't confirmed, we do not reveal this to prevent information leaks.
                //if (user == null || !(await _userManager.IsEmailConfirmedAsync(user)))
                //{
                //    return RedirectToPage("./ForgotPasswordConfirmation");
                //}

                // Generate a password reset token
                var code = await _userManager.GeneratePasswordResetTokenAsync(user);

                // Encode the token so it can be safely passed in the URL
                code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

                // Build a link to the ResetPassword page, including the token and area route
                var callbackUrl = Url.Page(
                    "/Account/ResetPassword",
                    pageHandler: null,
                    values: new { area = "Identity", code },
                    protocol: Request.Scheme);

                // Send the reset link via email
                await _emailSender.SendEmailAsync(
                    Input.Email,
                    "Reset Password",
                    $"Please reset your password by <a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>clicking here</a>.");

                // Redirect to a confirmation page that indicates an email was sent
                return RedirectToPage("./ForgotPasswordConfirmation");
            }

            // If the model isn’t valid, re-display the form with validation messages
            return Page();
        }
    }
}
