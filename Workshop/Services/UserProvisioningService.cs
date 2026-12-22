using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MinistryLab.Data;

namespace MinistryLab.Services;

public sealed record ManagedUser(string DisplayName, string Email, string Role, string Department);
public sealed record UserProvisioningResult(bool Succeeded, IReadOnlyList<string> Errors);

public sealed class UserProvisioningService(
    UserManager<IdentityUser> userManager,
    IDbContextFactory<BudgetDbContext> contextFactory)
{
    private static readonly string[] AssignableRoles = ["Employee", "Approver", "Finance"];

    public async Task<IReadOnlyList<ManagedUser>> ListAsync()
    {
        var accounts = await userManager.Users.AsNoTracking().ToListAsync();
        var subjects = accounts.Select(account => account.Id).ToArray();
        if (subjects.Length == 0)
            return [];

        await using var db = await contextFactory.CreateDbContextAsync();
        var users = await db.Users.AsNoTracking()
            .Where(user => subjects.Contains(user.IdentitySubject))
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Department)
            .OrderBy(user => user.DisplayName)
            .ToListAsync();

        return users.SelectMany(user => user.RoleAssignments.Select(assignment => new ManagedUser(
                user.DisplayName,
                user.Email ?? "",
                assignment.Role.Name,
                assignment.Department?.Name ?? "All departments")))
            .ToList();
    }

    public async Task<UserProvisioningResult> CreateAsync(
        string displayName, string email, string password, string roleName, int? departmentId)
    {
        displayName = displayName.Trim();
        email = email.Trim();
        if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(email))
            return Failure("Enter the user's name and email address.");
        if (email.Length > 256)
            return Failure("Email addresses must be 256 characters or fewer.");
        if (!AssignableRoles.Contains(roleName, StringComparer.Ordinal))
            return Failure("Select Employee, Approver, or Finance Officer.");

        if (roleName == "Finance")
            departmentId = null;
        else if (departmentId is null)
            return Failure("Select a department for employee and approver accounts.");

        await using var db = await contextFactory.CreateDbContextAsync();
        var role = await db.Roles.SingleOrDefaultAsync(item => item.Name == roleName);
        if (role is null)
            return Failure("The selected application role is not configured in the database.");

        DepartmentEntity? department = null;
        if (departmentId is not null)
        {
            department = await db.Departments.SingleOrDefaultAsync(item =>
                item.DepartmentId == departmentId && item.IsActive);
            if (department is null)
                return Failure("Select an active department.");
        }

        var account = new IdentityUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = false,
            LockoutEnabled = true
        };
        var createResult = await userManager.CreateAsync(account, password);
        if (!createResult.Succeeded)
            return new(false, createResult.Errors.Select(error => error.Description).ToList());

        var roleResult = await userManager.AddToRoleAsync(account, roleName);
        if (!roleResult.Succeeded)
        {
            var cleanup = await userManager.DeleteAsync(account);
            var errors = roleResult.Errors.Select(error => error.Description).ToList();
            if (!cleanup.Succeeded)
                errors.Add("The login account could not be rolled back; contact the system administrator.");
            return new(false, errors);
        }

        db.Users.Add(new UserEntity
        {
            DisplayName = displayName,
            Email = email,
            IdentitySubject = account.Id,
            IsActive = true,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            RoleAssignments =
            {
                new UserRoleAssignmentEntity
                {
                    RoleId = role.RoleId,
                    DepartmentId = department?.DepartmentId
                }
            }
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var cleanup = await userManager.DeleteAsync(account);
            var errors = new List<string>
            {
                "The user's departmental profile could not be saved, so no login was created."
            };
            if (!cleanup.Succeeded)
                errors.Add("The login account could not be rolled back; contact the system administrator.");
            return new(false, errors);
        }

        return new(true, []);
    }

    private static UserProvisioningResult Failure(string error) => new(false, [error]);
}
