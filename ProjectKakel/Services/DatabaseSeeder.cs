using Microsoft.AspNetCore.Identity;
using Serilog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProjectKakel.Models;
using ProjectKakel.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Services
{
    public static class DatabaseSeeder
    {
        public static async Task SeedDatabase(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            context.SuppressAuditLogging = true;
            try
            {
                // Seed roles
                await SeedRoles(roleManager);

                // Seed users
                var adminId = await SeedUsers(userManager);

                // Seed lookup tables (non-IDENTITY PKs — seed before anything that references them)
                await SeedAreas(context);
                await SeedRisks(context);
                await SeedSecurities(context);
                await SeedTermsOfConditions(context);
                await SeedTranches(context);

                // Seed IDENTITY tables
                await SeedCompanies(context);
                await SeedInterests(context);
                await SeedAttachments(context);
                await SeedFinancials(context);

                // Seed tables that reference the above
                await SeedLoanInformations(context);
                await SeedInvestmentConditions(context);
                await SeedProjects(context);

                // Seed transaction lookup tables, then transactions
                await SeedTransactionCategories(context);
                await SeedTransactionStatuses(context);
                await SeedAssetImpacts(context);
                await SeedTransactions(context, adminId);

                // Seed investment growth history
                await SeedInvestmentGrowthAsync(context, adminId);

                // Seed yield history for admin
                await SeedYieldHistoryAsync(context, adminId);

                await context.SaveChangesAsync();
            }
            finally
            {
                context.SuppressAuditLogging = false;
            }
        }

        // -------------------------------------------------------
        // Identity
        // -------------------------------------------------------

        private static async Task SeedRoles(RoleManager<IdentityRole> roleManager)
        {
            string[] roles = { "Admin", "Manager", "Employee", "User" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        private static async Task<string> SeedUsers(UserManager<ApplicationUser> userManager)
        {
            string adminId = "";

            // Admin user
            var existingAdmin = await userManager.FindByEmailAsync("admin@projectkakel.com");
            if (existingAdmin == null)
            {
                var admin = new ApplicationUser
                {
                    UserName = "admin@projectkakel.com",
                    Email = "admin@projectkakel.com",
                    EmailConfirmed = true,
                    AvailableBalance = 5000,
                    InvestedBalance = 12500,
                    EthereumBalance = 1.25m,
                    IdentityVerified = true
                };
                var result = await userManager.CreateAsync(admin, "Admin123!");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, "Admin");
                    adminId = admin.Id;
                }
            }
            else
            {
                // Ensure existing admin is confirmed and in correct role
                Log.Information("SeedDatabase: Found existing admin user {Email}", existingAdmin.Email);
                existingAdmin.EmailConfirmed = true;
                existingAdmin.IdentityVerified = true;
                if (!await userManager.IsInRoleAsync(existingAdmin, "Admin"))
                {
                    Log.Information("SeedDatabase: Elevating {Email} to Admin role", existingAdmin.Email);
                    var result = await userManager.AddToRoleAsync(existingAdmin, "Admin");
                    if (!result.Succeeded)
                    {
                        Log.Error("SeedDatabase: Failed to promote {Email} to Admin: {Errors}", existingAdmin.Email, string.Join(", ", result.Errors.Select(e => e.Description)));
                    }
                }
                else
                {
                    Log.Information("SeedDatabase: {Email} already in Admin role", existingAdmin.Email);
                }
                await userManager.UpdateAsync(existingAdmin);
                adminId = existingAdmin.Id;
            }

            // Kim user
            if (await userManager.FindByEmailAsync("Kimgustafsson1@hotmail.se") == null)
            {
                var kim = new ApplicationUser
                {
                    UserName = "Kimgustafsson1@hotmail.se",
                    Email = "Kimgustafsson1@hotmail.se",
                    EmailConfirmed = true,
                    AvailableBalance = 800,
                    InvestedBalance = 300,
                    EthereumBalance = 0.45m
                };
                var result = await userManager.CreateAsync(kim, "Kim@1234");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(kim, "User");
            }

            // Manager user
            if (await userManager.FindByEmailAsync("manager@example.com") == null)
            {
                var manager = new ApplicationUser
                {
                    UserName = "manager@example.com",
                    Email = "manager@example.com",
                    EmailConfirmed = true,
                    AvailableBalance = 0,
                    InvestedBalance = 0,
                    EthereumBalance = 0
                };
                var result = await userManager.CreateAsync(manager, "Manager@1234");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(manager, "Manager");
            }

            // Fresh test user to avoid lockouts
            if (await userManager.FindByEmailAsync("test@example.com") == null)
            {
                var testUser = new ApplicationUser
                {
                    UserName = "test@example.com",
                    Email = "test@example.com",
                    EmailConfirmed = true,
                    AvailableBalance = 0,
                    InvestedBalance = 0,
                    EthereumBalance = 0
                };
                var result = await userManager.CreateAsync(testUser, "Test@1234");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(testUser, "User");
            }

            // Employee user
            if (await userManager.FindByEmailAsync("employee@example.com") == null)
            {
                var employee = new ApplicationUser
                {
                    UserName = "employee@example.com",
                    Email = "employee@example.com",
                    EmailConfirmed = true,
                    AvailableBalance = 0,
                    InvestedBalance = 0,
                    EthereumBalance = 0
                };
                var result = await userManager.CreateAsync(employee, "Employee@1234");
                if (result.Succeeded)
                    await userManager.AddToRoleAsync(employee, "Employee");
            }

            // Regular test users
            var random = new Random();
            for (int i = 1; i <= 10; i++)
            {
                var email = $"user{i}@example.com";
                if (await userManager.FindByEmailAsync(email) == null)
                {
                    var user = new ApplicationUser
                    {
                        UserName = email,
                        Email = email,
                        EmailConfirmed = true,
                        AvailableBalance = random.Next(100, 1000),
                        InvestedBalance = random.Next(50, 500)
                    };
                    var result = await userManager.CreateAsync(user, "User@1234");
                    if (result.Succeeded)
                        await userManager.AddToRoleAsync(user, "User");
                }
            }

            return adminId;
        }

        // -------------------------------------------------------
        // Domain tables — non-IDENTITY PKs (manually assigned IDs)
        // -------------------------------------------------------

        private static async Task SeedAreas(ApplicationDbContext context)
        {
            if (await context.Areas.AnyAsync()) return;

            context.Areas.AddRange(
                new Area { Id = 1, Role = "Analyst",   Name = "Stockholm North", PhoneNumber = "08-1234567" },
                new Area { Id = 2, Role = "Manager",   Name = "Stockholm South", PhoneNumber = "08-7654321" },
                new Area { Id = 3, Role = "Consultant", Name = "Gothenburg",     PhoneNumber = "031-1234567" },
                new Area { Id = 4, Role = "Advisor",   Name = "Malmö",           PhoneNumber = "040-1234567" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedRisks(ApplicationDbContext context)
        {
            if (await context.Risks.AnyAsync()) return;

            context.Risks.AddRange(
                new Risk { Id = 1, Role = "Risk Analyst",   Name = "Low Risk Profile",    PhoneNumber = "08-1110001" },
                new Risk { Id = 2, Role = "Risk Manager",   Name = "Medium Risk Profile", PhoneNumber = "08-1110002" },
                new Risk { Id = 3, Role = "Risk Officer",   Name = "High Risk Profile",   PhoneNumber = "08-1110003" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedSecurities(ApplicationDbContext context)
        {
            if (await context.Securities.AnyAsync()) return;

            context.Securities.AddRange(
                new Securities { Id = 1, Name = "Real Estate Pledge",    Attachment = "pledge_real_estate.pdf" },
                new Securities { Id = 2, Name = "Company Share Pledge",  Attachment = "pledge_shares.pdf" },
                new Securities { Id = 3, Name = "Personal Guarantee",    Attachment = "guarantee_personal.pdf" },
                new Securities { Id = 4, Name = "Corporate Guarantee",   Attachment = "guarantee_corporate.pdf" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedTermsOfConditions(ApplicationDbContext context)
        {
            if (await context.TermsOfConditions.AnyAsync()) return;

            context.TermsOfConditions.AddRange(
                new TermsOfCondition { Id = 1, Role = "Legal",   Name = "Standard Terms 2024",   PhoneNumber = "08-2220001" },
                new TermsOfCondition { Id = 2, Role = "Legal",   Name = "Premium Terms 2024",    PhoneNumber = "08-2220002" },
                new TermsOfCondition { Id = 3, Role = "Advisor", Name = "Bridge Loan Terms 2024", PhoneNumber = "08-2220003" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedTranches(ApplicationDbContext context)
        {
            if (await context.Tranches.AnyAsync()) return;

            context.Tranches.AddRange(
                new Tranche { Id = 1, LoanSize = "500000",  Intrest = "5.5",  Securities = "Real Estate Pledge", Status = "Active" },
                new Tranche { Id = 2, LoanSize = "1000000", Intrest = "6.0",  Securities = "Company Share Pledge", Status = "Active" },
                new Tranche { Id = 3, LoanSize = "250000",  Intrest = "4.75", Securities = "Personal Guarantee", Status = "Pending" },
                new Tranche { Id = 4, LoanSize = "750000",  Intrest = "5.25", Securities = "Corporate Guarantee", Status = "Closed" }
            );
            await context.SaveChangesAsync();
        }

        // -------------------------------------------------------
        // Domain tables — IDENTITY PKs
        // -------------------------------------------------------

        private static async Task SeedCompanies(ApplicationDbContext context)
        {
            if (await context.Companies.AnyAsync()) return;

            context.Companies.AddRange(
                new Company
                {
                    Name        = "Kakel AB",
                    Address     = "Storgatan 1, Stockholm",
                    PhoneNumber = "08-1000001",
                    Email       = "info@kakel.se",
                    Description = "Leading tile and flooring solutions provider."
                },
                new Company
                {
                    Name        = "Byggmästaren Sverige AB",
                    Address     = "Industrivägen 12, Gothenburg",
                    PhoneNumber = "031-2000001",
                    Email       = "info@byggmastaren.se",
                    Description = "Large-scale construction and property development."
                },
                new Company
                {
                    Name        = "Nordic Real Estate AB",
                    Address     = "Kungsgatan 5, Malmö",
                    PhoneNumber = "040-3000001",
                    Email       = "contact@nordicrealestate.se",
                    Description = "Commercial and residential real estate investments."
                }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedInterests(ApplicationDbContext context)
        {
            if (await context.Interests.AnyAsync()) return;

            context.Interests.AddRange(
                new Interest { IntrestRate = 5.50m,  InterestType = "Fixed",    EffectiveDate = new DateTime(2024, 1, 1),  EndDate = new DateTime(2026, 12, 31) },
                new Interest { IntrestRate = 6.00m,  InterestType = "Fixed",    EffectiveDate = new DateTime(2024, 3, 1),  EndDate = null },
                new Interest { IntrestRate = 4.75m,  InterestType = "Variable", EffectiveDate = new DateTime(2023, 6, 1),  EndDate = new DateTime(2025, 5, 31) },
                new Interest { IntrestRate = 5.25m,  InterestType = "Variable", EffectiveDate = new DateTime(2024, 9, 1),  EndDate = null }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedAttachments(ApplicationDbContext context)
        {
            if (await context.Attachments.AnyAsync()) return;

            context.Attachments.AddRange(
                new Attachment { FileName = "loan_agreement_001.pdf",   FilePath = "/uploads/loan_agreement_001.pdf",   Description = "Loan agreement for Kakel AB",            UploadDate = new DateTime(2024, 1, 15) },
                new Attachment { FileName = "valuation_report_001.pdf", FilePath = "/uploads/valuation_report_001.pdf", Description = "Property valuation - Stockholm North",   UploadDate = new DateTime(2024, 2, 10) },
                new Attachment { FileName = "financial_audit_2023.pdf", FilePath = "/uploads/financial_audit_2023.pdf", Description = "Annual financial audit 2023",            UploadDate = new DateTime(2024, 3, 5) }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedFinancials(ApplicationDbContext context)
        {
            if (await context.Financials.AnyAsync()) return;

            context.Financials.AddRange(
                new Financials
                {
                    Role             = "CFO",
                    Name             = "Anna Lindqvist",
                    PhoneNumber      = "08-5000001",
                    Email            = "anna.lindqvist@kakel.se",
                    Description      = "Kakel AB annual financials",
                    ReportDate       = new DateTime(2024, 1, 31),
                    TotalAssets      = 5_000_000m,
                    TotalLiabilities = 2_000_000m
                },
                new Financials
                {
                    Role             = "CFO",
                    Name             = "Erik Svensson",
                    PhoneNumber      = "031-5000002",
                    Email            = "erik.svensson@byggmastaren.se",
                    Description      = "Byggmästaren Sverige AB annual financials",
                    ReportDate       = new DateTime(2024, 1, 31),
                    TotalAssets      = 12_000_000m,
                    TotalLiabilities = 7_500_000m
                },
                new Financials
                {
                    Role             = "Finance Director",
                    Name             = "Sofia Larsson",
                    PhoneNumber      = "040-5000003",
                    Email            = "sofia.larsson@nordicrealestate.se",
                    Description      = "Nordic Real Estate AB annual financials",
                    ReportDate       = new DateTime(2024, 1, 31),
                    TotalAssets      = 25_000_000m,
                    TotalLiabilities = 10_000_000m
                }
            );
            await context.SaveChangesAsync();
        }

        // -------------------------------------------------------
        // Domain tables — non-IDENTITY, reference earlier tables
        // -------------------------------------------------------

        private static async Task SeedLoanInformations(ApplicationDbContext context)
        {
            if (await context.LoanInformations.AnyAsync()) return;

            context.LoanInformations.AddRange(
                new LoanInformation { Id = 1, Risk = "Low",    LoanAmount = "500000",   TrancheID = 1, LoanOwner = "Kakel AB",                  Reason = "Expansion capital",     Securities = "Real Estate Pledge",   LTV = "60%",  InterestID = 1, DateOfSign = "2024-01-15", ExtensionPossibility = "Yes" },
                new LoanInformation { Id = 2, Risk = "Medium", LoanAmount = "1000000",  TrancheID = 2, LoanOwner = "Byggmästaren Sverige AB",    Reason = "Property development",  Securities = "Company Share Pledge", LTV = "70%",  InterestID = 2, DateOfSign = "2024-03-01", ExtensionPossibility = "No"  },
                new LoanInformation { Id = 3, Risk = "Low",    LoanAmount = "250000",   TrancheID = 3, LoanOwner = "Nordic Real Estate AB",      Reason = "Bridge financing",      Securities = "Personal Guarantee",   LTV = "50%",  InterestID = 3, DateOfSign = "2023-06-01", ExtensionPossibility = "Yes" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedInvestmentConditions(ApplicationDbContext context)
        {
            if (await context.InvestmentConditions.AnyAsync()) return;

            context.InvestmentConditions.AddRange(
                new InvestmentConditions { Id = 1, LoanOwnerID = 1, OrganizationNumber = "556001-1234", LoanAmount = "500000",  TrancheID = 1, Reason = "Expansion capital",    PaybackPlan = "Monthly",   Interest = "5.5%",  MonthlyInterest = "2291",  AmortizationProcedure = "Linear",  InterestPaymentPlan = "Monthly",  FlexibleTerm = "No"  },
                new InvestmentConditions { Id = 2, LoanOwnerID = 2, OrganizationNumber = "556002-5678", LoanAmount = "1000000", TrancheID = 2, Reason = "Property development", PaybackPlan = "Quarterly", Interest = "6.0%",  MonthlyInterest = "5000",  AmortizationProcedure = "Bullet",  InterestPaymentPlan = "Quarterly", FlexibleTerm = "Yes" },
                new InvestmentConditions { Id = 3, LoanOwnerID = 3, OrganizationNumber = "556003-9012", LoanAmount = "250000",  TrancheID = 3, Reason = "Bridge financing",    PaybackPlan = "Monthly",   Interest = "4.75%", MonthlyInterest = "990",   AmortizationProcedure = "Linear",  InterestPaymentPlan = "Monthly",  FlexibleTerm = "Yes" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedProjects(ApplicationDbContext context)
        {
            if (await context.Projects.AnyAsync()) return;

            // Get first IDs from seeded tables
            var companyIds      = await context.Companies.Select(c => c.Id).Take(3).ToListAsync();
            var financialsIds   = await context.Financials.Select(f => f.Id).Take(3).ToListAsync();
            var attachmentIds   = await context.Attachments.Select(a => a.Id).Take(3).ToListAsync();
            var interestIds     = await context.Interests.Select(i => i.Id).Take(3).ToListAsync();

            if (!companyIds.Any()) return; // Dependencies not seeded yet

            context.Projects.AddRange(
                new Project { LoanInformationID = 1, TermsOfConditionID = 1, InterestID = interestIds.ElementAtOrDefault(0), SecuritiesID = 1, CompanyID = companyIds.ElementAtOrDefault(0), FinancialsID = financialsIds.ElementAtOrDefault(0), AreaID = 1, RiskID = 1, AttachmentID = attachmentIds.ElementAtOrDefault(0), TrancheID = 1 },
                new Project { LoanInformationID = 2, TermsOfConditionID = 2, InterestID = interestIds.ElementAtOrDefault(1), SecuritiesID = 2, CompanyID = companyIds.ElementAtOrDefault(1), FinancialsID = financialsIds.ElementAtOrDefault(1), AreaID = 2, RiskID = 2, AttachmentID = attachmentIds.ElementAtOrDefault(1), TrancheID = 2 },
                new Project { LoanInformationID = 3, TermsOfConditionID = 3, InterestID = interestIds.ElementAtOrDefault(2), SecuritiesID = 3, CompanyID = companyIds.ElementAtOrDefault(2), FinancialsID = financialsIds.ElementAtOrDefault(2), AreaID = 3, RiskID = 3, AttachmentID = attachmentIds.ElementAtOrDefault(2), TrancheID = 3 }
            );
            await context.SaveChangesAsync();
        }

        // -------------------------------------------------------
        // Transaction tables (uses stored procedures where defined)
        // -------------------------------------------------------

        private static async Task SeedTransactionCategories(ApplicationDbContext context)
        {
            if (await context.TransactionCategories.AnyAsync()) return;

            context.TransactionCategories.AddRange(
                new TransactionCategory { CategoryName = "Investment" },
                new TransactionCategory { CategoryName = "Withdrawal" },
                new TransactionCategory { CategoryName = "Deposit" },
                new TransactionCategory { CategoryName = "Fee" },
                new TransactionCategory { CategoryName = "Interest Payment" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedTransactionStatuses(ApplicationDbContext context)
        {
            if (await context.TransactionStatuses.AnyAsync()) return;

            context.TransactionStatuses.AddRange(
                new TransactionStatus { StatusName = "Pending" },
                new TransactionStatus { StatusName = "Completed" },
                new TransactionStatus { StatusName = "Failed" },
                new TransactionStatus { StatusName = "Cancelled" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedAssetImpacts(ApplicationDbContext context)
        {
            if (await context.AssetImpacts.AnyAsync()) return;

            context.AssetImpacts.AddRange(
                new AssetImpact { ImpactStatus = "Yes" },
                new AssetImpact { ImpactStatus = "No" }
            );
            await context.SaveChangesAsync();
        }

        private static async Task SeedTransactions(ApplicationDbContext context, string adminId)
        {
            // Always include admin in the seeded transaction users
            var users = await context.Users.Take(5).ToListAsync();
            if (!string.IsNullOrEmpty(adminId) && !users.Any(u => u.Id == adminId))
            {
                var admin = await context.Users.FindAsync(adminId);
                if (admin != null) users.Insert(0, admin);
            }

            var categories = await context.TransactionCategories.ToListAsync();
            var statuses   = await context.TransactionStatuses.ToListAsync();
            var impacts    = await context.AssetImpacts.ToListAsync();

            if (!users.Any() || !categories.Any() || !statuses.Any() || !impacts.Any()) return;

            var random = new Random();
            var completedId = statuses.FirstOrDefault(s => s.StatusName == "Completed")?.Id ?? statuses[0].Id;
            var pendingId   = statuses.FirstOrDefault(s => s.StatusName == "Pending")?.Id ?? statuses[0].Id;
            var noImpactId  = impacts.FirstOrDefault(a => a.ImpactStatus == "No")?.Id ?? impacts[0].Id;
            var yesImpactId = impacts.FirstOrDefault(a => a.ImpactStatus == "Yes")?.Id ?? impacts[0].Id;

            var transactions = new List<Transactions>();
            foreach (var user in users)
            {
                // Skip if this user already has transactions
                if (await context.Transactions.AnyAsync(t => t.UserId == user.Id)) continue;

                for (int i = 0; i < 8; i++)
                {
                    var cat = categories[random.Next(categories.Count)];
                    transactions.Add(new Transactions
                    {
                        UserId                = user.Id,
                        Amount                = Math.Round((decimal)(random.NextDouble() * 9000 + 100), 2),
                        Date                  = DateTime.UtcNow.AddDays(-random.Next(1, 180)),
                        Type                  = random.Next(2) == 0 ? TransactionType.Credit : TransactionType.Debit,
                        Description           = $"Sample {cat.CategoryName} transaction",
                        TransactionCategoryId = cat.Id,
                        TransactionStatusId   = random.Next(4) == 0 ? pendingId : completedId,
                        IsAssetImpactingId    = cat.CategoryName == "Investment" ? yesImpactId : noImpactId
                    });
                }
            }

            if (transactions.Any())
            {
                context.Transactions.AddRange(transactions);
                await context.SaveChangesAsync();
            }
        }

        // -------------------------------------------------------
        // Investment growth history
        // -------------------------------------------------------


        private static async Task SeedInvestmentGrowthAsync(ApplicationDbContext context, string adminId)
        {
            var users = await context.Users.Take(10).ToListAsync();
            if (!string.IsNullOrEmpty(adminId) && !users.Any(u => u.Id == adminId))
            {
                var admin = await context.Users.FindAsync(adminId);
                if (admin != null) users.Insert(0, admin);
            }
            var random  = new Random(42); // fixed seed for reproducibility
            var entries = new List<UserInvestmentGrowth>();
            const int TargetDays = 365;

            foreach (var user in users)
            {
                var existing = await context.InvestmentGrowths
                    .Where(g => g.ApplicationUserId == user.Id)
                    .OrderBy(g => g.Date)
                    .ToListAsync();

                if (existing.Count >= TargetDays) continue; // already fully seeded

                // Determine how many days to add and starting balance
                int daysAlreadyHave = existing.Count;
                int daysToAdd       = TargetDays - daysAlreadyHave;

                // Work backwards from the earliest existing entry (or today if none)
                var anchorDate    = existing.Any() ? existing.First().Date : DateTime.UtcNow.Date;
                decimal balance   = existing.Any() ? existing.First().InvestedBalance
                                                   : user.InvestedBalance;

                // Generate the missing days *before* the anchor
                for (int i = daysToAdd; i >= 1; i--)
                {
                    var date = anchorDate.AddDays(-i);
                    // Skip if a record for that date already exists
                    if (existing.Any(e => e.Date.Date == date.Date)) continue;

                    // Slight upward trend with noise — realistic random walk
                    decimal change = (decimal)(random.NextDouble() * 300 - 80); // -80 to +220
                    balance = Math.Max(50, balance + change);

                    entries.Add(new UserInvestmentGrowth
                    {
                        ApplicationUserId = user.Id,
                        Date              = date,
                        InvestedBalance   = Math.Round(balance, 2)
                    });
                }
            }

            if (entries.Any())
            {
                context.InvestmentGrowths.AddRange(entries);
                await context.SaveChangesAsync();
            }
        }
        private static async Task SeedYieldHistoryAsync(ApplicationDbContext context, string adminId)
        {
            if (string.IsNullOrEmpty(adminId)) return;

            // Only seed if no yield history exists for this user
            if (await context.YieldHistories.AnyAsync(y => y.UserId == adminId)) return;

            var random = new Random(43);
            var entries = new List<YieldHistory>();
            decimal balance = 12500m; // Approximate starting balance for yield calc

            // Generate daily yield history for the last 30 days
            for (int i = 30; i >= 1; i--)
            {
                var timestamp = DateTime.UtcNow.AddDays(-i).Date.AddHours(12); // Noon each day
                decimal yield = (decimal)(random.NextDouble() * 5 + 1); // $1-$6 daily yield
                balance += yield;

                entries.Add(new YieldHistory
                {
                    UserId = adminId,
                    YieldAmount = Math.Round(yield, 4),
                    NewBalance = Math.Round(balance, 2),
                    Timestamp = timestamp
                });
            }

            if (entries.Any())
            {
                context.YieldHistories.AddRange(entries);
                await context.SaveChangesAsync();
            }
        }
    }
}
