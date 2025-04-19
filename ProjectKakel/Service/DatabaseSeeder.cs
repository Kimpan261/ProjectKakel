using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProjectKakel.Models;
using ProjectKakel.Service;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Data
{
    public static class DatabaseSeeder
    {
        public static async Task SeedDatabase(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var storedProcedureService = scope.ServiceProvider.GetRequiredService<IStoredProcedureService>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            // Ensure the database is created and apply migrations, Update we're using SQL queries for database handeling.
            // await context.Database.MigrateAsync();

            // Seed roles
            await SeedRoles(roleManager);

            // Seed users and get the list of created users
            var (adminUser, kimUser, otherUsers) = await SeedUsers(userManager);

            // Seed transaction, categories, statuses, and impacts
            await SeedTransactionCategories(context, storedProcedureService);
            await SeedTransactionStatuses(context, storedProcedureService);
            await SeedAssetImpacts(context, storedProcedureService);
            await SeedTransactions(context, storedProcedureService);


            // Save any changes to the database
            await context.SaveChangesAsync();
        }

        private static async Task SeedTransactions(ApplicationDbContext context, IStoredProcedureService storedProcedureService)
        {
            // Check if the Transactions table is empty
            if (!await context.Transactions.AnyAsync())
            {
                // Execute the stored procedure to seed transactions
                await storedProcedureService.ExecuteStoredProcedureAsync("SeedTransactionData");
            }
        }
        private static async Task SeedRoles(RoleManager<IdentityRole> roleManager)
        {
            string[] roles = new string[] { "Admin", "User", "Employee", "Owner" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }
        }

        private static async Task<(ApplicationUser? adminUser, ApplicationUser? kimUser, List<ApplicationUser> otherUsers)> SeedUsers(UserManager<ApplicationUser> userManager)
        {
            var otherUsers = new List<ApplicationUser>();

            // Seed the admin user
            var adminEmail = "admin@example.com";
            var adminPassword = "Admin@1234";
            ApplicationUser? adminUser = null;
            if (await userManager.FindByEmailAsync(adminEmail) == null)
            {
                adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    AvailableBalance = 1000,
                    InvestedBalance = 500
                };

                var result = await userManager.CreateAsync(adminUser, adminPassword);

                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }

            // Seed the Kim user
            var kimEmail = "Kimgustafsson1@hotmail.se";
            var kimPassword = "Kim@1234";
            ApplicationUser? kimUser = null;
            if (await userManager.FindByEmailAsync(kimEmail) == null)
            {
                kimUser = new ApplicationUser
                {
                    UserName = kimEmail,
                    Email = kimEmail,
                    AvailableBalance = 800,
                    InvestedBalance = 300
                };

                var result = await userManager.CreateAsync(kimUser, kimPassword);

                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(kimUser, "User");
                }
            }

            // Seed 10 random users
            var random = new Random();
            for (int i = 1; i <= 10; i++)
            {
                var email = $"user{i}@example.com";
                var userPassword = "User@1234";
                if (await userManager.FindByEmailAsync(email) == null)
                {
                    var user = new ApplicationUser
                    {
                        UserName = email,
                        Email = email,
                        AvailableBalance = random.Next(100, 1000),
                        InvestedBalance = random.Next(50, 500)
                    };

                    var result = await userManager.CreateAsync(user, userPassword);

                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(user, "User");
                        otherUsers.Add(user);
                    }
                }
            }

            return (adminUser, kimUser, otherUsers);
        }


        private static async Task SeedTransactionCategories(ApplicationDbContext context, IStoredProcedureService storedProcedureService)
        {
            // Check if the TransactionCategories table is empty before calling the stored procedure
            if (!await context.TransactionCategories.AnyAsync())
            {
                // Execute the stored procedure to seed TransactionCategories
                await storedProcedureService.ExecuteStoredProcedureAsync("SeedTransactionCategories");
            }
        }

        private static async Task SeedTransactionStatuses(ApplicationDbContext context, IStoredProcedureService storedProcedureService)
        {
            // Check if the TransactionStatuses table is empty before calling the stored procedure
            if (!await context.TransactionStatuses.AnyAsync())
            {
                // Execute the stored procedure to seed TransactionStatuses
                await storedProcedureService.ExecuteStoredProcedureAsync("SeedTransactionStatuses");
            }
        }


        private static async Task SeedAssetImpacts(ApplicationDbContext context, IStoredProcedureService storedProcedureService)
        {
            // Check if the AssetImpacts table is empty before calling the stored procedure
            if (!await context.AssetImpacts.AnyAsync())
            {
                // Execute the stored procedure to seed AssetImpacts
                await storedProcedureService.ExecuteStoredProcedureAsync("SeedAssetImpacts");
            }
        }



    }
}
