using Npgsql;
using System.Data;

namespace MedicalViewer.Data;

/// <summary>
/// Manages PostgreSQL connections using Npgsql.
/// A single instance is registered as a singleton; each repository
/// calls <see cref="CreateConnection"/> to obtain a short-lived connection.
/// </summary>
public class DatabaseConnection
{
    private readonly string _connectionString;

    public DatabaseConnection(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string must not be empty.", nameof(connectionString));
        _connectionString = connectionString;
    }

    /// <summary>Opens and returns a new <see cref="IDbConnection"/> to the database.</summary>
    public IDbConnection CreateConnection()
    {
        var conn = new NpgsqlConnection(_connectionString);
        conn.Open();
        return conn;
    }

    /// <summary>Async version — preferred for UI code to avoid blocking the message loop.</summary>
    public async Task<IDbConnection> CreateConnectionAsync()
    {
        var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync();
        return conn;
    }

    /// <summary>Verifies that the database is reachable.</summary>
    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
