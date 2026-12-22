namespace MinistryLab.Models;

/// <summary>The exact transfer reviewed by the officer, with both department-year budget IDs.</summary>
public record TransferOrder(int Year, int SourceId, int DestinationId, decimal Amount, string Reason);

/// <summary>An immutable history entry for a completed transfer.</summary>
public record BudgetTransfer(int Id, TransferOrder Order, string Officer, DateTimeOffset At)
{
    public string Reference => $"BT-{Id:D5}";
}
