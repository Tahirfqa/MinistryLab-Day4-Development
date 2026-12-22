using System.Data;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using MinistryLab.Data;
using MinistryLab.Models;

namespace MinistryLab.Services;

/// <summary>Persists the budget workflow in the existing SQL Server database using EF Core.</summary>
public sealed class EfCoreLedger(
    IDbContextFactory<BudgetDbContext> contextFactory,
    LedgerChangeNotifier changes) : ILedger
{
    private static readonly TimeSpan QatarOffset = TimeSpan.FromHours(3);

    public event Action? AllocationsChanged
    {
        add => changes.Changed += value;
        remove => changes.Changed -= value;
    }

    public async Task<Workspace> Read(Viewer viewer)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        var actor = await ResolveActor(db, viewer);
        var balances = await db.BudgetBalances.AsNoTracking()
            .Where(balance => viewer.Role == "Finance" || balance.DepartmentId == viewer.DepartmentId)
            .OrderByDescending(balance => balance.FiscalYear)
            .ThenBy(balance => balance.DepartmentName)
            .ToListAsync();
        var lines = balances.Select(ToLine).ToList();
        var budgetIds = lines.Select(line => line.Id).ToArray();

        var requestQuery = db.Requests.AsNoTracking()
            .Where(request => budgetIds.Contains(request.BudgetId));
        if (viewer.Role == "Employee")
            requestQuery = requestQuery.Where(request => request.OwnerUserId == actor.UserId);

        var requestEntities = await requestQuery
            .Include(request => request.Budget).ThenInclude(budget => budget.Department)
            .Include(request => request.Owner)
            .Include(request => request.Category)
            .Include(request => request.History.OrderBy(history => history.OccurredAtUtc).ThenBy(history => history.HistoryId))
                .ThenInclude(history => history.Actor)
            .Include(request => request.Payment).ThenInclude(payment => payment!.RecordedByUser)
            .OrderByDescending(request => request.SubmittedAtUtc)
            .ToListAsync();
        var requests = requestEntities.Select(ToTicket).ToList();

        List<Payment> payments = [];
        List<BudgetTransfer> transfers = [];
        if (viewer.Role == "Finance")
        {
            var paymentEntities = await db.Payments.AsNoTracking()
                .Include(payment => payment.Budget).ThenInclude(budget => budget.Department)
                .OrderByDescending(payment => payment.PaymentDate)
                .ThenByDescending(payment => payment.RequestId)
                .ToListAsync();
            payments = paymentEntities.Select(ToPayment).ToList();

            var transferEntities = await db.BudgetTransfers.AsNoTracking()
                .Include(transfer => transfer.SourceBudget).ThenInclude(budget => budget.Department)
                .Include(transfer => transfer.DestinationBudget).ThenInclude(budget => budget.Department)
                .Include(transfer => transfer.CreatedByUser)
                .OrderByDescending(transfer => transfer.TransferId)
                .ToListAsync();
            transfers = transferEntities.Select(ToTransfer).ToList();
        }

        return new Workspace(viewer, lines, requests, payments, transfers);
    }

    public async Task<BudgetTransfer> Transfer(Viewer viewer, TransferOrder order)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var actor = await ResolveActor(db, viewer);
        if (viewer.Role != "Finance")
            throw new UnauthorizedAccessException();

        var balances = await db.BudgetBalances.AsNoTracking()
            .Where(balance => balance.BudgetId == order.SourceId || balance.BudgetId == order.DestinationId)
            .ToListAsync();
        var source = balances.SingleOrDefault(balance => balance.BudgetId == order.SourceId);
        var destination = balances.SingleOrDefault(balance => balance.BudgetId == order.DestinationId);
        FinancialRules.ValidateTransfer(order, source is null ? null : ToLine(source),
            destination is null ? null : ToLine(destination));

        var transfer = new BudgetTransferEntity
        {
            SourceBudgetId = order.SourceId,
            DestinationBudgetId = order.DestinationId,
            Amount = order.Amount,
            Reason = order.Reason.Trim(),
            CreatedByUserId = actor.UserId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.BudgetTransfers.Add(transfer);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        changes.NotifyChanged();
        return new BudgetTransfer(checked((int)transfer.TransferId),
            order with { Reason = transfer.Reason }, viewer.Name, transfer.CreatedAtUtc);
    }

    public async Task<int> Submit(Viewer viewer, int budgetId, Draft draft)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var actor = await ResolveActor(db, viewer);
        var budget = await db.Budgets.AsNoTracking()
            .Include(item => item.Department)
            .SingleOrDefaultAsync(item => item.BudgetId == budgetId);
        if (viewer.Role != "Employee" || budget?.DepartmentId != viewer.DepartmentId)
            throw new UnauthorizedAccessException();

        FinancialRules.Validate(draft);
        var category = await db.RequestCategories.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Name == draft.Category && item.IsActive);
        if (category is null)
            throw new ValidationException("Select a listed category and use at most two decimal places.");

        var now = DateTimeOffset.UtcNow;
        var request = new RequestEntity
        {
            BudgetId = budgetId,
            OwnerUserId = actor.UserId,
            CategoryId = category.CategoryId,
            Title = draft.Title,
            Purpose = draft.Purpose,
            Amount = draft.Amount,
            SubmittedAtUtc = now,
            Status = Stage.Pending.ToString()
        };
        db.Requests.Add(request);
        await db.SaveChangesAsync();

        db.RequestHistory.Add(new RequestHistoryEntity
        {
            RequestId = request.RequestId,
            ActorUserId = actor.UserId,
            EventType = "Submitted",
            OccurredAtUtc = now,
            Comment = ""
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        changes.NotifyChanged();
        return request.RequestId;
    }

    public async Task Decide(Viewer viewer, int id, Stage outcome, string comment)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var actor = await ResolveActor(db, viewer);
        var request = await db.Requests
            .Include(item => item.Budget).ThenInclude(budget => budget.Department)
            .Include(item => item.Owner)
            .Include(item => item.Category)
            .Include(item => item.History.OrderBy(history => history.OccurredAtUtc).ThenBy(history => history.HistoryId))
                .ThenInclude(history => history.Actor)
            .Include(item => item.Payment).ThenInclude(payment => payment!.RecordedByUser)
            .SingleOrDefaultAsync(item => item.RequestId == id);
        if (request is null)
            throw new ValidationException("Request not found.");
        if (viewer.Role != "Approver" || viewer.DepartmentId != request.Budget.DepartmentId || actor.UserId == request.OwnerUserId)
            throw new UnauthorizedAccessException();

        var balance = await db.BudgetBalances.AsNoTracking()
            .SingleOrDefaultAsync(item => item.BudgetId == request.BudgetId);
        if (balance is null)
            throw new ValidationException("Budget not found.");

        FinancialRules.ValidateDecision(ToTicket(request), outcome, comment, balance.AvailableAmount);
        var now = DateTimeOffset.UtcNow;
        request.Status = outcome.ToString();
        db.RequestHistory.Add(new RequestHistoryEntity
        {
            RequestId = request.RequestId,
            ActorUserId = actor.UserId,
            EventType = outcome.ToString(),
            OccurredAtUtc = now,
            Comment = comment.Trim()
        });

        try
        {
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException("This request has already been updated. Refresh and try again.");
        }

        changes.NotifyChanged();
    }

    public async Task Pay(Viewer viewer, int id)
    {
        await using var db = await contextFactory.CreateDbContextAsync();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var actor = await ResolveActor(db, viewer);
        if (viewer.Role != "Finance")
            throw new UnauthorizedAccessException();

        var request = await db.Requests
            .Include(item => item.Budget)
            .Include(item => item.Payment)
            .SingleOrDefaultAsync(item => item.RequestId == id);
        if (request is null)
            throw new ValidationException("Request not found.");
        if (request.Status != Stage.Approved.ToString())
            throw new ValidationException("Only approved requests can be paid.");
        if (request.Payment is not null)
            throw new ValidationException("This request has already been paid.");

        var paidAt = DateTimeOffset.UtcNow;
        var qatarNow = paidAt.ToOffset(QatarOffset);
        db.Payments.Add(new PaymentEntity
        {
            BudgetId = request.BudgetId,
            RequestId = request.RequestId,
            RecordedByUserId = actor.UserId,
            PaymentDate = DateOnly.FromDateTime(qatarNow.DateTime),
            RecordedAtUtc = paidAt,
            Description = request.Title,
            Amount = request.Amount
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        changes.NotifyChanged();
    }

    private static async Task<UserEntity> ResolveActor(BudgetDbContext db, Viewer viewer)
    {
        var actor = await db.Users
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .SingleOrDefaultAsync(user => user.IdentitySubject == viewer.IdentitySubject && user.IsActive);
        if (string.IsNullOrEmpty(viewer.IdentitySubject) || actor is null || !actor.RoleAssignments.Any(assignment =>
                assignment.Role.Name == viewer.Role &&
                (assignment.DepartmentId == viewer.DepartmentId ||
                 viewer.Role == "Finance" && assignment.DepartmentId is null)))
            throw new UnauthorizedAccessException();

        return actor;
    }

    private static Line ToLine(BudgetBalanceEntity balance) => new(
        balance.BudgetId,
        balance.DepartmentId,
        balance.DepartmentName,
        balance.FiscalYear,
        new Balance(balance.CurrentAllocation, balance.ActualAmount,
            balance.CommittedAmount, balance.PendingAmount));

    private static Ticket ToTicket(RequestEntity request)
    {
        var history = request.History
            .Where(entry => entry.EventType != "Paid")
            .OrderBy(entry => entry.OccurredAtUtc)
            .ThenBy(entry => entry.HistoryId)
            .Select(entry => new Entry(entry.Actor.DisplayName,
                entry.EventType == "Submitted" ? Stage.Pending : Enum.Parse<Stage>(entry.EventType),
                entry.OccurredAtUtc, entry.Comment))
            .ToList();
        var paidAt = request.Payment?.RecordedAtUtc.ToOffset(QatarOffset);

        return new Ticket(request.RequestId, request.BudgetId, request.Budget.Department.Name,
            request.Owner.DisplayName, request.Title, request.Purpose, request.Category.Name,
            request.Amount, request.SubmittedAtUtc, Enum.Parse<Stage>(request.Status), history,
            paidAt, request.Payment?.RecordedByUser?.DisplayName);
    }

    private static Payment ToPayment(PaymentEntity payment) => new(
        payment.BudgetId, payment.PaymentDate, payment.Description, payment.Amount, payment.RequestId);

    private static BudgetTransfer ToTransfer(BudgetTransferEntity transfer) => new(
        checked((int)transfer.TransferId),
        new TransferOrder(transfer.SourceBudget.FiscalYear, transfer.SourceBudgetId,
            transfer.DestinationBudgetId, transfer.Amount, transfer.Reason),
        transfer.CreatedByUser.DisplayName, transfer.CreatedAtUtc);
}
