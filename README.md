# MinistryLab Workshop — Day 4

Private trainer workspace for the bilingual budget and expenditure application. The role selector is a simulation for fictional data. Keep the app on localhost. No user authentication or cloud deployment is configured.

## Run locally

Open MinistryLab.Day4.slnx in Visual Studio 2026 with the ASP.NET workload and .NET 10 SDK. Press F5 to launch http://localhost:5489. Choose Employee, Approver or Finance Officer. Switch roles in the sidebar and languages in the header.

The trainer machine already has the Day 4 database and local settings. Changes persist across restarts.

## Fresh checkout on another machine

1. Create an empty MinistryLab_Day4_DB on the local default SQL Server instance. Run Workshop/Database/CreateMinistryLabBudget.sql once in SSMS against that empty database. It creates the schema and initial fictional examples. It does not reproduce subsequent classroom transactions. Skip this step if the database has already been restored.
2. In Workshop/appsettings.Development.json, set ConnectionStrings:MinistryLabBudget to a local SQL Server connection string using localhost, the Day 4 database and Windows integrated security. Configure encryption for your local certificate. This file is ignored by Git. Never commit credentials, machine settings or database backups.
3. Start the application and open /api/departments and /api/budgets?fiscalYear=2026 in the same browser to inspect the JSON responses.

## Project map

- Components and Localization contain the Blazor Interactive Server interface and English/Arabic text.
- Models contains the data passed between the UI and ledger.
- Data/BudgetDbContext.cs and BudgetEntities.cs map the SQL tables and balance view using EF Core.
- Services/EfCoreLedger.cs handles requests, decisions, payments and transfers. Program.cs selects it through ILedger. The earlier in-memory implementation remains available for comparison.
- Services/BudgetApi.cs defines the read-only department and budget endpoints. Services/SummaryExport.cs produces the CSV report.
- Database contains the initial schema and seed script. The conceptual diagram is in Workshop/database-design-concept.svg.
