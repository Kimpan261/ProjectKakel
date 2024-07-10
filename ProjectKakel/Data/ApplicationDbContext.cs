using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Models;

namespace ProjectKakel.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
          : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(e => e.AvailableBalance).HasColumnType("decimal(18,2)").IsRequired(false);
                entity.Property(e => e.InvestedBalance).HasColumnType("decimal(18,2)").IsRequired(false);
            });

            modelBuilder.Entity<IdentityUser>(entity =>
            {
                entity.Property(e => e.Id).HasMaxLength(225);
            });

            modelBuilder.Entity<IdentityRole>(entity =>
            {
                entity.Property(e => e.Id).HasMaxLength(225);
            });

            modelBuilder.Entity<IdentityUserLogin<string>>(entity =>
            {
                entity.Property(e => e.ProviderKey).HasMaxLength(225);
                entity.Property(e => e.LoginProvider).HasMaxLength(225);
            });

            modelBuilder.Entity<IdentityUserToken<string>>(entity =>
            {
                entity.Property(e => e.Name).HasMaxLength(128);
                entity.Property(e => e.LoginProvider).HasMaxLength(128);
            });
        }

        public DbSet<ApplicationUser> ApplicationUsers { get; set; }
    }
}
