using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

namespace OmniPOS.Tests;

public sealed class ProductionConfigurationTests
{
    [Fact]
    public void ResolveConnectionString_WhenDatabaseUrlPresent_ConvertsToNpgsqlKeyValueFormat()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Port=5432;Database=omnipos;Username=omnipos;Password=dev"
            })
            .Build();

        var result = Program.ResolveConnectionString(
            config,
            "postgresql://postgres:p%40ss%3B123@roundhouse.proxy.rlwy.net:15432/railway");

        Assert.Contains("SSL Mode=Require", result, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Trust Server Certificate=true", result, StringComparison.OrdinalIgnoreCase);

        var parsed = new NpgsqlConnectionStringBuilder(result);
        Assert.Equal("roundhouse.proxy.rlwy.net", parsed.Host);
        Assert.Equal(15432, parsed.Port);
        Assert.Equal("railway", parsed.Database);
        Assert.Equal("postgres", parsed.Username);
        Assert.Equal("p@ss;123", parsed.Password);
        Assert.Equal(SslMode.Require, parsed.SslMode);
    }

    [Fact]
    public void ResolveConnectionString_WhenPostgresSchemeWithoutPort_DefaultsTo5432()
    {
        var config = new ConfigurationBuilder().Build();

        var result = Program.ResolveConnectionString(
            config,
            "postgres://appuser:secret@postgres.railway.internal/omnipos");

        var parsed = new NpgsqlConnectionStringBuilder(result);
        Assert.Equal("postgres.railway.internal", parsed.Host);
        Assert.Equal(5432, parsed.Port);
        Assert.Equal("omnipos", parsed.Database);
        Assert.Equal("appuser", parsed.Username);
        Assert.Equal("secret", parsed.Password);
    }

    [Fact]
    public void ResolveConnectionString_WhenDatabaseUrlMissing_UsesDefaultConnection()
    {
        var expected = "Host=localhost;Port=5432;Database=omnipos;Username=omnipos;Password=omnipos_dev_password";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = expected
            })
            .Build();

        var result = Program.ResolveConnectionString(config, null);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void ResolveAllowedOrigins_WhenFrontendUrlHasMultipleOrigins_SplitsTrimsAndNormalizes()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "http://localhost:5173"
            })
            .Build();

        var origins = Program.ResolveAllowedOrigins(
            config,
            " https://omnipos.up.railway.app/ , https://admin.omnipos.com , https://omnipos.up.railway.app ");

        Assert.Equal(["https://omnipos.up.railway.app", "https://admin.omnipos.com"], origins);
    }

    [Fact]
    public void ResolveAllowedOrigins_WhenFrontendUrlMissing_FallsBackToLocalhost()
    {
        var config = new ConfigurationBuilder().Build();

        var origins = Program.ResolveAllowedOrigins(config, null);

        Assert.Contains("http://localhost:5173", origins);
    }
}
