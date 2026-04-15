using System;
using ProjectKakel.Models;

namespace ProjectKakel.DTOs
{
    public class ProjectDto
    {
        public int Id { get; set; }
        
        // Flattened Company Info
        public string CompanyName { get; set; } = string.Empty;
        public string CompanyDescription { get; set; } = string.Empty;

        // Flattened Loan Info
        public string LoanAmount { get; set; } = string.Empty;
        public string LoanOwner { get; set; } = string.Empty;
        public string Risk { get; set; } = string.Empty;
        public string LTV { get; set; } = string.Empty;
        public string Securities { get; set; } = string.Empty;
        public string ExtensionPossibility { get; set; } = string.Empty;
        public string DateOfSign { get; set; } = string.Empty;

        // Flattened Interest Info
        public decimal InterestRate { get; set; }
        public string InterestType { get; set; } = string.Empty;
        
        // Flattened Area Info
        public string AreaName { get; set; } = string.Empty;
    }
}
