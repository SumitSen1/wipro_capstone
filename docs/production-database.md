# Production database readiness

## Provider and migration layout

The API targets .NET 10 and EF Core 10. SQLite remains the default provider in Development and its existing migration history remains in `EventManagement.Infrastructure/Migrations`. Azure SQL Database uses the EF Core SQL Server provider and the separate `EventManagement.Infrastructure.SqlServerMigrations` assembly.

The SQL Server migration set starts with a fresh baseline generated from the current EF model. It does not convert or apply the SQLite migration history. Review every generated migration and SQL script before deployment; do not use the SQLite migrations for Azure SQL.

Generate and review the SQL Server migration script from `backend/`:

```bash
dotnet ef migrations script --idempotent \
  --project EventManagement.Infrastructure.SqlServerMigrations/EventManagement.Infrastructure.SqlServerMigrations.csproj \
  --startup-project EventManagement.Infrastructure.SqlServerMigrations/EventManagement.Infrastructure.SqlServerMigrations.csproj \
  --context EventManagement.Infrastructure.Data.ApplicationDbContext \
  --output /secure/deployment-path/eventmanagement-sqlserver.sql
```

Apply the reviewed script to a newly provisioned SQL Server/Azure SQL database through an approved deployment process. Do not start the production API against a database with pending migrations. Production startup migration is disabled by default; `Database__ApplyMigrationsOnStartup=true` explicitly opts in to applying migrations at startup. Development retains automatic migrations.

The generated SQL Server baseline has been scaffolded and its idempotent SQL script generated locally. It has **not** been executed against SQL Server or Azure SQL.

## Configuration and connection security

Set these values in Azure App Service application settings, Key Vault references, or the deployment environment. Do not put credentials in `appsettings.json`, source control, command-line arguments, logs, or chat.

| Setting | Required value |
| --- | --- |
| `DatabaseProvider` | `SqlServer` |
| `ConnectionStrings__SqlServerConnection` | The SQL Server connection string, stored as a secret |
| `Database__ApplyMigrationsOnStartup` | Omit or set to `false` for production deployments using reviewed SQL scripts |
| `AllowedHosts` | Explicit production host names; wildcard is rejected outside Development |
| `Jwt__Key` | A newly generated signing key of at least 32 UTF-8 bytes, stored as a secret |

Use TLS with certificate validation (`Encrypt=True;TrustServerCertificate=False`). Prefer a managed identity for the app when available, and grant the runtime identity only the database permissions required by the application. Keep schema creation/alter permissions in a separate deployment identity. If the startup migration opt-in is enabled, that identity must also be authorized to apply all pending migrations.

The hard-coded JWT signing key has been removed from the current tracked API settings. Git history can still contain the old value, so treat it as exposed and rotate it before production. Configure a newly generated replacement through `Jwt__Key` in a secret store; never reuse or copy the old value. Local development now also needs `Jwt__Key` supplied through local user-secrets or the process environment.

For network access, prefer a private endpoint and VNet integration. If a public endpoint is required, restrict the SQL firewall to the API's required outbound addresses and deny all other sources. Do not enable broad firewall access for convenience.

## Azure SQL backups and restore verification

Azure SQL Database performs automated full, differential, and transaction-log backups for point-in-time restore (PITR). Confirm the database's configured retention against the business RPO/RTO: short-term retention is 7 days by default, configurable up to 35 days (Basic tier up to 7 days). Configure long-term retention (weekly/monthly/yearly as required) for retention beyond PITR, up to 10 years. See Microsoft's [automated backup overview](https://learn.microsoft.com/en-us/azure/azure-sql/database/automated-backups-overview?view=azuresql) and [long-term retention overview](https://learn.microsoft.com/en-us/azure/azure-sql/database/long-term-retention-overview?view=azuresql). These are service capabilities, not settings verified or provisioned by this repository.

Before production, record the approved retention and backup redundancy policy in Azure and assign an owner to review it. Verify recovery periodically using a restored copy:

1. Select a recovery point within the configured PITR window, or select the required long-term backup.
2. Restore to a **new, isolated database name**; never overwrite the live database for a drill.
3. Restrict restored-database network access and credentials because restored data can contain production information.
4. Verify connectivity, expected schema and `__EFMigrationsHistory`, representative read-only business data, and database integrity using the organization's approved checks.
5. Record restore completion time and the recovered point, compare them with the agreed RTO/RPO, and document any gaps.
6. Retain or remove the temporary restore only through the organization's approved change and data-retention process.

No Azure backup policy, PITR restore, or restore drill has been configured or tested as part of this work.

## SQL Server integration tests

The opt-in booking integration tests require a **disposable** SQL Server database named exactly `EventManagement_DisposableTests`. Provision it separately, then set `EVENT_MANAGEMENT_SQLSERVER_TEST_CONNECTION` in the test process to its connection string. Tests apply the SQL Server migrations and create/delete only their uniquely identified fixture rows; they never create or drop the database. Without this environment variable, the tests are skipped. Never point it at production or a database containing user data.
