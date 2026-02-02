using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Sanitization.Application.Interfaces.Repositories;
using Sanitization.Domain.Entities;
using System.Data;

namespace Sanitization.Infrastructure.Repositories;

/// <summary>
/// Dapper-based repository implementation for sensitive word data access using SQLite.
/// For SQL Server, swap connection type and adjust SQL syntax (see inline comments).
/// </summary>
public class SensitiveWordRepository(IConfiguration configuration) : ISensitiveWordRepository
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found");

    /// <summary>
    /// Creates a database connection.
    /// For SQL Server: Replace SqliteConnection with SqlConnection from System.Data.SqlClient or Microsoft.Data.SqlClient
    /// </summary>
    private IDbConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
        // SQL Server: return new SqlConnection(_connectionString);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SensitiveWord>> GetAllAsync(
        string? search,
        string? category,
        bool? isActive,
        string sortBy,
        string sortOrder,
        int skip,
        int take)
    {
        using var connection = CreateConnection();

        var sql = @"
            SELECT Id, Word, Category, IsActive, CreatedDate
            FROM SensitiveWords
            WHERE 1=1";

        var parameters = new DynamicParameters();

        // Apply filters
        if (!string.IsNullOrWhiteSpace(search))
        {
            sql += " AND Word LIKE @Search";
            parameters.Add("Search", $"%{search}%");
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            sql += " AND Category = @Category";
            parameters.Add("Category", category);
        }

        if (isActive.HasValue)
        {
            sql += " AND IsActive = @IsActive";
            parameters.Add("IsActive", isActive.Value ? 1 : 0);
        }

        // Apply sorting
        var allowedSortFields = new[] { "Word", "Category", "CreatedDate" };
        var sortField = allowedSortFields.Contains(sortBy) ? sortBy : "Word";
        var sortDirection = sortOrder?.ToUpper() == "DESC" ? "DESC" : "ASC";
        sql += $" ORDER BY {sortField} {sortDirection}";

        // Apply pagination
        sql += " LIMIT @Take OFFSET @Skip";
        // SQL Server: sql += " OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";
        
        parameters.Add("Skip", skip);
        parameters.Add("Take", take);

        return await connection.QueryAsync<SensitiveWord>(sql, parameters);
    }

    /// <inheritdoc/>
    public async Task<SensitiveWord?> GetByIdAsync(int id)
    {
        using var connection = CreateConnection();

        const string sql = @"
            SELECT Id, Word, Category, IsActive, CreatedDate
            FROM SensitiveWords
            WHERE Id = @Id";

        return await connection.QuerySingleOrDefaultAsync<SensitiveWord>(sql, new { Id = id });
    }

    /// <inheritdoc/>
    public async Task<SensitiveWord?> GetByWordAsync(string word)
    {
        using var connection = CreateConnection();

        const string sql = @"
            SELECT Id, Word, Category, IsActive, CreatedDate
            FROM SensitiveWords
            WHERE LOWER(Word) = LOWER(@Word)";

        return await connection.QuerySingleOrDefaultAsync<SensitiveWord>(sql, new { Word = word });
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SensitiveWord>> GetAllActiveWordsAsync()
    {
        using var connection = CreateConnection();

        const string sql = @"
            SELECT Id, Word, Category, IsActive, CreatedDate
            FROM SensitiveWords
            WHERE IsActive = 1
            ORDER BY Word";

        return await connection.QueryAsync<SensitiveWord>(sql);
    }

    /// <inheritdoc/>
    public async Task<SensitiveWord> CreateAsync(SensitiveWord word)
    {
        using var connection = CreateConnection();

        // SQLite version
        const string sql = @"
            INSERT INTO SensitiveWords (Word, Category, IsActive, CreatedDate)
            VALUES (@Word, @Category, @IsActive, @CreatedDate);
            SELECT last_insert_rowid();";

        // SQL Server version:
        // const string sql = @"
        //     INSERT INTO SensitiveWords (Word, Category, IsActive, CreatedDate)
        //     OUTPUT INSERTED.Id
        //     VALUES (@Word, @Category, @IsActive, GETUTCDATE());";

        var id = await connection.ExecuteScalarAsync<int>(sql, new
        {
            word.Word,
            word.Category,
            IsActive = word.IsActive ? 1 : 0,
            CreatedDate = DateTime.UtcNow
        });

        word.Id = id;
        return word;
    }

    /// <inheritdoc/>
    public async Task<bool> UpdateAsync(SensitiveWord word)
    {
        using var connection = CreateConnection();

        const string sql = @"
            UPDATE SensitiveWords
            SET Word = @Word,
                Category = @Category,
                IsActive = @IsActive
            WHERE Id = @Id";

        var rowsAffected = await connection.ExecuteAsync(sql, new
        {
            word.Id,
            word.Word,
            word.Category,
            IsActive = word.IsActive ? 1 : 0
        });

        return rowsAffected > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(int id)
    {
        using var connection = CreateConnection();

        const string sql = "DELETE FROM SensitiveWords WHERE Id = @Id";

        var rowsAffected = await connection.ExecuteAsync(sql, new { Id = id });

        return rowsAffected > 0;
    }

    /// <inheritdoc/>
    public async Task<bool> ExistsAsync(string word, int? excludeId = null)
    {
        using var connection = CreateConnection();

        var sql = @"
            SELECT COUNT(1)
            FROM SensitiveWords
            WHERE LOWER(Word) = LOWER(@Word)";

        var parameters = new DynamicParameters();
        parameters.Add("Word", word);

        if (excludeId.HasValue)
        {
            sql += " AND Id != @ExcludeId";
            parameters.Add("ExcludeId", excludeId.Value);
        }

        var count = await connection.ExecuteScalarAsync<int>(sql, parameters);

        return count > 0;
    }
}