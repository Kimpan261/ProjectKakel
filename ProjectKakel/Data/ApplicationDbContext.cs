using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ProjectKakel.Models;

namespace ProjectKakel.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        private readonly IHttpContextAccessor? _httpContextAccessor;
        public bool SuppressAuditLogging { get; set; }

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options,
            IHttpContextAccessor? httpContextAccessor = null)
          : base(options)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public DbSet<YieldHistory> YieldHistories { get; set; }
        public DbSet<LiquidationRequest> LiquidationRequests { get; set; }
        public DbSet<Organization> Organizations { get; set; }
        public DbSet<OrganizationUser> OrganizationUsers { get; set; }
        public DbSet<LimitOrder> LimitOrders { get; set; }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (SuppressAuditLogging)
            {
                return await base.SaveChangesAsync(cancellationToken);
            }

            var auditEntries = OnBeforeSaveChanges();
            var result = await base.SaveChangesAsync(cancellationToken);
            await OnAfterSaveChanges(auditEntries);
            return result;
        }

        private List<AuditEntry> OnBeforeSaveChanges()
        {
            ChangeTracker.DetectChanges();
            var auditEntries = new List<AuditEntry>();
            var userId = _httpContextAccessor?.HttpContext?.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.Entity is AuditLog || entry.State == EntityState.Detached || entry.State == EntityState.Unchanged)
                    continue;

                var auditEntry = new AuditEntry(entry);
                auditEntry.TableName = entry.Metadata.GetTableName();
                auditEntry.UserId = userId;
                auditEntries.Add(auditEntry);

                foreach (var property in entry.Properties)
                {
                    if (property.IsTemporary)
                    {
                        auditEntry.TemporaryProperties.Add(property);
                        continue;
                    }

                    string propertyName = property.Metadata.Name;
                    if (property.Metadata.IsPrimaryKey())
                    {
                        auditEntry.KeyValues[propertyName] = property.CurrentValue;
                        continue;
                    }

                    switch (entry.State)
                    {
                        case EntityState.Added:
                            auditEntry.Action = "Create";
                            auditEntry.NewValues[propertyName] = property.CurrentValue;
                            break;

                        case EntityState.Deleted:
                            auditEntry.Action = "Delete";
                            auditEntry.OldValues[propertyName] = property.OriginalValue;
                            break;

                        case EntityState.Modified:
                            if (property.IsModified)
                            {
                                auditEntry.ChangedColumns.Add(propertyName);
                                auditEntry.Action = "Update";
                                auditEntry.OldValues[propertyName] = property.OriginalValue;
                                auditEntry.NewValues[propertyName] = property.CurrentValue;
                            }
                            break;
                    }
                }
            }

            foreach (var auditEntry in auditEntries.Where(_ => !_.HasTemporaryProperties))
            {
                AuditLogs.Add(auditEntry.ToAudit());
            }

            return auditEntries.Where(_ => _.HasTemporaryProperties).ToList();
        }

        private async Task OnAfterSaveChanges(List<AuditEntry> auditEntries)
        {
            if (auditEntries == null || auditEntries.Count == 0)
                return;

            foreach (var auditEntry in auditEntries)
            {
                foreach (var prop in auditEntry.TemporaryProperties)
                {
                    if (prop.Metadata.IsPrimaryKey())
                    {
                        auditEntry.KeyValues[prop.Metadata.Name] = prop.CurrentValue;
                    }
                    else
                    {
                        auditEntry.NewValues[prop.Metadata.Name] = prop.CurrentValue;
                    }
                }
                AuditLogs.Add(auditEntry.ToAudit());
            }

            await base.SaveChangesAsync();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<LimitOrder>(entity =>
            {
                entity.Property(e => e.TargetPrice).HasPrecision(18, 2);
                entity.Property(e => e.Amount).HasPrecision(18, 8);
            });

            modelBuilder.Entity<OrganizationUser>()
                .HasIndex(ou => new { ou.OrganizationId, ou.UserId })
                .IsUnique();

            modelBuilder.Entity<Organization>(entity =>
            {
                entity.Property(e => e.SharedBalance).HasColumnType("decimal(18,2)");
            });

            modelBuilder.Entity<LiquidationRequest>(entity =>
            {
                entity.Property(e => e.CollateralEthAmount).HasColumnType("decimal(28,18)");
                entity.Property(e => e.DebtAmount).HasColumnType("decimal(18,2)");
                entity.Property(e => e.EthPriceAtRequest).HasColumnType("decimal(18,2)");
            });

            // Configure ApplicationUser properties
            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(e => e.AvailableBalance)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired();
                entity.Property(e => e.InvestedBalance)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired();
                entity.Property(e => e.EthereumBalance)
                      .HasColumnType("decimal(28,18)") // ETH precision
                      .IsRequired();
                entity.Property(e => e.StakedEthereum)
                      .HasColumnType("decimal(28,18)") // ETH precision
                      .IsRequired();
                entity.Property(e => e.EthereumCostBasisUsd)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired();
                entity.Property(e => e.CurrentDebt)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired();
                entity.Property(e => e.StakedVaultBalance)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired();
                entity.Property(e => e.StakingYieldEarned)
                      .HasColumnType("decimal(18,2)")
                      .IsRequired();

                entity.Property(e => e.Id).HasMaxLength(450);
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

                // FK relationships for lookup tables
                entity.HasOne(t => t.TransactionCategory)
                      .WithMany()
                      .HasForeignKey(t => t.TransactionCategoryId);
                entity.HasOne(t => t.TransactionStatus)
                      .WithMany()
                      .HasForeignKey(t => t.TransactionStatusId);
                entity.HasOne(t => t.IsAssetImpacting)
                      .WithMany()
                      .HasForeignKey(t => t.IsAssetImpactingId);
            });

            // Lookup table names
            modelBuilder.Entity<TransactionCategory>().ToTable("TransactionCategories");
            modelBuilder.Entity<TransactionStatus>().ToTable("TransactionStatuses");
            modelBuilder.Entity<AssetImpact>().ToTable("AssetImpacts");

            // -------------------------------------------------------
            // Domain model: PK column name mappings (DB uses XxxID, C# uses Id)
            // -------------------------------------------------------
            modelBuilder.Entity<Area>(entity =>
            {
                entity.ToTable("Area"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("AreaID").ValueGeneratedNever();
            });

            modelBuilder.Entity<Attachment>(entity =>
            {
                entity.ToTable("Attachments"); // DB table is Attachments (plural)
                entity.Property(e => e.Id).HasColumnName("AttachmentID");
            });

            modelBuilder.Entity<Company>(entity =>
            {
                entity.ToTable("Company"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("CompanyID");
                // DB uses CompanyName, CompanyAddress, etc.
                entity.Property(e => e.Name).HasColumnName("CompanyName");
                entity.Property(e => e.Address).HasColumnName("CompanyAddress");
                entity.Property(e => e.PhoneNumber).HasColumnName("CompanyPhoneNumber");
                entity.Property(e => e.Email).HasColumnName("CompanyEmail");
                entity.Property(e => e.Description).HasColumnName("CompanyDescription");
            });

            modelBuilder.Entity<Financials>(entity =>
            {
                entity.ToTable("Financials"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("FinancialsID");
                entity.Property(e => e.TotalAssets).HasColumnType("decimal(18,2)");
                entity.Property(e => e.TotalLiabilities).HasColumnType("decimal(18,2)");
                // NetWorth is a DB computed column: TotalAssets - TotalLiabilities
                entity.Property(e => e.NetWorth)
                      .HasColumnType("decimal(18,2)")
                      .HasComputedColumnSql("[TotalAssets]-[TotalLiabilities]");
                // Revenue, Expenses, Profit don't exist in the DB — ignore them
                entity.Ignore(e => e.Revenue);
                entity.Ignore(e => e.Expenses);
                entity.Ignore(e => e.Profit);
            });

            modelBuilder.Entity<Interest>(entity =>
            {
                entity.ToTable("Interest"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("InterestID");
                // Map the typo'd C# property name to the correct DB column name
                entity.Property(e => e.IntrestRate)
                      .HasColumnName("InterestRate")
                      .HasColumnType("decimal(5,2)"); // SQL uses decimal(5,2)
                entity.Property(e => e.EffectiveDate).HasColumnType("date"); // SQL uses date (no time)
                entity.Property(e => e.EndDate).HasColumnType("date");       // SQL uses date (no time)
            });

            modelBuilder.Entity<InvestmentConditions>(entity =>
            {
                entity.ToTable("InvestmentConditions"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("InvestmentConditionsID").ValueGeneratedNever();
            });

            modelBuilder.Entity<LoanInformation>(entity =>
            {
                entity.ToTable("LoanInformation"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("LoanInformationID").ValueGeneratedNever();
            });

            modelBuilder.Entity<Project>(entity =>
            {
                entity.ToTable("Project"); // SQL uses singular name
                entity.Property(e => e.id).HasColumnName("ProjectID");
            });

            modelBuilder.Entity<Risk>(entity =>
            {
                entity.ToTable("Risk"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("RiskID").ValueGeneratedNever();
            });

            modelBuilder.Entity<Securities>(entity =>
            {
                entity.ToTable("Securities"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("SecuritiesID").ValueGeneratedNever();
            });

            modelBuilder.Entity<TermsOfCondition>(entity =>
            {
                entity.ToTable("TermsOfCondition"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("TermsOfConditionID").ValueGeneratedNever();
            });

            modelBuilder.Entity<Tranche>(entity =>
            {
                entity.ToTable("Tranche"); // SQL uses singular name
                entity.Property(e => e.Id).HasColumnName("TrancheID").ValueGeneratedNever();
                // Map the typo'd C# property to the correct DB column name
                entity.Property(e => e.Intrest).HasColumnName("Interest");
            });
            // ── Idempotency ──────────────────────────────────────────────────────
            modelBuilder.Entity<IdempotencyRecord>(entity =>
            {
                // Unique index prevents two identical keys being recorded simultaneously
                entity.HasIndex(r => new { r.UserId, r.KeyHash })
                      .IsUnique()
                      .HasDatabaseName("UX_IdempotencyRecords_UserId_KeyHash");
            });

            // ── Performance Indexes ──────────────────────────────────────────────
            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(u => new { u.IdentityVerified, u.AMLPassed })
                .HasDatabaseName("IX_AspNetUsers_IdentityVerified_AMLPassed");

            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(u => u.InvestedBalance)
                .HasDatabaseName("IX_AspNetUsers_InvestedBalance");

            modelBuilder.Entity<Transactions>()
                .HasIndex(t => new { t.UserId, t.Date })
                .HasDatabaseName("IX_Transactions_UserId_Date");

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.IsRead })
                .HasDatabaseName("IX_Notifications_UserId_IsRead");

            modelBuilder.Entity<OutboxMessage>()
                .HasIndex(o => o.ProcessedAt)
                .HasDatabaseName("IX_OutboxMessages_ProcessedAt");

            modelBuilder.Entity<AuditLog>()
                .HasIndex(a => a.Timestamp)
                .IsDescending()
                .HasDatabaseName("IX_AuditLogs_Timestamp");

            // ── LoanRecord ───────────────────────────────────────────────────
            modelBuilder.Entity<LoanRecord>(entity =>
            {
                entity.Property(l => l.Principal).HasColumnType("decimal(18,2)");
                entity.Property(l => l.OutstandingBalance).HasColumnType("decimal(18,2)");
                entity.Property(l => l.AnnualInterestRate).HasColumnType("decimal(5,4)");
                entity.Property(l => l.CollateralEthAmount).HasColumnType("decimal(28,18)");
                entity.HasOne(l => l.User)
                      .WithMany()
                      .HasForeignKey(l => l.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasIndex(l => new { l.UserId, l.Status })
                      .HasDatabaseName("IX_LoanRecords_UserId_Status");
            });

            // ── YieldHistory ─────────────────────────────────────────────────
            modelBuilder.Entity<YieldHistory>(entity =>
            {
                entity.Property(y => y.YieldAmount).HasColumnType("decimal(18,2)");
                entity.Property(y => y.NewBalance).HasColumnType("decimal(18,2)");
                entity.HasOne(y => y.User)
                      .WithMany()
                      .HasForeignKey(y => y.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasIndex(y => new { y.UserId, y.Timestamp })
                      .HasDatabaseName("IX_YieldHistories_UserId_Timestamp");
            });
        }

        // Transactions and lookup tables
        public DbSet<Transactions> Transactions { get; set; }
        public DbSet<TransactionCategory> TransactionCategories { get; set; }
        public DbSet<TransactionStatus> TransactionStatuses { get; set; }
        public DbSet<AssetImpact> AssetImpacts { get; set; }
        public DbSet<UserInvestmentGrowth> InvestmentGrowths { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<IdempotencyRecord> IdempotencyRecords { get; set; }
        public DbSet<OutboxMessage> OutboxMessages { get; set; }
        public DbSet<LoanRecord> LoanRecords { get; set; }

        // Admin tables
        public DbSet<SystemSetting> SystemSettings { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        // Domain tables
        public DbSet<Area> Areas { get; set; }
        public DbSet<Attachment> Attachments { get; set; }
        public DbSet<Company> Companies { get; set; }
        public DbSet<Financials> Financials { get; set; }
        public DbSet<Interest> Interests { get; set; }
        public DbSet<InvestmentConditions> InvestmentConditions { get; set; }
        public DbSet<LoanInformation> LoanInformations { get; set; }
        public DbSet<Project> Projects { get; set; }
        public DbSet<Risk> Risks { get; set; }
        public DbSet<Securities> Securities { get; set; }
        public DbSet<TermsOfCondition> TermsOfConditions { get; set; }
        public DbSet<Tranche> Tranches { get; set; }
        public DbSet<NexoTrade> NexoTrades { get; set; }
    }
}
