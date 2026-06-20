using System.Collections.Generic;
using System.Linq;

public class MemoryEntry
{
    public string Question { get; set; } = "";
    public string Sql { get; set; } = "";
    public string ResultSummary { get; set; } = "";
}

public class ConversationMemory
{
    private readonly List<MemoryEntry> _entries = new();

    public void Add(string question, string sql, string resultSummary)
    {
        _entries.Add(new MemoryEntry
        {
            Question = question,
            Sql = sql,
            ResultSummary = resultSummary
        });

        if (_entries.Count > 5)
        {
            _entries.RemoveAt(0);
        }
    }

    public List<MemoryEntry> GetRecentEntries(int count = 2)
    {
        return _entries.TakeLast(count).ToList();
    }
}
