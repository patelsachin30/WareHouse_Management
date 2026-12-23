using System.Data;
using GrainStockPro.Api.Common;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GrainStockPro.Api.DBHelper;

/// <summary>
/// Creates Npgsql connections configured from application settings.
/// </summary>
public sealed class NpgsqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public NpgsqlConnectionFactory(
        IConfiguration configuration,
        IOptions<DatabaseSettings> dbSettings)
    {
        var rawConnectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is not configured.");

        var builder = new NpgsqlConnectionStringBuilder(rawConnectionString);

        if (dbSettings.Value.MaxPoolSize > 0)
        {
            builder.MaxPoolSize = dbSettings.Value.MaxPoolSize;
        }

        if (builder.Timeout <= 0)
        {
            builder.Timeout = 10;
        }

        _connectionString = builder.ConnectionString;
    }

    public IDbConnection CreateConnection() => new NpgsqlConnection(_connectionString);
}
