using FluentValidation.TestHelper;
using ProjectKakel.Models;
using ProjectKakel.Validators;
using Xunit;

namespace ProjectKakel.Tests.Validators
{
    public class LoginApiModelValidatorTests
    {
        private readonly LoginApiModelValidator _validator;

        public LoginApiModelValidatorTests()
        {
            _validator = new LoginApiModelValidator();
        }

        [Fact]
        public void Should_Have_Error_When_Email_Is_Null()
        {
            var model = new LoginApiModel { Email = null, Password = "ValidPassword123" };
            var result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(person => person.Email);
        }

        [Fact]
        public void Should_Have_Error_When_Email_Is_Invalid()
        {
            var model = new LoginApiModel { Email = "notanemail", Password = "ValidPassword123" };
            var result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(person => person.Email)
                  .WithErrorMessage("A valid email is required.");
        }

        [Fact]
        public void Should_Not_Have_Error_When_Email_Is_Valid()
        {
            var model = new LoginApiModel { Email = "valid@example.com", Password = "ValidPassword123" };
            var result = _validator.TestValidate(model);
            result.ShouldNotHaveValidationErrorFor(person => person.Email);
        }

        [Fact]
        public void Should_Have_Error_When_Password_Is_Too_Short()
        {
            var model = new LoginApiModel { Email = "valid@example.com", Password = "short" };
            var result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(person => person.Password)
                  .WithErrorMessage("Password must be at least 6 characters long.");
        }

        [Fact]
        public void Should_Not_Have_Error_When_Password_Is_Valid()
        {
            var model = new LoginApiModel { Email = "valid@example.com", Password = "ValidPassword123" };
            var result = _validator.TestValidate(model);
            result.ShouldNotHaveValidationErrorFor(person => person.Password);
        }
    }
}
