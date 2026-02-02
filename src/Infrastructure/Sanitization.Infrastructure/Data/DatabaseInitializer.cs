using Dapper;
using Microsoft.Data.Sqlite;

namespace Sanitization.Infrastructure.Data;

/// <summary>
/// Handles automatic database initialization for SQLite.
/// Creates schema and seeds initial data if database doesn't exist.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>
    /// Initializes the SQLite database if it doesn't exist or tables are missing.
    /// </summary>
    /// <param name="connectionString">SQLite connection string</param>
    public static void Initialize(string connectionString)
    {
        // Extract database file path from connection string
        var dbPath = GetDatabasePath(connectionString);
        
        var isNewDatabase = !File.Exists(dbPath);
        
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        // Check if SensitiveWords table exists
        var tableExists = CheckTableExists(connection);

        if (isNewDatabase || !tableExists)
        {
            Console.WriteLine("Initializing database...");
            CreateSchema(connection);
            SeedData(connection);
            Console.WriteLine("Database initialized successfully!");
        }
        else
        {
            Console.WriteLine("Database already exists. Skipping initialization.");
        }
    }

    /// <summary>
    /// Extracts the database file path from the connection string.
    /// </summary>
    private static string GetDatabasePath(string connectionString)
    {
        // Parse "Data Source=sanitization.db" or "Data Source=/path/to/db.db"
        var builder = new SqliteConnectionStringBuilder(connectionString);
        return builder.DataSource;
    }

    /// <summary>
    /// Checks if the SensitiveWords table exists in the database.
    /// </summary>
    private static bool CheckTableExists(SqliteConnection connection)
    {
        const string sql = @"
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type='table' AND name='SensitiveWords'";

        var count = connection.ExecuteScalar<int>(sql);
        return count > 0;
    }

    /// <summary>
    /// Creates the database schema (tables and indexes).
    /// </summary>
    private static void CreateSchema(SqliteConnection connection)
    {
        const string sql = @"
            -- Drop table if exists (for clean initialization)
            DROP TABLE IF EXISTS SensitiveWords;

            -- Create SensitiveWords table
            CREATE TABLE SensitiveWords (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Word TEXT NOT NULL COLLATE NOCASE,
                Category TEXT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedDate TEXT NOT NULL DEFAULT (datetime('now'))
            );

            -- Create unique index for active words (prevents duplicates)
            CREATE UNIQUE INDEX IX_SensitiveWords_Word_Active 
                ON SensitiveWords(Word) 
                WHERE IsActive = 1;

            -- Create index for category filtering
            CREATE INDEX IX_SensitiveWords_Category 
                ON SensitiveWords(Category, IsActive);

            -- Create index for date sorting
            CREATE INDEX IX_SensitiveWords_CreatedDate 
                ON SensitiveWords(CreatedDate);
        ";

        connection.Execute(sql);
        Console.WriteLine("✓ Schema created");
    }

    /// <summary>
    /// Seeds the database with initial sample data.
    /// </summary>
    private static void SeedData(SqliteConnection connection)
    {
        const string sql = @"
            INSERT INTO SensitiveWords (Word, Category, IsActive) VALUES
                ('create', 'restricted', 1),
                ('delete', 'restricted', 1),
                ('password', 'security', 1),
                ('confidential', 'security', 1),
                ('badword', 'profanity', 1),
                ('inappropriate', 'profanity', 1),
                ('secret', 'security', 1),
                ('private', 'security', 1);
        ";

        var rowsInserted = connection.Execute(sql);
        Console.WriteLine($"✓ Seeded {rowsInserted} sample sensitive words");
    }

    /// <summary>
    /// Verifies database initialization by counting records.
    /// </summary>
    public static int VerifyInitialization(string connectionString)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        const string sql = "SELECT COUNT(*) FROM SensitiveWords";
        return connection.ExecuteScalar<int>(sql);
    }
}