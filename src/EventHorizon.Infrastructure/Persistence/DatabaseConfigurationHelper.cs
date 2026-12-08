using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EventHorizon.Infrastructure.Persistence;

public static class DatabaseConfigurationHelper
{
    public const string SqliteProvider = "Sqlite";
    public const string SqlServerProvider = "SqlServer";

    public static void ConfigureDbContext(
        DbContextOptionsBuilder options,
        IConfiguration? configuration = null)
    {
        var provider = Environment.GetEnvironmentVariable("EVENTHORIZON_DB_PROVIDER")
            ?? configuration?["Database:Provider"]
            ?? SqliteProvider;

        var rawConnectionString = Environment.GetEnvironmentVariable("EVENTHORIZON_CONNECTION_STRING")
            ?? configuration?.GetConnectionString("DefaultConnection");

        if (string.Equals(provider, SqlServerProvider, StringComparison.OrdinalIgnoreCase))
        {
            var sqlServerConnection = string.IsNullOrWhiteSpace(rawConnectionString)
                ? "Server=(localdb)\\mssqllocaldb;Database=EventHorizonDb;Trusted_Connection=True;TrustServerCertificate=True;"
                : rawConnectionString;

            options.UseSqlServer(sqlServerConnection, sql =>
                sql.MigrationsAssembly(typeof(EventHorizonDbContext).Assembly.FullName));
            return;
        }

        var sqliteConnection = ResolveSqliteConnectionString(
            string.IsNullOrWhiteSpace(rawConnectionString)
                ? "Data Source=data/eventhorizon.db"
                : rawConnectionString);

        options.UseSqlite(sqliteConnection, sqlite =>
                sqlite.MigrationsAssembly(typeof(EventHorizonDbContext).Assembly.FullName))
            .AddInterceptors(new SqliteWalConnectionInterceptor());
    }

    public static string ResolveSqliteConnectionString(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource))
            builder.DataSource = "data/eventhorizon.db";

        if (!string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase) &&
            !Path.IsPathRooted(builder.DataSource))
        {
            var baseRoot = FindSolutionRoot() ?? AppContext.BaseDirectory;
            builder.DataSource = Path.GetFullPath(Path.Combine(baseRoot, builder.DataSource));
        }

        var directory = Path.GetDirectoryName(builder.DataSource);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        if (builder.DefaultTimeout == 30)
            builder.DefaultTimeout = 30;

        return builder.ToString();
    }

    private static string? FindSolutionRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "EventHorizon.slnx")))
                    return dir.FullName;

                dir = dir.Parent;
            }
        }

        return null;
    }
}
