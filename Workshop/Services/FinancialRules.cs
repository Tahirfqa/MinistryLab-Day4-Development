using MinistryLab.Models;
using System.ComponentModel.DataAnnotations;

namespace MinistryLab.Services;

/// <summary>Shared calculations and validation used by the workshop workflow. These methods have no UI or storage dependencies.</summary>
public static class FinancialRules
{
    public static IEnumerable<Ticket> Commitments(IEnumerable<Ticket> requests) =>
        requests.Where(request => request.Status == Stage.Approved && !request.IsPaid);

    /// <summary>Build a summary for a single budget ID from the supplied records.</summary>
    public static Balance Calculate(Budget budget, IEnumerable<Ticket> requests, IEnumerable<Payment> payments)
    {
        var entries = requests.Where(r => r.BudgetId == budget.Id).ToList();
        var actual = payments.Where(p => p.BudgetId == budget.Id).Sum(p => p.Amount);
        var committed = Commitments(entries).Sum(r => r.Amount);
        var pending = entries.Where(r => r.Status == Stage.Pending).Sum(r => r.Amount);
        return new Balance(budget.Allocation, actual, committed, pending);
    }

    /// <summary>Use the same checks for the review screen and the final ledger update.</summary>
    public static void ValidateTransfer(TransferOrder order, Line? source, Line? destination)
    {
        if (source is null || destination is null || source.Id != order.SourceId || destination.Id != order.DestinationId)
            throw new ValidationException("Select both departments.");
        if (source.DepartmentId == destination.DepartmentId)
            throw new ValidationException("Choose two different departments.");
        if (source.Year != order.Year || destination.Year != order.Year)
            throw new ValidationException("Both budgets must belong to the selected fiscal year.");
        if (order.Amount <= 0 || decimal.Round(order.Amount, 2) != order.Amount)
            throw new ValidationException("Enter a positive amount with up to two decimal places.");
        if (order.Amount > source.Funds.Available)
            throw new ValidationException("The amount exceeds the available source balance.");
        if (string.IsNullOrWhiteSpace(order.Reason) || order.Reason.Length > 600)
            throw new ValidationException("Enter a reason of up to 600 characters.");
    }

    /// <summary>Normalize user input before applying model annotations and additional category and currency checks.</summary>
    public static void Validate(Draft draft)
    {
        draft.Title = draft.Title.Trim();
        draft.Purpose = draft.Purpose.Trim();
        Validator.ValidateObject(draft, new ValidationContext(draft), true);
        if (!Draft.Categories.Contains(draft.Category) || decimal.Round(draft.Amount, 2) != draft.Amount)
            throw new ValidationException("Select a listed category and use at most two decimal places.");
    }

    /// <summary>Validate the decision against the latest request state and report failures to the caller as validation errors.</summary>
    public static void ValidateDecision(Ticket request, Stage outcome, string comment, decimal available)
    {
        if (request.Status != Stage.Pending)
            throw new ValidationException("This request has already been decided.");
        if (outcome is not (Stage.Approved or Stage.Rejected) || comment.Length > 600 ||
            outcome == Stage.Rejected && string.IsNullOrWhiteSpace(comment))
            throw new ValidationException("Enter a reason for rejection. Comments can contain up to 600 characters.");
        if (outcome == Stage.Approved && request.Amount > available)
            throw new ValidationException("Insufficient available budget. This request remains pending.");
    }
}
