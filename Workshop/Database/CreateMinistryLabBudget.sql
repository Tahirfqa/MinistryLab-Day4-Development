/*
	MinistryLab budget and expenditure database
	Creates and populates the proposed schema in the existing database below.

	This script does not create, alter, or delete any database. It expects the target
	database to exist and not already contain these tables. Seeded users and their
	fictional identity subjects are historical workshop records, not sign-in accounts.
	ASP.NET Core Identity adds its own tables through the application migration and
	leaves these existing financial and audit records unchanged.
*/

IF DB_ID(N'MinistryLab_Day4_DB') IS NULL
BEGIN
	THROW 51000, 'Required database MinistryLab_Day4_DB does not exist. No database was created.', 1;
END;
GO

USE [MinistryLab_Day4_DB];
GO

IF OBJECT_ID(N'dbo.Departments', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.Roles', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.UserRoleAssignments', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.RequestCategories', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.Budgets', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.Requests', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.RequestHistory', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.Payments', N'U') IS NOT NULL
	OR OBJECT_ID(N'dbo.BudgetTransfers', N'U') IS NOT NULL
BEGIN
	THROW 51002, 'One or more proposed tables already exist in MinistryLab_Day4_DB. This create-and-seed script expects an empty schema and made no changes.', 1;
END;
GO

CREATE TABLE dbo.Departments
(
	DepartmentId int IDENTITY(1,1) NOT NULL,
	Code nvarchar(30) NOT NULL,
	Name nvarchar(150) NOT NULL,
	IsActive bit NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT (1),
	CONSTRAINT PK_Departments PRIMARY KEY CLUSTERED (DepartmentId),
	CONSTRAINT UQ_Departments_Code UNIQUE (Code)
);
GO

CREATE TABLE dbo.Users
(
	UserId int IDENTITY(1,1) NOT NULL,
	DisplayName nvarchar(150) NOT NULL,
	Email nvarchar(320) NULL,
	IdentitySubject nvarchar(200) NOT NULL,
	IsActive bit NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
	CreatedAtUtc datetimeoffset(0) NOT NULL
		CONSTRAINT DF_Users_CreatedAtUtc DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
	CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
	CONSTRAINT UQ_Users_IdentitySubject UNIQUE (IdentitySubject)
);
GO

CREATE UNIQUE INDEX UX_Users_Email
	ON dbo.Users (Email)
	WHERE Email IS NOT NULL;
GO

CREATE TABLE dbo.Roles
(
	RoleId int IDENTITY(1,1) NOT NULL,
	Name nvarchar(50) NOT NULL,
	CONSTRAINT PK_Roles PRIMARY KEY CLUSTERED (RoleId),
	CONSTRAINT UQ_Roles_Name UNIQUE (Name)
);
GO

CREATE TABLE dbo.UserRoleAssignments
(
	AssignmentId int IDENTITY(1,1) NOT NULL,
	UserId int NOT NULL,
	RoleId int NOT NULL,
	DepartmentId int NULL,
	CONSTRAINT PK_UserRoleAssignments PRIMARY KEY CLUSTERED (AssignmentId),
	CONSTRAINT FK_UserRoleAssignments_Users FOREIGN KEY (UserId)
		REFERENCES dbo.Users (UserId),
	CONSTRAINT FK_UserRoleAssignments_Roles FOREIGN KEY (RoleId)
		REFERENCES dbo.Roles (RoleId),
	CONSTRAINT FK_UserRoleAssignments_Departments FOREIGN KEY (DepartmentId)
		REFERENCES dbo.Departments (DepartmentId)
);
GO

CREATE UNIQUE INDEX UX_UserRoleAssignments_User_Role_Department
	ON dbo.UserRoleAssignments (UserId, RoleId, DepartmentId)
	WHERE DepartmentId IS NOT NULL;
GO

CREATE UNIQUE INDEX UX_UserRoleAssignments_User_Role_Global
	ON dbo.UserRoleAssignments (UserId, RoleId)
	WHERE DepartmentId IS NULL;
GO

CREATE INDEX IX_UserRoleAssignments_DepartmentId
	ON dbo.UserRoleAssignments (DepartmentId);
GO

CREATE TABLE dbo.RequestCategories
(
	CategoryId int IDENTITY(1,1) NOT NULL,
	Name nvarchar(80) NOT NULL,
	IsActive bit NOT NULL CONSTRAINT DF_RequestCategories_IsActive DEFAULT (1),
	CONSTRAINT PK_RequestCategories PRIMARY KEY CLUSTERED (CategoryId),
	CONSTRAINT UQ_RequestCategories_Name UNIQUE (Name)
);
GO

CREATE TABLE dbo.Budgets
(
	BudgetId int IDENTITY(1,1) NOT NULL,
	DepartmentId int NOT NULL,
	FiscalYear smallint NOT NULL,
	InitialAllocation decimal(19,2) NOT NULL,
	CreatedAtUtc datetimeoffset(0) NOT NULL
		CONSTRAINT DF_Budgets_CreatedAtUtc DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
	CONSTRAINT PK_Budgets PRIMARY KEY CLUSTERED (BudgetId),
	CONSTRAINT FK_Budgets_Departments FOREIGN KEY (DepartmentId)
		REFERENCES dbo.Departments (DepartmentId),
	CONSTRAINT UQ_Budgets_Department_FiscalYear UNIQUE (DepartmentId, FiscalYear),
	CONSTRAINT CK_Budgets_FiscalYear CHECK (FiscalYear BETWEEN 2000 AND 2200),
	CONSTRAINT CK_Budgets_InitialAllocation CHECK (InitialAllocation >= 0)
);
GO

CREATE TABLE dbo.Requests
(
	RequestId int IDENTITY(1,1) NOT NULL,
	BudgetId int NOT NULL,
	OwnerUserId int NOT NULL,
	CategoryId int NOT NULL,
	Title nvarchar(100) NOT NULL,
	Purpose nvarchar(1500) NOT NULL,
	Amount decimal(19,2) NOT NULL,
	SubmittedAtUtc datetimeoffset(0) NOT NULL
		CONSTRAINT DF_Requests_SubmittedAtUtc DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
	Status nvarchar(20) NOT NULL CONSTRAINT DF_Requests_Status DEFAULT (N'Pending'),
	RowVersion rowversion NOT NULL,
	CONSTRAINT PK_Requests PRIMARY KEY CLUSTERED (RequestId),
	CONSTRAINT FK_Requests_Budgets FOREIGN KEY (BudgetId)
		REFERENCES dbo.Budgets (BudgetId),
	CONSTRAINT FK_Requests_Users FOREIGN KEY (OwnerUserId)
		REFERENCES dbo.Users (UserId),
	CONSTRAINT FK_Requests_RequestCategories FOREIGN KEY (CategoryId)
		REFERENCES dbo.RequestCategories (CategoryId),
	CONSTRAINT UQ_Requests_Budget_Request UNIQUE (BudgetId, RequestId),
	CONSTRAINT CK_Requests_Amount CHECK (Amount > 0),
	CONSTRAINT CK_Requests_Status CHECK (Status IN (N'Pending', N'Approved', N'Rejected'))
);
GO

CREATE INDEX IX_Requests_Budget_Status_Submitted
	ON dbo.Requests (BudgetId, Status, SubmittedAtUtc DESC)
	INCLUDE (OwnerUserId, CategoryId, Title, Amount);
GO

CREATE INDEX IX_Requests_Owner_Submitted
	ON dbo.Requests (OwnerUserId, SubmittedAtUtc DESC);
GO

CREATE TABLE dbo.RequestHistory
(
	HistoryId bigint IDENTITY(1,1) NOT NULL,
	RequestId int NOT NULL,
	ActorUserId int NOT NULL,
	EventType nvarchar(20) NOT NULL,
	OccurredAtUtc datetimeoffset(0) NOT NULL
		CONSTRAINT DF_RequestHistory_OccurredAtUtc DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
	Comment nvarchar(600) NOT NULL CONSTRAINT DF_RequestHistory_Comment DEFAULT (N''),
	CONSTRAINT PK_RequestHistory PRIMARY KEY CLUSTERED (HistoryId),
	CONSTRAINT FK_RequestHistory_Requests FOREIGN KEY (RequestId)
		REFERENCES dbo.Requests (RequestId),
	CONSTRAINT FK_RequestHistory_Users FOREIGN KEY (ActorUserId)
		REFERENCES dbo.Users (UserId),
	CONSTRAINT CK_RequestHistory_EventType CHECK
		(EventType IN (N'Submitted', N'Approved', N'Rejected', N'Paid'))
);
GO

CREATE INDEX IX_RequestHistory_Request_Occurred
	ON dbo.RequestHistory (RequestId, OccurredAtUtc, HistoryId);
GO

CREATE TABLE dbo.Payments
(
	PaymentId bigint IDENTITY(1,1) NOT NULL,
	BudgetId int NOT NULL,
	RequestId int NULL,
	RecordedByUserId int NULL,
	PaymentDate date NOT NULL,
	RecordedAtUtc datetimeoffset(0) NOT NULL
		CONSTRAINT DF_Payments_RecordedAtUtc DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
	Description nvarchar(200) NOT NULL,
	Amount decimal(19,2) NOT NULL,
	CONSTRAINT PK_Payments PRIMARY KEY CLUSTERED (PaymentId),
	CONSTRAINT FK_Payments_Budgets FOREIGN KEY (BudgetId)
		REFERENCES dbo.Budgets (BudgetId),
	CONSTRAINT FK_Payments_Requests_Budget FOREIGN KEY (BudgetId, RequestId)
		REFERENCES dbo.Requests (BudgetId, RequestId),
	CONSTRAINT FK_Payments_RecordedBy FOREIGN KEY (RecordedByUserId)
		REFERENCES dbo.Users (UserId),
	CONSTRAINT CK_Payments_Amount CHECK (Amount > 0)
);
GO

CREATE UNIQUE INDEX UX_Payments_Request
	ON dbo.Payments (RequestId)
	WHERE RequestId IS NOT NULL;
GO

CREATE INDEX IX_Payments_Budget_PaymentDate
	ON dbo.Payments (BudgetId, PaymentDate DESC)
	INCLUDE (RequestId, Description, Amount);
GO

CREATE TABLE dbo.BudgetTransfers
(
	TransferId bigint IDENTITY(1,1) NOT NULL,
	SourceBudgetId int NOT NULL,
	DestinationBudgetId int NOT NULL,
	Amount decimal(19,2) NOT NULL,
	Reason nvarchar(600) NOT NULL,
	CreatedByUserId int NOT NULL,
	CreatedAtUtc datetimeoffset(0) NOT NULL
		CONSTRAINT DF_BudgetTransfers_CreatedAtUtc DEFAULT (TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')),
	CONSTRAINT PK_BudgetTransfers PRIMARY KEY CLUSTERED (TransferId),
	CONSTRAINT FK_BudgetTransfers_SourceBudget FOREIGN KEY (SourceBudgetId)
		REFERENCES dbo.Budgets (BudgetId),
	CONSTRAINT FK_BudgetTransfers_DestinationBudget FOREIGN KEY (DestinationBudgetId)
		REFERENCES dbo.Budgets (BudgetId),
	CONSTRAINT FK_BudgetTransfers_CreatedBy FOREIGN KEY (CreatedByUserId)
		REFERENCES dbo.Users (UserId),
	CONSTRAINT CK_BudgetTransfers_DifferentBudgets CHECK (SourceBudgetId <> DestinationBudgetId),
	CONSTRAINT CK_BudgetTransfers_Amount CHECK (Amount > 0),
	CONSTRAINT CK_BudgetTransfers_Reason CHECK (LEN(LTRIM(RTRIM(Reason))) BETWEEN 1 AND 600)
);
GO

CREATE INDEX IX_BudgetTransfers_Source_Created
	ON dbo.BudgetTransfers (SourceBudgetId, CreatedAtUtc DESC);
GO

CREATE INDEX IX_BudgetTransfers_Destination_Created
	ON dbo.BudgetTransfers (DestinationBudgetId, CreatedAtUtc DESC);
GO

/*
	A transfer must connect budgets in the same fiscal year but different departments.
	This cross-row rule cannot be expressed as a CHECK constraint, so validate it here.
	Available-funds validation still belongs in the application transaction that creates
	the transfer, using appropriate locks/isolation to prevent concurrent overspending.
*/
CREATE OR ALTER TRIGGER dbo.TR_BudgetTransfers_ValidateBudgets
ON dbo.BudgetTransfers
AFTER INSERT, UPDATE
AS
BEGIN
	SET NOCOUNT ON;

	IF EXISTS
	(
		SELECT 1
		FROM inserted AS i
		INNER JOIN dbo.Budgets AS sourceBudget
			ON sourceBudget.BudgetId = i.SourceBudgetId
		INNER JOIN dbo.Budgets AS destinationBudget
			ON destinationBudget.BudgetId = i.DestinationBudgetId
		WHERE sourceBudget.FiscalYear <> destinationBudget.FiscalYear
		   OR sourceBudget.DepartmentId = destinationBudget.DepartmentId
	)
	BEGIN
		THROW 51001, 'A transfer must connect different departments in the same fiscal year.', 1;
	END;
END;
GO

/*
	Derived balances: transfers adjust allocation; payments are actuals;
	approved but unpaid requests are commitments; pending requests are reported separately.
*/
CREATE OR ALTER VIEW dbo.vw_BudgetBalances
AS
WITH TransferMovements AS
(
	SELECT SourceBudgetId AS BudgetId, -Amount AS Amount
	FROM dbo.BudgetTransfers
	UNION ALL
	SELECT DestinationBudgetId AS BudgetId, Amount
	FROM dbo.BudgetTransfers
), TransferTotals AS
(
	SELECT BudgetId, SUM(Amount) AS NetTransfers
	FROM TransferMovements
	GROUP BY BudgetId
), PaymentTotals AS
(
	SELECT BudgetId, SUM(Amount) AS ActualAmount
	FROM dbo.Payments
	GROUP BY BudgetId
), RequestTotals AS
(
	SELECT
		r.BudgetId,
		SUM(CASE WHEN r.Status = N'Approved' AND p.PaymentId IS NULL THEN r.Amount ELSE CONVERT(decimal(19,2), 0) END) AS CommittedAmount,
		SUM(CASE WHEN r.Status = N'Pending' THEN r.Amount ELSE CONVERT(decimal(19,2), 0) END) AS PendingAmount
	FROM dbo.Requests AS r
	LEFT JOIN dbo.Payments AS p
		ON p.RequestId = r.RequestId
	GROUP BY r.BudgetId
), BudgetTotals AS
(
	SELECT
		b.BudgetId,
		d.DepartmentId,
		d.Name AS DepartmentName,
		b.FiscalYear,
		b.InitialAllocation + COALESCE(tt.NetTransfers, CONVERT(decimal(38,2), 0)) AS CurrentAllocation,
		COALESCE(pt.ActualAmount, CONVERT(decimal(38,2), 0)) AS ActualAmount,
		COALESCE(rt.CommittedAmount, CONVERT(decimal(38,2), 0)) AS CommittedAmount,
		COALESCE(rt.PendingAmount, CONVERT(decimal(38,2), 0)) AS PendingAmount
	FROM dbo.Budgets AS b
	INNER JOIN dbo.Departments AS d
		ON d.DepartmentId = b.DepartmentId
	LEFT JOIN TransferTotals AS tt
		ON tt.BudgetId = b.BudgetId
	LEFT JOIN PaymentTotals AS pt
		ON pt.BudgetId = b.BudgetId
	LEFT JOIN RequestTotals AS rt
		ON rt.BudgetId = b.BudgetId
)
SELECT
	BudgetId,
	DepartmentId,
	DepartmentName,
	FiscalYear,
	CurrentAllocation,
	ActualAmount,
	CommittedAmount,
	PendingAmount,
	CurrentAllocation - ActualAmount - CommittedAmount AS AvailableAmount
FROM BudgetTotals;
GO

/* Seed reference data and a fictional workshop dataset. */
SET XACT_ABORT ON;
BEGIN TRY
	BEGIN TRANSACTION;

	SET IDENTITY_INSERT dbo.Departments ON;
	INSERT dbo.Departments (DepartmentId, Code, Name, IsActive)
	VALUES
		(1, N'TRAIN', N'Training Services', 1),
		(2, N'FIN', N'Finance', 1),
		(3, N'IT', N'Information Technology', 1),
		(4, N'HR', N'Human Resources', 1),
		(5, N'ADMIN', N'Administration', 1),
		(6, N'SUPPORT', N'Support Services', 1);
	SET IDENTITY_INSERT dbo.Departments OFF;

	SET IDENTITY_INSERT dbo.Roles ON;
	INSERT dbo.Roles (RoleId, Name)
	VALUES (1, N'Employee'), (2, N'Approver'), (3, N'Finance');
	SET IDENTITY_INSERT dbo.Roles OFF;

	SET IDENTITY_INSERT dbo.RequestCategories ON;
	INSERT dbo.RequestCategories (CategoryId, Name, IsActive)
	VALUES
		(1, N'Equipment', 1),
		(2, N'Learning', 1),
		(3, N'Operations', 1),
		(4, N'Software', 1),
		(5, N'Facilities', 1);
	SET IDENTITY_INSERT dbo.RequestCategories OFF;

	SET IDENTITY_INSERT dbo.Users ON;
	INSERT dbo.Users (UserId, DisplayName, Email, IdentitySubject, IsActive)
	VALUES
		(1, N'Maya Nouri', N'maya.nouri@ministrylab.example.invalid', N'demo:maya-nouri', 1),
		(2, N'Nadia Saleh', N'nadia.saleh@ministrylab.example.invalid', N'demo:nadia-saleh', 1),
		(3, N'Omar Hadi', N'omar.hadi@ministrylab.example.invalid', N'demo:omar-hadi', 1),
		(4, N'Zara Karim', N'zara.karim@ministrylab.example.invalid', N'demo:zara-karim', 1),
		(5, N'Rami Faris', N'rami.faris@ministrylab.example.invalid', N'demo:rami-faris', 1),
		(6, N'Lina Noor', N'lina.noor@ministrylab.example.invalid', N'demo:lina-noor', 1),
		(7, N'Sami Mansour', N'sami.mansour@ministrylab.example.invalid', N'demo:sami-mansour', 1),
		(8, N'Ali Zaki', N'ali.zaki@ministrylab.example.invalid', N'demo:ali-zaki', 1),
		(9, N'Rana Amer', N'rana.amer@ministrylab.example.invalid', N'demo:rana-amer', 1),
		(10, N'Adam Hamad', N'adam.hamad@ministrylab.example.invalid', N'demo:adam-hamad', 1),
		(11, N'Marwa Salim', N'marwa.salim@ministrylab.example.invalid', N'demo:marwa-salim', 1),
		(12, N'Tariq Bashir', N'tariq.bashir@ministrylab.example.invalid', N'demo:tariq-bashir', 1),
		(13, N'Leila Rahim', N'leila.rahim@ministrylab.example.invalid', N'demo:leila-rahim', 1),
		(14, N'Dana Safi', N'dana.safi@ministrylab.example.invalid', N'demo:dana-safi', 1);
	SET IDENTITY_INSERT dbo.Users OFF;

	INSERT dbo.UserRoleAssignments (UserId, RoleId, DepartmentId)
	VALUES
		(1, 1, 1), (2, 1, 2), (3, 1, 3), (4, 1, 4), (5, 1, 5), (6, 1, 6),
		(14, 1, 1),
		(7, 2, 1), (8, 2, 2), (9, 2, 3), (10, 2, 4), (11, 2, 5), (12, 2, 6),
		(13, 3, NULL);

	CREATE TABLE #BudgetSeed
	(
		BudgetId int NOT NULL PRIMARY KEY,
		DepartmentId int NOT NULL,
		FiscalYear smallint NOT NULL,
		InitialAllocation decimal(19,2) NOT NULL,
		SpendingRate decimal(5,4) NOT NULL,
		EmployeeUserId int NOT NULL,
		ManagerUserId int NOT NULL
	);

	INSERT #BudgetSeed (BudgetId, DepartmentId, FiscalYear, InitialAllocation, SpendingRate, EmployeeUserId, ManagerUserId)
	VALUES
		(1, 1, 2026, 100000.00, 0.6500, 1, 7),
		(2, 1, 2025, 80000.00, 0.6500, 1, 7),
		(3, 2, 2026, 280000.00, 0.4200, 2, 8),
		(4, 2, 2025, 260000.00, 0.4200, 2, 8),
		(5, 3, 2026, 460000.00, 0.5800, 3, 9),
		(6, 3, 2025, 440000.00, 0.5800, 3, 9),
		(7, 4, 2026, 180000.00, 0.3700, 4, 10),
		(8, 4, 2025, 160000.00, 0.3700, 4, 10),
		(9, 5, 2026, 220000.00, 0.7100, 5, 11),
		(10, 5, 2025, 200000.00, 0.7100, 5, 11),
		(11, 6, 2026, 160000.00, 0.4900, 6, 12),
		(12, 6, 2025, 140000.00, 0.4900, 6, 12);

	SET IDENTITY_INSERT dbo.Budgets ON;
	INSERT dbo.Budgets (BudgetId, DepartmentId, FiscalYear, InitialAllocation)
	SELECT BudgetId, DepartmentId, FiscalYear, InitialAllocation
	FROM #BudgetSeed;
	SET IDENTITY_INSERT dbo.Budgets OFF;

	SET IDENTITY_INSERT dbo.Requests ON;
	INSERT dbo.Requests
		(RequestId, BudgetId, OwnerUserId, CategoryId, Title, Purpose, Amount, SubmittedAtUtc, Status)
	SELECT
		((b.BudgetId - 1) * 5) + r.RequestNumber,
		b.BudgetId,
		CASE WHEN r.RequestNumber = 5 AND b.DepartmentId = 1 THEN 14 ELSE b.EmployeeUserId END,
		r.CategoryId,
		r.Title,
		N'Provide ' + LOWER(r.Title) + N' for the ' + d.Name + N' team to deliver its quarterly service plan.',
		r.Amount,
		DATETIMEOFFSETFROMPARTS
		(
			b.FiscalYear, 11, r.SubmissionDay, 5 + b.DepartmentId, 15, 0, 0, 0, 0, 0
		),
		r.Status
	FROM #BudgetSeed AS b
	INNER JOIN dbo.Departments AS d ON d.DepartmentId = b.DepartmentId
	CROSS APPLY
	(
		VALUES
			(1, 2, N'Team learning licenses', CONVERT(decimal(19,2), b.InitialAllocation * 0.03), 4, N'Approved'),
			(2, 1, N'Meeting room display', CONVERT(decimal(19,2), b.InitialAllocation * 0.02), 12, N'Approved'),
			(3, 5, N'Off-site planning day', CONVERT(decimal(19,2), 7200), 17, N'Rejected'),
			(4, 2, N'Accessibility workshop', CONVERT(decimal(19,2), 4500 + (b.DepartmentId - 1) * 230), 23, N'Pending'),
			(5, 1, N'Portable projectors', CONVERT(decimal(19,2), 8100 + (b.DepartmentId - 1) * 410), 26, N'Pending')
	) AS r(RequestNumber, CategoryId, Title, Amount, SubmissionDay, Status);
	SET IDENTITY_INSERT dbo.Requests OFF;

	INSERT dbo.RequestHistory (RequestId, ActorUserId, EventType, OccurredAtUtc, Comment)
	SELECT RequestId, OwnerUserId, N'Submitted', SubmittedAtUtc, N''
	FROM dbo.Requests;

	INSERT dbo.RequestHistory (RequestId, ActorUserId, EventType, OccurredAtUtc, Comment)
	SELECT
		r.RequestId,
		b.ManagerUserId,
		r.Status,
		DATEADD(day, 1, r.SubmittedAtUtc),
		CASE ((r.RequestId - 1) % 5) + 1
			WHEN 1 THEN N'Included in the annual learning plan.'
			WHEN 2 THEN N'Replacement equipment approved.'
			WHEN 3 THEN N'Please use the available internal meeting rooms.'
		END
	FROM dbo.Requests AS r
	INNER JOIN #BudgetSeed AS b ON b.BudgetId = r.BudgetId
	WHERE r.Status IN (N'Approved', N'Rejected');

	;WITH PaymentItems AS
	(
		SELECT * FROM (VALUES
			(1, N'Equipment rental', 2, 2),
			(2, N'Annual service plan', 4, 3),
			(3, N'Workshop logistics', 6, 4),
			(4, N'Office supplies', 8, 5),
			(5, N'Software renewal', 10, 6)
		) AS item(PaymentNumber, Description, MonthNumber, Weight)
	), RoundedPayments AS
	(
		SELECT
			b.BudgetId,
			b.DepartmentId,
			b.FiscalYear,
			b.InitialAllocation,
			b.SpendingRate,
			item.PaymentNumber,
			item.Description,
			item.MonthNumber,
			ROUND(b.InitialAllocation * b.SpendingRate * item.Weight / 20.0, 2) AS RoundedAmount
		FROM #BudgetSeed AS b
		CROSS JOIN PaymentItems AS item
	), AdjustedPayments AS
	(
		SELECT
			BudgetId,
			DepartmentId,
			FiscalYear,
			PaymentNumber,
			Description,
			MonthNumber,
			CASE WHEN PaymentNumber = 5
				THEN InitialAllocation * SpendingRate - SUM(CASE WHEN PaymentNumber < 5 THEN RoundedAmount ELSE 0 END)
					OVER (PARTITION BY BudgetId)
				ELSE RoundedAmount
			END AS Amount
		FROM RoundedPayments
	)
	INSERT dbo.Payments (BudgetId, RequestId, RecordedByUserId, PaymentDate, Description, Amount)
	SELECT
		BudgetId,
		NULL,
		NULL,
		DATEFROMPARTS(FiscalYear, MonthNumber, 22 - DepartmentId),
		Description,
		Amount
	FROM AdjustedPayments;

	/* One illustrative completed transfer ensures the transfer ledger has sample data. */
	INSERT dbo.BudgetTransfers
		(SourceBudgetId, DestinationBudgetId, Amount, Reason, CreatedByUserId, CreatedAtUtc)
	VALUES
		(11, 1, 5000.00, N'Reallocate funds to support the training programme.', 13,
		 TODATETIMEOFFSET(CONVERT(datetime2(0), '2026-01-15T09:00:00'), '+00:00'));

	DROP TABLE #BudgetSeed;

	COMMIT TRANSACTION;
END TRY
BEGIN CATCH
	IF XACT_STATE() <> 0
		ROLLBACK TRANSACTION;
	THROW;
END CATCH;
GO
