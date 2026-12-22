# ASP.NET Core Identity and departmental access

## Initial administrator

In Development, the application bootstraps the initial administrator from the existing .NET user-secrets entries `Admin:username` and `Admin:password`. Keep those values in the user-secrets store; do not add them to source control, application settings, logs, or command-line arguments. The configured username is not printed, and the password is stored as an ASP.NET Identity hash. The administrator is created once and an existing account's password is not reset at startup. Passwords entered for other newly created accounts must meet the configured 12-character complexity policy.

Non-development environments do not read administrator secrets, create an administrator, or reset accounts. The existing Identity administrator account and its `Administrator` role must already be present in the deployed database.

## Database changes

In Development, `IdentityBootstrap` applies the additive `ApplicationIdentityDbContext` migration. In non-development environments it never runs EF migrations; the Identity schema must already be migrated before deployment. Startup ensures the application roles exist, so the application database principal needs permission to read and insert/update role rows, but it does not need schema-alteration rights from application startup. Neither path replaces or deletes the existing budget schema or its records.

The existing `dbo.Users`, `dbo.Roles`, and `dbo.UserRoleAssignments` tables remain the business profile and departmental authorization source. Each admin-provisioned account adds a `dbo.Users` row whose `IdentitySubject` matches its `AspNetUsers.Id`, plus a role/department assignment. Existing seed users and their financial request history remain unchanged and are not usable as login accounts.

## Roles and scope

- Administrators manage users but do not automatically receive financial access.
- Employees and Approvers receive a department-scoped assignment; their accessible budget and request data is restricted to that department.
- Finance Officers use the existing `Finance` role and a global assignment, which enables cross-department financial functions.
- Login and logout use Identity cookies; failed logins are locked out after repeated attempts. New user passwords follow the configured Identity password policy.

The admin user manager is available at `/admin/users` after signing in with the existing administrator. It creates an Identity account and its business profile together and does not display or log submitted passwords.

## Azure App Service with Managed Identity

For a non-development deployment, configure the App Service setting `ConnectionStrings__MinistryLabBudget` using the connection string name's environment-variable form. Use the existing database and a connection string with this shape (replace placeholders with the actual server and database names; this example contains no credentials):

```text
Server=tcp:<sql-server>.database.windows.net,1433;Initial Catalog=MinistryLab_Day4_DB;Encrypt=True;TrustServerCertificate=False;Authentication=Active Directory Managed Identity
```

Enable a system-assigned or user-assigned managed identity for the App Service, create the corresponding database user in the existing SQL database, and grant the least-privilege data permissions required by the app. For a user-assigned identity, configure its client ID using the SqlClient-supported connection-string option. No administrator bootstrap secrets are needed in App Service. The app requires the pre-migrated Identity schema and existing administrator account; it performs no production migration. `AllowedHosts` is no longer restricted to `localhost`; set it to the intended host names through deployment configuration when applying host filtering.
