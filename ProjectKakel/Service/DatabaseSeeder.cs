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
        public static async Task SeedDatabase(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            // Ensure the database is created
            context.Database.Migrate();

            // Check if there are any users in the database
            if (context.Users.Any())
            {
                return; // Database is not empty, no need to seed
            }


            // Define roles to be seeded
            string[] roles = new string[] { "Admin", "User", "Employee", "Owner" };

            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // Seed the admin user
            var adminEmail = "admin@example.com";
            var adminPassword = "Admin@1234";
            if (await userManager.FindByEmailAsync(adminEmail) == null)
            {
                var adminUser = new ApplicationUser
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
            if (await userManager.FindByEmailAsync(kimEmail) == null)
            {
                var kimUser = new ApplicationUser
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
                    }
                }
            }
        }
    }
}
