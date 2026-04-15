using ProjectKakel.Models;

namespace ProjectKakel.Services
{
    public interface IAccountService
    {
        Task<ApplicationUser> GetUserByIdAsync(string userId);
        Task UpdateUserBalancesAsync(string userId, decimal availableBalance, decimal investedBalance);
    }
}
