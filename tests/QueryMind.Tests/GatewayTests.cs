using QueryMind.Commerce;
using QueryMind.Intelligence;
using Microsoft.Extensions.Configuration;
namespace QueryMind.Tests;

public class GatewayTests
{
    static readonly Column[] Schema = [new("orders", "id", "integer"), new("orders", "status", "text")];
    [Theory]
    [InlineData("DELETE FROM orders")]
    [InlineData("SELECT * FROM orders; SELECT * FROM orders")]
    [InlineData("WITH q AS (DELETE FROM orders) SELECT * FROM q")]
    [InlineData("SELECT current_user FROM orders")]
    [InlineData("SELECT pg_sleep(3) FROM orders")]
    [InlineData("SELECT * FROM pg_catalog.pg_class")]
    [InlineData("SELECT * INTO other FROM orders")]
    [InlineData("SELECT * FROM orders FOR UPDATE")]
    [InlineData("SELECT * FROM orders ORDER BY secret")]
    [InlineData("SELECT * FROM orders LIMIT 1 --")]
    public void RejectsUnsupportedStatements(string sql) => Assert.Throws<ArgumentException>(() => Gateway.Compile(sql, Schema));
    [Fact] public void RebuildsIdentifiersAndCapsLimit() => Assert.Equal("SELECT \"status\", \"id\" FROM commerce.\"orders\" ORDER BY \"id\" DESC LIMIT 1000", Gateway.Compile("select status,id from orders order by id desc limit 9999;", Schema));
    [Theory]
    [InlineData(null, "true")]
    [InlineData("different", "true")]
    [InlineData("approved", "false")]
    public void RejectsUnapprovedModels(string? approved, string billing)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GEMINI_CHAT_MODEL"] = "approved",
            ["GEMINI_API_KEY"] = "test",
            ["GEMINI_APPROVED_FREE_CHAT_MODEL"] = approved,
            ["GEMINI_BILLING_DISABLED"] = billing,
            ["GEMINI_TOOLS_VERIFIED"] = "true",
            ["GEMINI_VERIFIED_ON"] = DateTime.UtcNow.ToString("yyyy-MM-dd")
        }).Build();
        Assert.Empty(new FreeRegistry(config).ChatModels());
    }
}
