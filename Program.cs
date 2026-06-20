using System;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Error: GEMINI_API_KEY environment variable is not set.");
            Console.ResetColor();
            Console.WriteLine("Please set the environment variable and try again. For example:");
            Console.WriteLine("  export GEMINI_API_KEY=\"your_actual_gemini_api_key\"");
            Console.WriteLine();
            return;
        }

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("==================================================");
        Console.WriteLine("       SqlSenseAgent - AI Database Assistant      ");
        Console.WriteLine("==================================================");
        Console.ResetColor();
        Console.WriteLine("Welcome! I am an AI agent that can query your database");
        Console.WriteLine("using natural language. Ask me anything about your data.");
        Console.WriteLine();
        Console.WriteLine("Initializing database provider...");
        
        var dbProvider = DatabaseProviderFactory.GetProvider();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"Connected using provider: {dbProvider.ProviderName}");
        Console.ResetColor();

        try
        {
            var isConnected = await dbProvider.TestConnectionAsync();
            if (!isConnected)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                if (dbProvider.ProviderName == "SQL Server")
                {
                    Console.WriteLine("Could not connect to SQL Server. Check SQLSENSE_CONNECTION_STRING and that the database user has read-only access.");
                }
                else
                {
                    Console.WriteLine("Could not connect to SQLite database.");
                }
                Console.ResetColor();
                return;
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Failed to connect to database: {ex.Message}");
            Console.ResetColor();
            return;
        }

        var geminiClient = new GeminiClient();
        var memory = new ConversationMemory();
        var agent = new SqlAgent(dbProvider, geminiClient, memory);

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("Example questions you can ask:");
        Console.WriteLine(" 1. Which product category generates the most revenue?");
        Console.WriteLine(" 2. List all customers from the USA who signed up in 2025.");
        Console.WriteLine(" 3. What is the total quantity of 'Running Shoes' ordered?");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("Type 'exit' or 'quit' to end the program.");
        Console.WriteLine();

        while (true)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("Ask a question: ");
            Console.ResetColor();

            var input = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(input))
            {
                continue;
            }

            var trimmedInput = input.Trim();
            if (trimmedInput.Equals("exit", StringComparison.OrdinalIgnoreCase) || 
                trimmedInput.Equals("quit", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Goodbye!");
                break;
            }

            Console.WriteLine("Analyzing query and planning...");
            var result = await agent.AskAsync(trimmedInput);

            Console.WriteLine();
            if (result.Succeeded)
            {
                Console.ForegroundColor = ConsoleColor.Magenta;
                Console.WriteLine("SQL Executed:");
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine(result.SqlQuery);
                Console.ResetColor();
                Console.WriteLine();

                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("Answer:");
                Console.ResetColor();
                Console.WriteLine(result.NaturalLanguageAnswer);
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Agent Error:");
                Console.ResetColor();
                Console.WriteLine(result.ErrorMessage);
                
                if (!string.IsNullOrEmpty(result.SqlQuery))
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine($"Attempted SQL: {result.SqlQuery}");
                    Console.ResetColor();
                }
            }
            Console.WriteLine();
            Console.WriteLine("--------------------------------------------------");
            Console.WriteLine();
        }
    }
}
