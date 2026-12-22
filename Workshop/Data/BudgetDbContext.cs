using Microsoft.EntityFrameworkCore;

namespace MinistryLab.Data;

public sealed class BudgetDbContext(DbContextOptions<BudgetDbContext> options) : DbContext(options)
{
    public DbSet<DepartmentEntity> Departments => Set<DepartmentEntity>();
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<RoleEntity> Roles => Set<RoleEntity>();
    public DbSet<UserRoleAssignmentEntity> UserRoleAssignments => Set<UserRoleAssignmentEntity>();
    public DbSet<RequestCategoryEntity> RequestCategories => Set<RequestCategoryEntity>();
    public DbSet<BudgetEntity> Budgets => Set<BudgetEntity>();
    public DbSet<RequestEntity> Requests => Set<RequestEntity>();
    public DbSet<RequestHistoryEntity> RequestHistory => Set<RequestHistoryEntity>();
    public DbSet<PaymentEntity> Payments => Set<PaymentEntity>();
    public DbSet<BudgetTransferEntity> BudgetTransfers => Set<BudgetTransferEntity>();
    public DbSet<BudgetBalanceEntity> BudgetBalances => Set<BudgetBalanceEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DepartmentEntity>(entity =>
        {
            entity.ToTable("Departments", "dbo");
            entity.HasKey(x => x.DepartmentId).HasName("PK_Departments");
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UQ_Departments_Code");
        });

