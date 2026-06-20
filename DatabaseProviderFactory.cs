using System;

public static class DatabaseProviderFactory
{
    public static IDatabaseProvider GetProvider()
    {
        var providerType = Environment.GetEnvironmentVariable("DB_PROVIDER")?.Trim().ToLowerInvariant();
        if (providerType == "sqlserver")
        {
            var connectionString = Environment.GetEnvironmentVariable("SQLSENSE_CONNECTION_STRING") ?? "";
            return new SqlServerProvider(connectionString);
        }
        else
        {
            return new SqliteProvider();
        }
    }
}
