using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Sanitization.Api.HealthChecks;

/// <summary>
/// Health check for SQLite database connectivity and schema integrity.
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseHealthCheck> _logger;

    public DatabaseHealthCheck(IConfiguration configuration, ILogger<DatabaseHealthCheck> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string not found");
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            // Check if SensitiveWords table exists
            const string checkTableSql = @"
                SELECT COUNT(*) 
                FROM sqlite_master 
                WHERE type='table' AND name='SensitiveWords'";

            await using var command = connection.CreateCommand();
            command.CommandText = checkTableSql;

            var tableExists = (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L) > 0;

            if (!tableExists)
            {
                return HealthCheckResult.Unhealthy(
                    "Database schema is missing - SensitiveWords table not found",
                    data: new Dictionary<string, object>
                    {
                        ["database_path"] = GetDatabasePath(_connectionString),
                        ["table_exists"] = false
                    });
            }

            // Count records in SensitiveWords
            command.CommandText = "SELECT COUNT(*) FROM SensitiveWords";
            var recordCount = (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L);

            return HealthCheckResult.Healthy(
                "Database is healthy and accessible",
                data: new Dictionary<string, object>
                {
                    ["database_path"] = GetDatabasePath(_connectionString),
                    ["table_exists"] = true,
                    ["sensitive_words_count"] = recordCount,
                    ["connection_state"] = connection.State.ToString()
                });
        }
        catch (SqliteException ex)
        {
            _logger.LogError(ex, "Database health check failed");
            return HealthCheckResult.Unhealthy(
                $"Database connection failed: {ex.Message}",
                exception: ex,
                data: new Dictionary<string, object>
                {
                    ["error_code"] = ex.SqliteErrorCode,
                    ["database_path"] = GetDatabasePath(_connectionString)
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during database health check");
            return HealthCheckResult.Unhealthy(
                "Database health check encountered an error",
                exception: ex);
        }
    }

    private static string GetDatabasePath(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        return builder.DataSource;
    }
}