        modelBuilder.Entity<UserEntity>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(x => x.UserId).HasName("PK_Users");
            entity.Property(x => x.DisplayName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(320);
            entity.Property(x => x.IdentitySubject).HasMaxLength(200).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Property(x => x.CreatedAtUtc).HasPrecision(0).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            entity.HasIndex(x => x.IdentitySubject).IsUnique().HasDatabaseName("UQ_Users_IdentitySubject");
            entity.HasIndex(x => x.Email).IsUnique().HasFilter("[Email] IS NOT NULL").HasDatabaseName("UX_Users_Email");
        });

        modelBuilder.Entity<RoleEntity>(entity =>
        {
            entity.ToTable("Roles", "dbo");
            entity.HasKey(x => x.RoleId).HasName("PK_Roles");
            entity.Property(x => x.Name).HasMaxLength(50).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UQ_Roles_Name");
        });

        modelBuilder.Entity<UserRoleAssignmentEntity>(entity =>
        {
            entity.ToTable("UserRoleAssignments", "dbo");
            entity.HasKey(x => x.AssignmentId).HasName("PK_UserRoleAssignments");
            entity.HasOne(x => x.User).WithMany(x => x.RoleAssignments).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.Role).WithMany(x => x.Assignments).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.Department).WithMany(x => x.RoleAssignments).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.UserId, x.RoleId, x.DepartmentId }).IsUnique()
                .HasFilter("[DepartmentId] IS NOT NULL").HasDatabaseName("UX_UserRoleAssignments_User_Role_Department");
            entity.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique()
                .HasFilter("[DepartmentId] IS NULL").HasDatabaseName("UX_UserRoleAssignments_User_Role_Global");
            entity.HasIndex(x => x.DepartmentId).HasDatabaseName("IX_UserRoleAssignments_DepartmentId");
        });

        modelBuilder.Entity<RequestCategoryEntity>(entity =>
        {
            entity.ToTable("RequestCategories", "dbo");
            entity.HasKey(x => x.CategoryId).HasName("PK_RequestCategories");
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UQ_RequestCategories_Name");
        });

        modelBuilder.Entity<BudgetEntity>(entity =>
        {
            entity.ToTable("Budgets", "dbo");
            entity.HasKey(x => x.BudgetId).HasName("PK_Budgets");
            entity.Property(x => x.InitialAllocation).HasPrecision(19, 2);
            entity.Property(x => x.CreatedAtUtc).HasPrecision(0).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            entity.HasOne(x => x.Department).WithMany(x => x.Budgets).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.DepartmentId, x.FiscalYear }).IsUnique().HasDatabaseName("UQ_Budgets_Department_FiscalYear");
        });

        modelBuilder.Entity<RequestEntity>(entity =>
        {
            entity.ToTable("Requests", "dbo");
            entity.HasKey(x => x.RequestId).HasName("PK_Requests");
            entity.HasAlternateKey(x => new { x.BudgetId, x.RequestId }).HasName("UQ_Requests_Budget_Request");
            entity.Property(x => x.Title).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(19, 2);
            entity.Property(x => x.SubmittedAtUtc).HasPrecision(0).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            entity.Property(x => x.Status).HasMaxLength(20).HasDefaultValue("Pending").IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasOne(x => x.Budget).WithMany(x => x.Requests).HasForeignKey(x => x.BudgetId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.Owner).WithMany(x => x.OwnedRequests).HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.Category).WithMany(x => x.Requests).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.BudgetId, x.Status, x.SubmittedAtUtc })
                .IsDescending(false, false, true).HasDatabaseName("IX_Requests_Budget_Status_Submitted")
                .IncludeProperties(x => new { x.OwnerUserId, x.CategoryId, x.Title, x.Amount });
            entity.HasIndex(x => new { x.OwnerUserId, x.SubmittedAtUtc }).IsDescending(false, true)
                .HasDatabaseName("IX_Requests_Owner_Submitted");
        });

        modelBuilder.Entity<RequestHistoryEntity>(entity =>
        {
            entity.ToTable("RequestHistory", "dbo");
            entity.HasKey(x => x.HistoryId).HasName("PK_RequestHistory");
            entity.Property(x => x.EventType).HasMaxLength(20).IsRequired();
            entity.Property(x => x.OccurredAtUtc).HasPrecision(0).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            entity.Property(x => x.Comment).HasMaxLength(600).HasDefaultValue("").IsRequired();
            entity.HasOne(x => x.Request).WithMany(x => x.History).HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.Actor).WithMany(x => x.RequestHistory).HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.RequestId, x.OccurredAtUtc, x.HistoryId }).HasDatabaseName("IX_RequestHistory_Request_Occurred");
        });

        modelBuilder.Entity<PaymentEntity>(entity =>
        {
            entity.ToTable("Payments", "dbo");
            entity.HasKey(x => x.PaymentId).HasName("PK_Payments");
            entity.Property(x => x.PaymentDate).HasColumnType("date");
            entity.Property(x => x.RecordedAtUtc).HasPrecision(0).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(19, 2);
            entity.HasOne(x => x.Budget).WithMany(x => x.Payments).HasForeignKey(x => x.BudgetId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.Request).WithOne(x => x.Payment)
                .HasForeignKey<PaymentEntity>(x => new { x.BudgetId, x.RequestId })
                .HasPrincipalKey<RequestEntity>(x => new { x.BudgetId, x.RequestId })
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.RecordedByUser).WithMany(x => x.RecordedPayments).HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => x.RequestId).IsUnique().HasFilter("[RequestId] IS NOT NULL").HasDatabaseName("UX_Payments_Request");
            entity.HasIndex(x => new { x.BudgetId, x.PaymentDate }).IsDescending(false, true)
                .HasDatabaseName("IX_Payments_Budget_PaymentDate")
                .IncludeProperties(x => new { x.RequestId, x.Description, x.Amount });
        });

        modelBuilder.Entity<BudgetTransferEntity>(entity =>
        {
            // SQL Server requires a trigger-compatible insert when returning the transfer ID.
            entity.ToTable("BudgetTransfers", "dbo", table => table.UseSqlOutputClause(false));
            entity.HasKey(x => x.TransferId).HasName("PK_BudgetTransfers");
            entity.Property(x => x.Amount).HasPrecision(19, 2);
            entity.Property(x => x.Reason).HasMaxLength(600).IsRequired();
            entity.Property(x => x.CreatedAtUtc).HasPrecision(0).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            entity.HasOne(x => x.SourceBudget).WithMany(x => x.SourceTransfers).HasForeignKey(x => x.SourceBudgetId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.DestinationBudget).WithMany(x => x.DestinationTransfers).HasForeignKey(x => x.DestinationBudgetId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne(x => x.CreatedByUser).WithMany(x => x.CreatedTransfers).HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.SourceBudgetId, x.CreatedAtUtc }).IsDescending(false, true).HasDatabaseName("IX_BudgetTransfers_Source_Created");
            entity.HasIndex(x => new { x.DestinationBudgetId, x.CreatedAtUtc }).IsDescending(false, true).HasDatabaseName("IX_BudgetTransfers_Destination_Created");
        });

        modelBuilder.Entity<BudgetBalanceEntity>(entity =>
        {
            entity.HasNoKey().ToView("vw_BudgetBalances", "dbo");
            entity.Property(x => x.DepartmentName).HasMaxLength(150);
            entity.Property(x => x.CurrentAllocation).HasPrecision(38, 2);
            entity.Property(x => x.ActualAmount).HasPrecision(38, 2);
            entity.Property(x => x.CommittedAmount).HasPrecision(38, 2);
            entity.Property(x => x.PendingAmount).HasPrecision(38, 2);
            entity.Property(x => x.AvailableAmount).HasPrecision(38, 2);
        });
    }
}

