using Microsoft.AspNetCore.Mvc;
using MinistryLab.Data;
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
            .WithName("GetDepartments");
        app.MapGet("/api/budgets", GetBudgets)
            .WithName("GetBudgets");
        return app;
    }

    private static async Task<IResult> GetDepartments(ILedger ledger)
    {
        var workspace = await ledger.Read(SampleData.Finance);
        var departments = workspace.Lines
            .GroupBy(line => new { line.DepartmentId, line.Department })
            .Select(group => new DepartmentResponse(group.Key.DepartmentId, group.Key.Department))
            .OrderBy(department => department.Name)
            .ToList();
        return Results.Ok(departments);
    }

    private static async Task<IResult> GetBudgets(
        [FromQuery] int? fiscalYear,
        ILedger ledger)
    {
        var workspace = await ledger.Read(SampleData.Finance);
        var budgets = workspace.Lines
            .Where(line => fiscalYear is null || line.Year == fiscalYear.Value)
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
