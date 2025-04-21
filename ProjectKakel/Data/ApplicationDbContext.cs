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

            // Configure ApplicationUser properties
            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(e => e.AvailableBalance)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired(false); // Allow null values for AvailableBalance
                entity.Property(e => e.InvestedBalance)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired(false); // Allow null values for InvestedBalance

                // Optionally configure the IdentityUser properties like Id if needed directly on ApplicationUser
                entity.Property(e => e.Id).HasMaxLength(225);
            });

            // Configure Transaction properties
            modelBuilder.Entity<Transactions>(entity =>
            {
                entity.HasKey(t => t.Id); // Set Id as the primary key
                entity.Property(t => t.Amount)
                      .HasColumnType("decimal(18,2)"); // Specify the column type for Amount
                entity.Property(t => t.Date)
                      .IsRequired(); // Make Date property required

                // Define the relationship between Transaction and ApplicationUser
                entity.HasOne(t => t.User)
                      .WithMany(u => u.Transactions)
                      .HasForeignKey(t => t.UserId);
            });
        }

        // Define DbSet properties for custom entities like Transaction
        public DbSet<UserInvestmentGrowth> InvestmentGrowths { get; set; }
        public DbSet<Transactions> Transactions { get; set; }
        public DbSet<Financials> Financials { get; set; }
        public DbSet<Transactions> TransactionCategories { get; set; }

        public DbSet<Transactions> TransactionStatuses { get; set; }

        public DbSet<Transactions> AssetImpacts { get; set; }
        public DbSet<Transactions> Name { get; set; }
        public DbSet<Transactions> Impact { get; set; }



    }
}
