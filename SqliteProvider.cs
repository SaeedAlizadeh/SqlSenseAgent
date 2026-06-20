using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

public class SqliteProvider : IDatabaseProvider
{
    private const string DbFile = "store.db";
    private const string ConnStr = $"Data Source={DbFile}";

    public string ProviderName => "SQLite";

    public SqliteProvider()
    {
        EnsureDatabaseInitialized();
    }

    private void EnsureDatabaseInitialized()
    {
        if (File.Exists(DbFile)) return;
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(ConnStr);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        
        string[] schemas = {
            "CREATE TABLE Customers (CustomerId INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Country TEXT NOT NULL, SignupDate TEXT NOT NULL);",
            "CREATE TABLE Products (ProductId INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Category TEXT NOT NULL, Price REAL NOT NULL);",
            "CREATE TABLE Orders (OrderId INTEGER PRIMARY KEY AUTOINCREMENT, CustomerId INTEGER NOT NULL, ProductId INTEGER NOT NULL, Quantity INTEGER NOT NULL, OrderDate TEXT NOT NULL, FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId), FOREIGN KEY (ProductId) REFERENCES Products(ProductId));"
        };
        foreach (var s in schemas)
            using (var cmd = new SqliteCommand(s, connection, transaction)) cmd.ExecuteNonQuery();

        string seedCust = "INSERT INTO Customers (Name, Country, SignupDate) VALUES " +
            "('Alice Smith', 'USA', '2025-01-15'),('Bob Jones', 'Canada', '2025-02-10'),('Charlie Brown', 'USA', '2025-03-05')," +
            "('Diana Prince', 'UK', '2025-03-22'),('Evan Wright', 'Germany', '2025-04-01'),('Fiona Gallagher', 'UK', '2025-04-18')," +
            "('George Clooney', 'Italy', '2025-05-12'),('Hannah Abbott', 'UK', '2025-06-02'),('Ian Malcolm', 'USA', '2025-06-25')," +
            "('Julia Roberts', 'USA', '2025-07-14'),('Kevin Bacon', 'Canada', '2025-08-09'),('Laura Croft', 'UK', '2025-09-01')," +
            "('Michael Scott', 'USA', '2025-10-05'),('Nina Simone', 'France', '2025-11-20'),('Oscar Wilde', 'Ireland', '2025-12-01');";
        using (var cmd = new SqliteCommand(seedCust, connection, transaction)) cmd.ExecuteNonQuery();

        string seedProd = "INSERT INTO Products (Name, Category, Price) VALUES " +
            "('Laptop Pro', 'Electronics', 1299.99),('Smartphone X', 'Electronics', 799.99),('Wireless Earbuds', 'Electronics', 149.99)," +
            "('Office Chair', 'Furniture', 249.99),('Desk Lamp', 'Furniture', 49.99),('Standing Desk', 'Furniture', 499.99)," +
            "('Running Shoes', 'Apparel', 89.99),('Hoodie Cozy', 'Apparel', 59.99),('Backpack Daily', 'Apparel', 39.99)," +
            "('Coffee Maker', 'Appliances', 79.99),('Blender Power', 'Appliances', 119.99),('Air Fryer Smart', 'Appliances', 149.99);";
        using (var cmd = new SqliteCommand(seedProd, connection, transaction)) cmd.ExecuteNonQuery();

        string seedOrd = "INSERT INTO Orders (CustomerId, ProductId, Quantity, OrderDate) VALUES " +
            "(1, 1, 1, '2025-01-20'),(2, 3, 2, '2025-02-15'),(3, 4, 1, '2025-03-10'),(4, 2, 1, '2025-03-25')," +
            "(5, 7, 2, '2025-04-05'),(6, 8, 1, '2025-04-20'),(7, 11, 1, '2025-05-15'),(8, 10, 1, '2025-06-10')," +
            "(9, 2, 1, '2025-07-01'),(10, 1, 1, '2025-07-20'),(11, 3, 1, '2025-08-15'),(12, 12, 1, '2025-09-05')," +
            "(13, 6, 1, '2025-10-10'),(14, 2, 1, '2025-11-25'),(15, 9, 3, '2025-12-05'),(1, 3, 1, '2026-01-10')," +
            "(2, 12, 1, '2026-01-18'),(3, 7, 1, '2026-02-02'),(4, 1, 1, '2026-02-28'),(5, 5, 2, '2026-03-05')," +
            "(6, 6, 1, '2026-03-15'),(7, 2, 1, '2026-04-10'),(8, 9, 1, '2026-04-22'),(9, 8, 2, '2026-05-01')," +
            "(10, 4, 2, '2026-05-18'),(11, 7, 1, '2026-06-05'),(12, 1, 1, '2026-06-20'),(13, 11, 1, '2026-07-12')," +
            "(14, 10, 1, '2026-08-01'),(15, 5, 4, '2026-08-15');";
        using (var cmd = new SqliteCommand(seedOrd, connection, transaction)) cmd.ExecuteNonQuery();

        transaction.Commit();
    }

    public async Task<string> GetSchemaTextAsync()
    {
        EnsureDatabaseInitialized();
        using var connection = new SqliteConnection(ConnStr);
        await connection.OpenAsync();
        var sb = new StringBuilder();
        var tables = new List<string>();
        using (var cmd = new SqliteCommand("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%';", connection))
        using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) tables.Add(r.GetString(0));

        foreach (var t in tables)
        {
            sb.AppendLine($"Table: {t}");
            using var cmd = new SqliteCommand($"PRAGMA table_info({t});", connection);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) sb.AppendLine($"  - {r.GetString(1)} ({r.GetString(2)}{(r.GetInt32(5) == 1 ? ", PRIMARY KEY" : "")})");
            sb.AppendLine();
        }
        return sb.ToString().TrimEnd();
    }

    public async Task<DataTable> ExecuteQueryAsync(string sql)
    {
        EnsureDatabaseInitialized();
        using var connection = new SqliteConnection(ConnStr);
        await connection.OpenAsync();
        using var cmd = new SqliteCommand(sql, connection);
        using var r = await cmd.ExecuteReaderAsync();
        
        var dt = new DataTable();
        dt.Load(r);
        return dt;
    }

    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            EnsureDatabaseInitialized();
            using var connection = new SqliteConnection(ConnStr);
            await connection.OpenAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
