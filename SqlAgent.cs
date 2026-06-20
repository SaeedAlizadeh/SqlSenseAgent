using System;
using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

public class SqlAgentResult
{
    public string SqlQuery { get; set; } = "";
    public string NaturalLanguageAnswer { get; set; } = "";
    public bool Succeeded { get; set; }
    public string ErrorMessage { get; set; } = "";
}

public class SqlAgent
{
    private readonly IDatabaseProvider _db;
    private readonly GeminiClient _gemini;
    private readonly ConversationMemory _memory;

    public SqlAgent(IDatabaseProvider db, GeminiClient g, ConversationMemory m) => (_db, _gemini, _memory) = (db, g, m);

    public async Task<SqlAgentResult> AskAsync(string question)
    {
        AgentLogger.Log($"--- New Query Session ---\nUser Question: {question}");
        var schema = await _db.GetSchemaTextAsync();
        var memoryBuilder = new StringBuilder();
        foreach (var entry in _memory.GetRecentEntries(2))
            memoryBuilder.AppendLine($"Q: {entry.Question}\nSQL: {entry.Sql}\nSummary: {entry.ResultSummary}\n");

        var planPrompt = $"You are an expert SQLite translator. Database Schema:\n{schema}\n\nRecent History:\n{memoryBuilder}\nQuestion: {question}\n\nOutput ONLY valid SELECT query, no markdown, no explanation.";
        string rawSql;
        try {
            rawSql = await _gemini.GenerateContentAsync(planPrompt);
            AgentLogger.Log($"Plan: Generated raw SQL:\n{rawSql}");
        } catch (Exception ex) {
            AgentLogger.Log($"System Error: {ex.Message}");
            return new SqlAgentResult { Succeeded = false, ErrorMessage = $"Gemini error: {ex.Message}" };
        }

        string cleanedSql = CleanSql(rawSql);
        if (!ValidateSql(cleanedSql, out var rejection))
        {
            AgentLogger.Log($"Guardrail: REJECTED query. Reason: {rejection}");
            return new SqlAgentResult { Succeeded = false, ErrorMessage = $"Guardrail Rejection: {rejection} Only read-only queries are allowed." };
        }
        AgentLogger.Log("Guardrail: PASSED");

        int maxRetries = 2, attempt = 0;
        string resultsJson = "", finalSqlUsed = cleanedSql;
        while (true)
        {
            attempt++;
            AgentLogger.Log($"Act: Executing SQL (Attempt {attempt}/3):\n{finalSqlUsed}");
            try {
                var dt = await _db.ExecuteQueryAsync(finalSqlUsed);
                resultsJson = ConvertDataTableToJson(dt);
                AgentLogger.Log("Act: Succeeded.");
                break;
            } catch (Exception ex) {
                AgentLogger.Log($"Act: Failed. Error: {ex.Message}");
                if (attempt > maxRetries) return new SqlAgentResult { Succeeded = false, ErrorMessage = $"SQL failed: {ex.Message}", SqlQuery = finalSqlUsed };

                AgentLogger.Log($"Reflect: Requesting correction from Gemini...");
                var reflectPrompt = $"The query failed.\nSchema:\n{schema}\nQuestion: {question}\nFailed SQL: {finalSqlUsed}\nError: {ex.Message}\n\nOutput ONLY corrected SQLite SELECT query, no markdown, no explanation.";
                try {
                    finalSqlUsed = CleanSql(await _gemini.GenerateContentAsync(reflectPrompt));
                    AgentLogger.Log($"Reflect: Suggested SQL:\n{finalSqlUsed}");
                    if (!ValidateSql(finalSqlUsed, out rejection))
                    {
                        AgentLogger.Log($"Guardrail (Reflection): REJECTED. Reason: {rejection}");
                        return new SqlAgentResult { Succeeded = false, ErrorMessage = $"Guardrail Rejection on correction: {rejection}" };
                    }
                } catch (Exception gEx) {
                    return new SqlAgentResult { Succeeded = false, ErrorMessage = $"Gemini correction error: {gEx.Message}", SqlQuery = finalSqlUsed };
                }
            }
        }

        AgentLogger.Log("Respond: Requesting summary...");
        var respondPrompt = $"Summarize query results for a non-technical user.\nQuestion: {question}\nSQL: {finalSqlUsed}\nResults:\n{resultsJson}";
        try {
            var answer = (await _gemini.GenerateContentAsync(respondPrompt)).Trim();
            AgentLogger.Log($"Respond: Answer:\n{answer}");
            _memory.Add(question, finalSqlUsed, answer);
            return new SqlAgentResult { Succeeded = true, SqlQuery = finalSqlUsed, NaturalLanguageAnswer = answer };
        } catch (Exception ex) {
            return new SqlAgentResult { Succeeded = true, SqlQuery = finalSqlUsed, NaturalLanguageAnswer = $"Query succeeded. Raw data: {resultsJson}", ErrorMessage = ex.Message };
        }
    }

    public static string CleanSql(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql)) return "";
        sql = sql.Trim();
        if (sql.StartsWith("```"))
        {
            int firstNewLine = sql.IndexOf('\n'), lastTicks = sql.LastIndexOf("```");
            if (firstNewLine > 0 && lastTicks > firstNewLine) sql = sql.Substring(firstNewLine + 1, lastTicks - firstNewLine - 1).Trim();
        }
        if (sql.StartsWith("```sql", StringComparison.OrdinalIgnoreCase)) sql = sql.Substring(6).Trim();
        if (sql.EndsWith("```")) sql = sql.Substring(0, sql.Length - 3).Trim();
        sql = Regex.Replace(sql, @"/\*.*?\*/", "", RegexOptions.Singleline);
        return Regex.Replace(sql, @"--.*", "").Trim();
    }

    public static bool ValidateSql(string sql, out string rejectionReason)
    {
        rejectionReason = "";
        var cleaned = CleanSql(sql);
        if (string.IsNullOrWhiteSpace(cleaned)) { rejectionReason = "Query is empty."; return false; }
        if (!cleaned.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)) { rejectionReason = "Query must start with SELECT."; return false; }
        foreach (var keyword in new[] { "INSERT", "UPDATE", "DELETE", "DROP", "ALTER" })
            if (Regex.IsMatch(cleaned, @"\b" + keyword + @"\b", RegexOptions.IgnoreCase)) { rejectionReason = $"Forbidden keyword '{keyword}' detected."; return false; }
        int scIdx = cleaned.IndexOf(';');
        if (scIdx >= 0 && scIdx < cleaned.Length - 1 && !string.IsNullOrEmpty(cleaned.Substring(scIdx + 1).Trim()))
        {
            rejectionReason = "Multiple statements separated by semicolon are not allowed.";
            return false;
        }
        return true;
    }

    private static string ConvertDataTableToJson(DataTable dt)
    {
        var results = new List<Dictionary<string, object?>>();
        foreach (DataRow row in dt.Rows)
        {
            var rowDict = new Dictionary<string, object?>();
            foreach (DataColumn col in dt.Columns)
            {
                rowDict[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
            }
            results.Add(rowDict);
        }
        return JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true });
    }
}
