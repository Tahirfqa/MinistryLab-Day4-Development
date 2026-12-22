# ASP.NET Core Identity and departmental access

## Initial administrator

The application bootstraps the initial administrator from the existing .NET user-secrets entries `Admin:username` and `Admin:password`. Keep those values in the user-secrets store (or the deployment secret provider); do not add them to source control, application settings, logs, or command-line arguments. The configured username is not printed by the application, and the password is stored as an ASP.NET Identity hash. The administrator is created once and receives the Identity `Administrator` role; the application does not reset an existing password during startup. The configured bootstrap password is used as supplied; passwords entered for other newly created accounts must meet the configured 12-character complexity policy.

## Database changes

At startup, `IdentityBootstrap` runs the additive `ApplicationIdentityDbContext` migration. It creates the standard `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, claims, login, and token tables, plus the EF migration history. It does not migrate, replace, or delete the existing budget schema or its records.

The existing `dbo.Users`, `dbo.Roles`, and `dbo.UserRoleAssignments` tables remain the business profile and departmental authorization source. Each admin-provisioned account adds a `dbo.Users` row whose `IdentitySubject` matches its `AspNetUsers.Id`, plus a role/department assignment. Existing seed users and their financial request history remain unchanged and are not usable as login accounts.

## Roles and scope

- Administrators manage users but do not automatically receive financial access.
- Employees and Approvers receive a department-scoped assignment; their accessible budget and request data is restricted to that department.
- Finance Officers use the existing `Finance` role and a global assignment, which enables cross-department financial functions.
- Login and logout use Identity cookies; failed logins are locked out after repeated attempts. New user passwords follow the configured Identity password policy.

The admin user manager is available at `/admin/users` after signing in with the configured initial administrator. It creates an Identity account and its business profile together and does not display or log submitted passwords.
