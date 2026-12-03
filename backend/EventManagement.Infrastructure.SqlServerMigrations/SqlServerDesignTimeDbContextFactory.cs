using EventManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventManagement.Infrastructure.SqlServerMigrations;

public sealed class SqlServerDesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__SqlServerConnection");
        var migrationsAssembly = typeof(SqlServerDesignTimeDbContextFactory).Assembly.GetName().Name!;

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connectionString, sqlServer => sqlServer.MigrationsAssembly(migrationsAssembly))
            .Options;

        return new ApplicationDbContext(options);
    }
}
