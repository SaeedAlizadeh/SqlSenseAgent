using System.Data;
using System.Threading.Tasks;

public interface IDatabaseProvider
{
    Task<string> GetSchemaTextAsync();
    Task<DataTable> ExecuteQueryAsync(string sql);
    Task<bool> TestConnectionAsync();
    string ProviderName { get; }
}
