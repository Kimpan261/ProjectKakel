namespace ProjectKakel.DTOs
{
    public class UserDto
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public decimal AvailableBalance { get; set; }
        public decimal InvestedBalance { get; set; }
        public decimal EthereumBalance { get; set; }
        public bool IdentityVerified { get; set; }
        public bool AMLPassed { get; set; }
    }
}
