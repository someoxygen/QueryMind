using System.ComponentModel;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;
using QueryMind.Commerce;
namespace QueryMind.Mcp;

[McpServerToolType]
public sealed class AnalyticsTools
{
    [McpServerTool(Name = "calculate_percentage_change"), Description("Signed percentage change from a nonzero baseline.")]
    public static decimal Change(decimal previous, decimal current) => previous == 0 ? throw new ArgumentException("nonzero_baseline_required") : 100 * (current - previous) / Math.Abs(previous);
    [McpServerTool(Name = "calculate_average")]
    public static decimal Average(decimal[] values) => values.Length is > 0 and <= 1000 ? values.Average() : throw new ArgumentException("invalid_sample");
    [McpServerTool(Name = "calculate_growth_rate")]
    public static double Growth(double initial, double final, int periods) => initial > 0 && final >= 0 && periods > 0 ? 100 * (Math.Pow(final / initial, 1d / periods) - 1) : throw new ArgumentException("invalid_period");
    [McpServerTool(Name = "format_currency")]
    public static string Currency(decimal amount, string currency) => currency is "USD" or "EUR" or "TRY" ? FormattableString.Invariant($"{amount:N2} {currency}") : throw new ArgumentException("unknown_currency");
    [McpServerTool(Name = "calculate_date_range")]
    public static int Days(DateOnly start, DateOnly end) => end >= start ? end.DayNumber - start.DayNumber : throw new ArgumentException("invalid_range");
    [McpServerTool(Name = "calculate_standard_deviation")]
    public static double Deviation(decimal[] values)
    {
        var mean = (double)Average(values);
        return Math.Sqrt(values.Average(x => Math.Pow((double)x - mean, 2)));
    }
}
[McpServerToolType]
public sealed class DataTools
{
    [McpServerTool(Name = "querymind_get_schema")] public static Task<List<Column>> Schema(CommerceDb db, CancellationToken ct) => db.Schema(ct);
    [McpServerTool(Name = "querymind_validate_sql")] public static async Task<string> Validate(string sql, CommerceDb db, CancellationToken ct) => Gateway.Compile(sql, await db.Schema(ct));
}
[McpServerPromptType]
public sealed class Prompts
{
    [McpServerPrompt(Name = "analyze_inventory")] public static string Inventory() => "Identify products with fewer than ten units and summarize availability by supplier.";
    [McpServerPrompt(Name = "analyze_customer_behavior")] public static string Customers() => "Ask for the ranking metric, then compare active and repeat customers over the selected period.";
    [McpServerPrompt(Name = "explain_sql_query")] public static string Explain() => "Validate the proposed SQL and explain the source tables, filters, grouping and row limit.";
    [McpServerPrompt(Name = "find_revenue_trends")] public static string Trends() => "Inspect monthly net revenue, accounting for discounts, cancellations and settled refunds.";
    [McpServerPrompt(Name = "compare_periods")] public static string Compare() => "Ask for two date ranges and a metric, compare like-for-like periods and calculate the percentage change.";
    [McpServerPrompt(Name = "generate_business_report")] public static string Report() => "Confirm the report metric and audience, identify relevant sources, validate the SQL and ask for approval before saving.";
    [McpServerPrompt(Name = "analyze_sales")] public static string Sales() => "Review monthly completed sales, subtract actual refunds and cite the net revenue definition.";
}
[McpServerResourceType]
public sealed class Resources
{
    [McpServerResource(UriTemplate = "querymind://demo/glossary", Name = "Commerce glossary")] public static string Glossary() => QueryMind.Intelligence.Knowledge.Glossary;
}
public sealed class UtilityClient : IAsyncDisposable
{
    private readonly SemaphoreSlim gate = new(1);
    private McpClient? client;
    public async Task<McpClient> Connect(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            return client ??= await McpClient.CreateAsync(new StdioClientTransport(new() { Name = "QueryMind analytics", Command = "dotnet", Arguments = [typeof(UtilityClient).Assembly.Location, "--utility"] }), cancellationToken: ct);
        }
        finally { gate.Release(); }
    }
    public async ValueTask DisposeAsync() { if (client != null) await client.DisposeAsync(); gate.Dispose(); }
}

