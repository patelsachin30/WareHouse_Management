using System.Data;
using Dapper;
using GrainStockPro.Api.Common;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GrainStockPro.Api.DBHelper;

/// <summary>
/// PostgreSQL + Dapper implementation of <see cref="IDbHelper"/>.
/// </summary>
public sealed class DbHelper : IDbHelper
{
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly int _defaultCommandTimeout;
    private readonly ILogger<DbHelper> _logger;

    public DbHelper(
        IDbConnectionFactory connectionFactory,
        IOptions<DatabaseSettings> dbSettings,
        ILogger<DbHelper> logger)
    {
        _connectionFactory = connectionFactory;
        _defaultCommandTimeout = dbSettings.Value.CommandTimeoutSeconds > 0
            ? dbSettings.Value.CommandTimeoutSeconds
            : 30;
        _logger = logger;
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(
        string sql,
        object? parameters = null,
        IDbTransaction? transaction = null,
        int? commandTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var timeout = commandTimeout ?? _defaultCommandTimeout;
        var command = new CommandDefinition(sql, parameters, transaction, timeout, cancellationToken: cancellationToken);

        if (transaction?.Connection is not null)
        {
            var rows = await transaction.Connection.QueryAsync<T>(command);
            return rows.AsList();
        }

        using var connection = _connectionFactory.CreateConnection();
        var result = await connection.QueryAsync<T>(command);
        return result.AsList();
    }

    public async Task<T?> QueryFirstOrDefaultAsync<T>(
        string sql,
        object? parameters = null,
        IDbTransaction? transaction = null,
        int? commandTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var timeout = commandTimeout ?? _defaultCommandTimeout;
        var command = new CommandDefinition(sql, parameters, transaction, timeout, cancellationToken: cancellationToken);

        if (transaction?.Connection is not null)
        {
            return await transaction.Connection.QueryFirstOrDefaultAsync<T>(command);
        }

        using var connection = _connectionFactory.CreateConnection();
        return await connection.QueryFirstOrDefaultAsync<T>(command);
    }

    public async Task<T?> ExecuteScalarAsync<T>(
        string sql,
        object? parameters = null,
        IDbTransaction? transaction = null,
        int? commandTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var timeout = commandTimeout ?? _defaultCommandTimeout;
        var command = new CommandDefinition(sql, parameters, transaction, timeout, cancellationToken: cancellationToken);

        if (transaction?.Connection is not null)
        {
            return await transaction.Connection.ExecuteScalarAsync<T>(command);
        }

        using var connection = _connectionFactory.CreateConnection();
        return await connection.ExecuteScalarAsync<T>(command);
    }

    public async Task<int> ExecuteAsync(
        string sql,
        object? parameters = null,
        IDbTransaction? transaction = null,
        int? commandTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var timeout = commandTimeout ?? _defaultCommandTimeout;
        var command = new CommandDefinition(sql, parameters, transaction, timeout, cancellationToken: cancellationToken);

        if (transaction?.Connection is not null)
        {
            return await transaction.Connection.ExecuteAsync(command);
        }

        using var connection = _connectionFactory.CreateConnection();
        return await connection.ExecuteAsync(command);
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<IDbConnection, IDbTransaction, Task<T>> action,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default)
    {
        await using var connection = (NpgsqlConnection)_connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(isolationLevel, cancellationToken);
        try
        {
            var result = await action(connection, transaction);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<(bool IsConnected, string? ServerVersion, string? ErrorMessage)> TestConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = (NpgsqlConnection)_connectionFactory.CreateConnection();
            await connection.OpenAsync(cancellationToken);

            var version = await connection.ExecuteScalarAsync<string>(
                new CommandDefinition("SELECT version();", commandTimeout: 5, cancellationToken: cancellationToken));

            return (true, version, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "PostgreSQL health check failed.");
            return (false, null, ex.Message);
        }
    }
}
