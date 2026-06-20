# SqlSenseAgent

SqlSenseAgent is a lightweight C# (.NET 8) AI console assistant that allows users to ask natural-language questions about a database and receive natural-language answers, powered by Gemini.

This project demonstrates several core agentic AI concepts:
- **Planning**: Translating natural-language intent into valid SQL.
- **Safety Guardrails**: Rule-based execution verification in C# (not LLM-dependent).
- **Self-Correction (Reflection)**: Analyzing SQL errors at runtime and requesting Gemini to correct them.
- **Observability**: A clean, timestamped execution log for tracking the agent's internal thought process.
- **Memory**: Session-based memory to enable follow-up questions.

---

## Architecture

The agent runs in a 6-step loop:

```mermaid
graph TD
    A[User Question] --> B[1. Plan: Request SQL from Gemini using Schema + Memory]
    B --> C[2. Guardrail: C# validation for read-only SELECT and safe patterns]
    C -- Valid --> D[3. Act: Execute SQL on SQLite database]
    C -- Invalid --> H[Reject & Notify User]
    D -- SQL Error --> E[4. Reflect: Send error to Gemini to get corrected SQL]
    E --> C
    D -- Success --> F[5. Respond: Send JSON results to Gemini for summary]
    F --> G[6. Memory & Console Output]
    G --> A
```

1. **Plan**: Prompt Gemini with the dynamic SQLite schema, recent conversation memory, and the user question to generate a raw SELECT statement.
2. **Guardrail**: A strict rule-based check in C# to verify the query starts with `SELECT` (case-insensitive, ignoring comments) and does not contain modification keywords (`INSERT`, `UPDATE`, `DELETE`, `DROP`, `ALTER`) or multiple statements separated by a semicolon.
3. **Act**: Run the query against the database and serialize the results to JSON.
4. **Reflect**: If execution fails with a SQL exception, ask Gemini to correct the query by supplying the schema, the failed query, and the exact error message. The agent retries this up to 2 times (3 attempts total).
5. **Respond**: Pass the query result JSON back to Gemini to draft a user-friendly natural-language answer.
6. **Memory**: Keep the last 5 conversations in memory, and include the last 2 in subsequent planning prompts to support context-aware follow-up questions.

*Note: Every step is traced with timestamps in `agent_log.txt` for full observability.*

---

## Setup Instructions

### Prerequisites
- Install [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
- Get a Gemini API key.

### Configuration
Set your Gemini API key in your environment. Do not hardcode it.

**On macOS/Linux (Zsh or Bash):**
```bash
export GEMINI_API_KEY="your-gemini-api-key-here"
```

**On Windows (Command Prompt):**
```cmd
set GEMINI_API_KEY=your-gemini-api-key-here
```

**On Windows (PowerShell):**
```powershell
$env:GEMINI_API_KEY="your-gemini-api-key-here"
```

### Run the Application
From the project directory, run:
```bash
dotnet run
```

On first run, if `store.db` is not present, it will automatically be created and seeded with 15 customers, 12 products, and 30 orders.

---

## Database Schema

The sample database consists of:
- **Customers**: `CustomerId` (PK), `Name`, `Country`, `SignupDate`
- **Products**: `ProductId` (PK), `Name`, `Category`, `Price`
- **Orders**: `OrderId` (PK), `CustomerId` (FK), `ProductId` (FK), `Quantity`, `OrderDate`

---

## Example Questions & Expected Behavior

Here are 3 example questions you can try:

1. **"Which product category generates the most revenue?"**
   * *Expected SQL*: Calculates sum of `Quantity * Price` grouped by `Category` and ordered descending.
   * *Expected Answer*: Electronics is the highest revenue-generating category (with specific details).

2. **"List all customers from the USA who signed up in 2025."**
   * *Expected SQL*: Selects `Name` from `Customers` where `Country = 'USA'` and `SignupDate LIKE '2025%'` (or using date logic).
   * *Expected Answer*: Displays the names of US customers who registered in 2025.

3. **"What is the total quantity of 'Running Shoes' ordered?"**
   * *Expected SQL*: Joins `Orders` and `Products` to sum the `Quantity` where product name is `'Running Shoes'`.
   * *Expected Answer*: Provides the sum of quantities ordered for running shoes.

---

## Connecting to a Real Database (SQL Server)

You can connect this AI agent to a SQL Server database by changing the environment configuration. No code changes are required to switch providers.

### Configuration
To use SQL Server:
1. Set the `DB_PROVIDER` environment variable to `sqlserver` (case-insensitive).
2. Set the `SQLSENSE_CONNECTION_STRING` environment variable to your SQL Server connection string.

**On macOS/Linux (Zsh or Bash):**
```bash
export DB_PROVIDER="sqlserver"
export SQLSENSE_CONNECTION_STRING="Server=your-server;Database=your-db;User Id=your-username;Password=your-password;TrustServerCertificate=True;"
```

**On Windows (Command Prompt):**
```cmd
set DB_PROVIDER=sqlserver
set SQLSENSE_CONNECTION_STRING=Server=your-server;Database=your-db;User Id=your-username;Password=your-password;TrustServerCertificate=True;
```

### Dedicated Read-Only User Setup (Recommended)
For security, we strongly recommend creating a dedicated database login with read-only privileges. Here is an example of a minimal-privilege SQL Server login/user setup script:

```sql
-- Create a login on the server
CREATE LOGIN SqlSenseReadOnly WITH PASSWORD = 'YourStrongPassword123!';

-- Switch to your target database and create a user for that login
USE [YourDatabaseName];
CREATE USER SqlSenseReadOnly FOR LOGIN SqlSenseReadOnly;

-- Grant SELECT rights only
GRANT SELECT TO SqlSenseReadOnly;
```
This ensures the agent can query data using `SELECT` statements but does not have `INSERT`, `UPDATE`, `DELETE`, or DDL (e.g. `DROP`, `ALTER`) permissions.

### Active Provider Selection
- If `DB_PROVIDER` is unset, empty, or set to `sqlite`, the application defaults to the SQLite provider and uses the local `store.db` file (automatically initializing and seeding it if it does not exist).
- If `DB_PROVIDER` is set to `sqlserver`, it uses the SQL Server provider using the connection string defined in `SQLSENSE_CONNECTION_STRING`.

