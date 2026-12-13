using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OmniPOS.Api.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<OmniPosDbContext>
{
    public OmniPosDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=omnipos;Username=omnipos;Password=omnipos_dev_password";

        var optionsBuilder = new DbContextOptionsBuilder<OmniPosDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new OmniPosDbContext(optionsBuilder.Options);
    }
}
