using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ProjectKakel.Models;
using ProjectKakel.Services;
using Microsoft.AspNetCore.RateLimiting;

namespace ProjectKakel.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [EnableRateLimiting("Auth")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly TokenService _tokenService;

        public AuthController(UserManager<ApplicationUser> userManager, TokenService tokenService)
        {
            _userManager = userManager;
            _tokenService = tokenService;

        }

        // POST: api/auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginApiModel model)
        {
            // Basic null or empty checks
            if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrWhiteSpace(model.Password))
            {
                return Problem(
                    detail: "Email and password are required.",
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Bad Request");
            }

            var user = await _userManager.FindByEmailAsync(model.Email);

            if (user != null && await _userManager.CheckPasswordAsync(user, model.Password))
            {
                var token = _tokenService.GenerateToken(user);
                var refreshToken = _tokenService.GenerateRefreshToken();

                user.RefreshToken = refreshToken;
                user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(7); // Token valid for 7 days
                
                await _userManager.UpdateAsync(user);

                return Ok(new TokenApiModel { 
                    AccessToken = token, 
                    RefreshToken = refreshToken 
                });
            }

            return Problem(
                detail: "The credentials provided are incorrect.",
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized");
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] TokenApiModel tokenModel)
        {
            if (tokenModel == null || string.IsNullOrWhiteSpace(tokenModel.AccessToken) || string.IsNullOrWhiteSpace(tokenModel.RefreshToken))
            {
                return BadRequest("Invalid client request");
            }

            var principal = _tokenService.GetPrincipalFromExpiredToken(tokenModel.AccessToken);
            if (principal == null)
            {
                return BadRequest("Invalid access token or refresh token");
            }

            var email = principal.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Email)?.Value;
            if (email == null)
            {
                 return BadRequest("Invalid access token or refresh token");
            }

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null || user.RefreshToken != tokenModel.RefreshToken || user.RefreshTokenExpiryTime <= DateTime.UtcNow)
            {
                return BadRequest("Invalid access token or refresh token");
            }

            var newAccessToken = _tokenService.GenerateToken(user);
            var newRefreshToken = _tokenService.GenerateRefreshToken();

            user.RefreshToken = newRefreshToken;
            await _userManager.UpdateAsync(user);

            return Ok(new TokenApiModel
            {
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken
            });
        }

        [HttpPost("revoke")]
        [Authorize]
        public async Task<IActionResult> Revoke()
        {
            var email = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Email)?.Value;
            if (email == null)
            {
                return Problem(detail: "Could not identify the current user.", statusCode: 400, title: "Bad Request");
            }

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return Problem(detail: "User not found.", statusCode: 404, title: "Not Found");
            }

            // Invalidate the refresh token — subsequent refresh attempts will be rejected
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            await _userManager.UpdateAsync(user);

            return NoContent(); // 204
        }

        [HttpGet("test")]
        public IActionResult Test()
        {
            Console.WriteLine("GET /api/auth/test hit");
            return Ok("Auth controller is active");
        }

    }
}
