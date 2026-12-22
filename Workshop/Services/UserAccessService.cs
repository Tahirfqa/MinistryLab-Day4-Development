using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MinistryLab.Data;
using MinistryLab.Models;

namespace MinistryLab.Services;

public interface IUserAccessService
{
    Task<IReadOnlyList<Viewer>> GetAssignmentsAsync(ClaimsPrincipal principal);
}

public sealed class UserAccessService(IDbContextFactory<BudgetDbContext> contextFactory) : IUserAccessService
{
    public async Task<IReadOnlyList<Viewer>> GetAssignmentsAsync(ClaimsPrincipal principal)
    {
        var identitySubject = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(identitySubject))
            return [];

        await using var db = await contextFactory.CreateDbContextAsync();
        var account = await db.Users.AsNoTracking()
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Department)
            .SingleOrDefaultAsync(user => user.IdentitySubject == identitySubject && user.IsActive);
        if (account is null)
            return [];

        return account.RoleAssignments
            .Where(assignment => assignment.Role.Name is "Employee" or "Approver" or "Finance"
                && principal.IsInRole(assignment.Role.Name)
                && (assignment.Role.Name == "Finance" && assignment.DepartmentId is null
                    || assignment.Role.Name != "Finance" && assignment.DepartmentId is not null
                    && assignment.Department is { IsActive: true }))
            .Select(assignment => new Viewer(
                account.DisplayName,
                assignment.DepartmentId ?? 0,
                assignment.Department?.Name ?? "Finance",
                assignment.Role.Name,
                account.IdentitySubject))
            .ToList();
    }
}
