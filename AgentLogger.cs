using System;
using System.IO;

public class AgentLogger
{
    private const string LogFile = "agent_log.txt";

    public static void Log(string message)
    {
        try
        {
            File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"[Logger Error] Could not write to log file: {ex.Message}");
            Console.ResetColor();
        }
    }
}
