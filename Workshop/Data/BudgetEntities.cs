namespace MinistryLab.Data;

public sealed class DepartmentEntity
{
    public int DepartmentId { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public ICollection<BudgetEntity> Budgets { get; } = new List<BudgetEntity>();
    public ICollection<UserRoleAssignmentEntity> RoleAssignments { get; } = new List<UserRoleAssignmentEntity>();
}

public sealed class UserEntity
{
    public int UserId { get; set; }
    public string DisplayName { get; set; } = null!;
    public string? Email { get; set; }
    public string IdentitySubject { get; set; } = null!;
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public ICollection<UserRoleAssignmentEntity> RoleAssignments { get; } = new List<UserRoleAssignmentEntity>();
    public ICollection<RequestEntity> OwnedRequests { get; } = new List<RequestEntity>();
    public ICollection<RequestHistoryEntity> RequestHistory { get; } = new List<RequestHistoryEntity>();
    public ICollection<PaymentEntity> RecordedPayments { get; } = new List<PaymentEntity>();
    public ICollection<BudgetTransferEntity> CreatedTransfers { get; } = new List<BudgetTransferEntity>();
}

public sealed class RoleEntity
{
    public int RoleId { get; set; }
    public string Name { get; set; } = null!;
    public ICollection<UserRoleAssignmentEntity> Assignments { get; } = new List<UserRoleAssignmentEntity>();
}

public sealed class UserRoleAssignmentEntity
{
    public int AssignmentId { get; set; }
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public int? DepartmentId { get; set; }
    public UserEntity User { get; set; } = null!;
    public RoleEntity Role { get; set; } = null!;
    public DepartmentEntity? Department { get; set; }
}

public sealed class RequestCategoryEntity
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public ICollection<RequestEntity> Requests { get; } = new List<RequestEntity>();
}

public sealed class BudgetEntity
{
    public int BudgetId { get; set; }
    public int DepartmentId { get; set; }
    public short FiscalYear { get; set; }
    public decimal InitialAllocation { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DepartmentEntity Department { get; set; } = null!;
    public ICollection<RequestEntity> Requests { get; } = new List<RequestEntity>();
    public ICollection<PaymentEntity> Payments { get; } = new List<PaymentEntity>();
    public ICollection<BudgetTransferEntity> SourceTransfers { get; } = new List<BudgetTransferEntity>();
    public ICollection<BudgetTransferEntity> DestinationTransfers { get; } = new List<BudgetTransferEntity>();
}

public sealed class RequestEntity
{
    public int RequestId { get; set; }
    public int BudgetId { get; set; }
    public int OwnerUserId { get; set; }
    public int CategoryId { get; set; }
    public string Title { get; set; } = null!;
    public string Purpose { get; set; } = null!;
    public decimal Amount { get; set; }
    public DateTimeOffset SubmittedAtUtc { get; set; }
    public string Status { get; set; } = null!;
    public byte[] RowVersion { get; set; } = null!;
    public BudgetEntity Budget { get; set; } = null!;
    public UserEntity Owner { get; set; } = null!;
    public RequestCategoryEntity Category { get; set; } = null!;
    public ICollection<RequestHistoryEntity> History { get; } = new List<RequestHistoryEntity>();
    public PaymentEntity? Payment { get; set; }
}

public sealed class RequestHistoryEntity
{
    public long HistoryId { get; set; }
    public int RequestId { get; set; }
    public int ActorUserId { get; set; }
    public string EventType { get; set; } = null!;
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string Comment { get; set; } = null!;
    public RequestEntity Request { get; set; } = null!;
    public UserEntity Actor { get; set; } = null!;
}

public sealed class PaymentEntity
{
    public long PaymentId { get; set; }
    public int BudgetId { get; set; }
    public int? RequestId { get; set; }
    public int? RecordedByUserId { get; set; }
    public DateOnly PaymentDate { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public string Description { get; set; } = null!;
    public decimal Amount { get; set; }
    public BudgetEntity Budget { get; set; } = null!;
    public RequestEntity? Request { get; set; }
    public UserEntity? RecordedByUser { get; set; }
}

public sealed class BudgetTransferEntity
{
    public long TransferId { get; set; }
    public int SourceBudgetId { get; set; }
    public int DestinationBudgetId { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = null!;
    public int CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public BudgetEntity SourceBudget { get; set; } = null!;
    public BudgetEntity DestinationBudget { get; set; } = null!;
    public UserEntity CreatedByUser { get; set; } = null!;
}

public sealed class BudgetBalanceEntity
{
    public int BudgetId { get; set; }
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = null!;
    public short FiscalYear { get; set; }
    public decimal CurrentAllocation { get; set; }
    public decimal ActualAmount { get; set; }
    public decimal CommittedAmount { get; set; }
    public decimal PendingAmount { get; set; }
    public decimal AvailableAmount { get; set; }
}
