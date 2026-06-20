// This provider is intended to be used with a READ-ONLY database user/login.
// Application-level guardrails (SELECT-only enforcement) remain in SqlAgent.cs
// and apply regardless of provider — do not duplicate or remove that logic.

using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public class SqlServerProvider : IDatabaseProvider
{
    private readonly string _connectionString;

    public string ProviderName => "SQL Server";

    public SqlServerProvider(string connectionString)
    {
        _connectionString = connectionString;
    }

    private void EnsureConnectionString()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            throw new InvalidOperationException("Could not connect to SQL Server. Check SQLSENSE_CONNECTION_STRING and that the database user has read-only access.");
        }
    }

    public async Task<string> GetSchemaTextAsync()
    {
        EnsureConnectionString();
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            var sb = new StringBuilder();
            var tables = new List<string>();

            string tableQuery = "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' AND TABLE_NAME != 'sysdiagrams' ORDER BY TABLE_NAME;";
            using (var cmd = new SqlCommand(tableQuery, connection))
            using (var r = await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    tables.Add(r.GetString(0));
                }
            }

            foreach (var t in tables)
            {
                sb.AppendLine($"Table: {t}");
                string columnQuery = @"
                    SELECT 
                        col.COLUMN_NAME, 
                        col.DATA_TYPE,
                        CASE WHEN pk.COLUMN_NAME IS NOT NULL THEN 1 ELSE 0 END AS IsPrimaryKey
                    FROM INFORMATION_SCHEMA.COLUMNS col
                    LEFT JOIN (
                        SELECT kcu.TABLE_NAME, kcu.COLUMN_NAME
                        FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE kcu
                        JOIN INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc 
                            ON kcu.CONSTRAINT_NAME = tc.CONSTRAINT_NAME 
                            AND kcu.TABLE_NAME = tc.TABLE_NAME
                        WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY'
                    ) pk ON col.TABLE_NAME = pk.TABLE_NAME AND col.COLUMN_NAME = pk.COLUMN_NAME
                    WHERE col.TABLE_NAME = @tableName
                    ORDER BY col.ORDINAL_POSITION;";

                using var cmd = new SqlCommand(columnQuery, connection);
                cmd.Parameters.AddWithValue("@tableName", t);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    string colName = r.GetString(0);
                    string dataType = r.GetString(1);
                    bool isPk = r.GetInt32(2) == 1;
                    sb.AppendLine($"  - {colName} ({dataType.ToUpper()}{(isPk ? ", PRIMARY KEY" : "")})");
                }
                sb.AppendLine();
            }

            return sb.ToString().TrimEnd();
        }
        catch (Exception ex)
        {
            throw new Exception($"Could not connect to SQL Server. Check SQLSENSE_CONNECTION_STRING and that the database user has read-only access. Details: {ex.Message}", ex);
        }
    }

    public async Task<DataTable> ExecuteQueryAsync(string sql)
    {
        EnsureConnectionString();
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var cmd = new SqlCommand(sql, connection);
            using var r = await cmd.ExecuteReaderAsync();
            
            var dt = new DataTable();
            dt.Load(r);
            return dt;
        }
        catch (Exception ex)
        {
            throw new Exception($"Could not connect to SQL Server. Check SQLSENSE_CONNECTION_STRING and that the database user has read-only access. Details: {ex.Message}", ex);
        }
    }

    public async Task<bool> TestConnectionAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return false;
        }
        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
