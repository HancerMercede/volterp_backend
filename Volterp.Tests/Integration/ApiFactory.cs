using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volterp.Api;
using Volterp.Infrastructure.Data;

namespace Volterp.Tests.Integration;

public sealed class ApiFactory : WebApplicationFactory<ApiAssemblyMarker>
{
    // The host of the tests reads its secrets from the environment, the same
    // way the instance does: the suite brings its own values and never touches
    // the ones of the machine.
    private static readonly (string Name, string Value)[] TestSecrets =
    [
        ("Jwt__Key", "signing-key-of-the-test-suite-with-more-than-32-characters"),
        ("ConnectionStrings__DefaultConnection", "Host=localhost;Database=volterp;Username=volterp;Password=tests;Port=5432"),
        ("Encryption__MasterKey", "Vm9sdGVycERldk1hc3RlcktleV8yMDI2XzMyYnl0ZXM=")
    ];

    private readonly SqliteConnection _connection;
    private readonly Action<IServiceCollection>? _configureServices;

    public ApiFactory()
    {
        foreach (var (name, value) in TestSecrets)
            Environment.SetEnvironmentVariable(name, value);

        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    internal ApiFactory(Action<IServiceCollection> configureServices) : this()
    {
        _configureServices = configureServices;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<VolterpDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<VolterpDbContext>();
            services.RemoveAll<IDbContextOptionsConfiguration<VolterpDbContext>>();

            services.AddDbContext<VolterpDbContext>(options =>
                options.UseSqlite(_connection)
                       .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)));

            // The suite brings its own controller: it is the only way to reach
            // the branch of the middleware where an unhandled exception leaves
            // the API (the 5xx of the error envelope).
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly);

            _configureServices?.Invoke(services);
        });
    }

    public void EnsureSchemaCreated()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VolterpDbContext>();
        db.Database.EnsureCreated();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}