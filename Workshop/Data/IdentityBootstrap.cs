using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MinistryLab.Data;

public static class IdentityBootstrap
{
    private static readonly string[] ApplicationRoles = ["Administrator", "Employee", "Approver", "Finance"];

    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        if (isDevelopment)
        {
            var db = services.GetRequiredService<ApplicationIdentityDbContext>();
            await db.Database.MigrateAsync();
        }

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var roleName in ApplicationRoles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
                continue;

            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded)
                throw new InvalidOperationException($"Unable to configure the {roleName} application role.");
        }

        if (!isDevelopment)
            return;

        var username = configuration["Admin:username"]?.Trim();
        var password = configuration["Admin:password"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Configure Admin:username and Admin:password with .NET user-secrets before starting the Development application.");

        var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        var administrator = await userManager.FindByNameAsync(username);
        if (administrator is null)
        {
            administrator = new IdentityUser
            {
                UserName = username,
                Email = username.Contains('@') ? username : null,
                EmailConfirmed = username.Contains('@'),
                LockoutEnabled = true
            };
            // Preserve the administrator's configured bootstrap password; new managed accounts use the normal strong password validator.
            var passwordHasher = services.GetRequiredService<IPasswordHasher<IdentityUser>>();
            administrator.PasswordHash = passwordHasher.HashPassword(administrator, password);
            var createResult = await userManager.CreateAsync(administrator);
            if (!createResult.Succeeded)
                throw new InvalidOperationException("The configured initial administrator could not be created. Check its user-secrets configuration.");
        }

        if (!await userManager.IsInRoleAsync(administrator, "Administrator"))
        {
            var roleResult = await userManager.AddToRoleAsync(administrator, "Administrator");
            if (!roleResult.Succeeded)
                throw new InvalidOperationException("Unable to grant the configured initial account the Administrator role.");
        }
    }
}
