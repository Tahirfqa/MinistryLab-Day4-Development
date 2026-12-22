using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MinistryLab.Models;

namespace MinistryLab.Services;

public sealed record DepartmentResponse(int DepartmentId, string Name);

public sealed record BudgetResponse(
    int BudgetId,
    int DepartmentId,
    string Department,
    int FiscalYear,
    decimal Allocated,
    decimal Actual,
    decimal Committed,
    decimal Pending,
    decimal Available,
    decimal Utilization);

public static class BudgetApi
{
    public static WebApplication MapBudgetApi(this WebApplication app)
    {
        app.MapGet("/api/departments", GetDepartments)
            .WithName("GetDepartments")
            .RequireAuthorization();
        app.MapGet("/api/budgets", GetBudgets)
            .WithName("GetBudgets")
            .RequireAuthorization();
        return app;
    }

    private static async Task<IResult> GetDepartments(
        ClaimsPrincipal principal,
        IUserAccessService access,
        ILedger ledger)
    {
        var assignments = await access.GetAssignmentsAsync(principal);
        if (assignments.Count == 0)
            return Results.Forbid();

        var workspaces = await Task.WhenAll(assignments.Select(ledger.Read));
        var departments = workspaces.SelectMany(workspace => workspace.Lines)
            .DistinctBy(line => line.DepartmentId)
            .Select(line => new DepartmentResponse(line.DepartmentId, line.Department))
            .OrderBy(department => department.Name)
            .ToList();
        return Results.Ok(departments);
    }

    private static async Task<IResult> GetBudgets(
        [FromQuery] int? fiscalYear,
        [FromQuery] int? departmentId,
        ClaimsPrincipal principal,
        IUserAccessService access,
        ILedger ledger)
    {
        var assignments = await access.GetAssignmentsAsync(principal);
        if (assignments.Count == 0)
            return Results.Forbid();

        var workspaces = await Task.WhenAll(assignments.Select(ledger.Read));
        var lines = workspaces.SelectMany(workspace => workspace.Lines).DistinctBy(line => line.Id).ToList();
        if (departmentId is not null && !lines.Any(line => line.DepartmentId == departmentId.Value))
            return Results.Forbid();

        var budgets = lines
            .Where(line => (fiscalYear is null || line.Year == fiscalYear.Value)
                && (departmentId is null || line.DepartmentId == departmentId.Value))
            .OrderByDescending(line => line.Year)
            .ThenBy(line => line.Department)
            .Select(line => new BudgetResponse(
                line.Id,
                line.DepartmentId,
                line.Department,
                line.Year,
                line.Funds.Allocated,
                line.Funds.Actual,
                line.Funds.Committed,
                line.Funds.Pending,
                line.Funds.Available,
                line.Funds.Utilization))
            .ToList();
        return Results.Ok(budgets);
    }
}
