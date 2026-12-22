using System.Security.Claims;
using MinistryLab.Models;
namespace MinistryLab.Services;

/// <summary>Creates a downloadable CSV using the same ledger data as the financial workspace.</summary>
public static class SummaryExport
{
    /// <summary>Read the year and department from the download URL. Department zero includes all departments.</summary>
    public static async Task<IResult> Download(
        int year,
        int department,
        ClaimsPrincipal principal,
        IUserAccessService access,
        ILedger ledger)
    {
        var assignments = await access.GetAssignmentsAsync(principal);
        if (assignments.Count == 0)
            return Results.Forbid();

        var workspaces = await Task.WhenAll(assignments.Select(ledger.Read));
        var accessibleLines = workspaces.SelectMany(workspace => workspace.Lines)
            .DistinctBy(line => line.Id)
            .ToList();
        if (department != 0 && !accessibleLines.Any(line => line.DepartmentId == department))
            return Results.Forbid();

        var rows = accessibleLines
            .Where(balance => balance.Year == year && (department == 0 || balance.DepartmentId == department))
            .ToList();
        // Use invariant numeric formatting so decimal separators do not depend on the computer language.
        string Row(string name, Balance b) => FormattableString.Invariant(
            $"\"{name}\",{year},{b.Allocated:F2},{b.Actual:F2},{b.Committed:F2},{b.Available:F2},{b.Pending:F2},{b.Utilization}");
        var csv = "Department,Year,Allocated QAR,Actual QAR,Committed QAR,Available QAR,Pending QAR,Utilization %\r\n" +
            string.Join("\r\n", rows.Select(r => Row(r.Department, r.Funds))) + "\r\n" +
            Row("Total", Balance.Sum(rows.Select(r => r.Funds)));
        return Results.File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", $"Budget-{year}.csv");
    }
}
