using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ProjectKakel.Models
{
    public class Organization
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public string? LegalEntityIdentifier { get; set; }
        public string? Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public decimal SharedBalance { get; set; } = 0.0m;

        // Navigation
        public List<OrganizationUser> OrganizationUsers { get; set; } = new();
    }

    public enum OrganizationRole
    {
        Owner,
        Admin,
        Trader,
        Viewer
    }

    public class OrganizationUser
    {
        public int Id { get; set; }

        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        public OrganizationRole Role { get; set; } = OrganizationRole.Viewer;

        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    }
}
