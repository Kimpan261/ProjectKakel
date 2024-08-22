using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProjectKakel.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ProjectKakel.Data
{
    public static class DatabaseSeeder
    {
        /// <summary>
        /// Seeds the database with initial data if the database is empty.
        /// </summary>
        /// <param name="serviceProvider">The service provider.</param>
        public static async Task SeedDatabase(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            // Ensure the database is created and apply migrations
            await context.Database.MigrateAsync();

            // Check if there are any users in the database
            if (context.Users.Any())
            {
                return; // Database is not empty, no need to seed
            }

            // Seed roles
            await SeedRoles(roleManager);

            // Seed users and get the list of created users
            var (adminUser, kimUser, otherUsers) = await SeedUsers(userManager);

            // Seed transactions
            await SeedTransactions(context, adminUser, kimUser, otherUsers);

            // Save any changes to the database
            await context.SaveChangesAsync();
        }

        /// <summary>
        /// Seeds roles into the database.
        /// </summary>
        /// <param name="roleManager">The role manager.</param>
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

        /// <summary>
        /// Seeds users into the database.
        /// </summary>
        /// <param name="userManager">The user manager.</param>
        /// <returns>A tuple containing the admin user, Kim user, and a list of other users.</returns>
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

        /// <summary>
        /// Seeds transactions into the database.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <param name="adminUser">The admin user.</param>
        /// <param name="kimUser">The Kim user.</param>
        /// <param name="otherUsers">The list of other users.</param>
        private static async Task SeedTransactions(ApplicationDbContext context, ApplicationUser? adminUser, ApplicationUser? kimUser, List<ApplicationUser> otherUsers)
        {
            var random = new Random();

            // Seed transactions for the admin user
            if (adminUser != null)
            {
                var adminTransactions = GenerateTransactions(adminUser.Id, random);
                await context.Transactions.AddRangeAsync(adminTransactions);
            }

            // Seed transactions for the Kim user
            if (kimUser != null)
            {
                var kimTransactions = GenerateTransactions(kimUser.Id, random);
                await context.Transactions.AddRangeAsync(kimTransactions);
            }

            // Seed transactions for other users
            foreach (var user in otherUsers)
            {
                var userTransactions = GenerateTransactions(user.Id, random);
                await context.Transactions.AddRangeAsync(userTransactions);
            }
        }

        /// <summary>
        /// Generates a list of transactions for a user.
        /// </summary>
        /// <param name="userId">The user's ID.</param>
        /// <param name="random">The random number generator.</param>
        /// <returns>A list of transactions.</returns>
        private static List<Transaction> GenerateTransactions(string userId, Random random)
        {
            var transactions = new List<Transaction>();
            int transactionCount = random.Next(10, 21); // Generate between 10 and 20 transactions

            for (int i = 0; i < transactionCount; i++)
            {
                transactions.Add(new Transaction
                {
                    UserId = userId,
                    Amount = (decimal)(random.Next(1, 50000) / 100.0), // Random amount between 0.01 and 500.00
                    Date = DateTime.UtcNow.AddDays(-random.Next(0, 365)), // Random date within the last year
                    Type = "Transaction " + (i + 1)
                });
            }

            return transactions;
        }
    }
}
