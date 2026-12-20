using ProjectKakel.DTOs;
using ProjectKakel.Models;

namespace ProjectKakel.Mappings
{
    public static class ProjectMappings
    {
        public static ProjectDto ToDto(this Project src) => new()
        {
            Id = src.id,
            CompanyName = src.Company?.Name ?? "Unknown",
            CompanyDescription = src.Company?.Description ?? string.Empty,
            LoanAmount = src.LoanInformation?.LoanAmount ?? "—",
            LoanOwner = src.LoanInformation?.LoanOwner ?? "—",
            Risk = !string.IsNullOrEmpty(src.LoanInformation?.Risk)
                ? src.LoanInformation!.Risk
                : src.Risk?.Name ?? "—",
            LTV = src.LoanInformation?.LTV ?? "—",
            Securities = src.LoanInformation?.Securities ?? "—",
            ExtensionPossibility = src.LoanInformation?.ExtensionPossibility ?? "—",
            DateOfSign = src.LoanInformation?.DateOfSign ?? "—",
            InterestRate = src.Interest?.IntrestRate ?? 0m,
            InterestType = src.Interest?.InterestType ?? "—",
            AreaName = src.Area?.Name ?? "—"
        };

        public static ProjectCardViewModel ToCardViewModel(this ProjectDto d, decimal availableBalance) => new()
        {
            Id = d.Id,
            CompanyName = d.CompanyName,
            CompanyDescription = d.CompanyDescription,
            LoanAmount = d.LoanAmount,
            LoanOwner = d.LoanOwner,
            Risk = d.Risk,
            LTV = d.LTV,
            Securities = d.Securities,
            ExtensionPossibility = d.ExtensionPossibility,
            DateOfSign = d.DateOfSign,
            InterestRate = d.InterestRate,
            InterestType = d.InterestType,
            AreaName = d.AreaName,
            AvailableBalance = availableBalance
        };
    }
}
