using System.Net;
using QueryMind.Commerce;
namespace QueryMind.Tests;

public class UserDatabaseTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("169.254.169.254")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.4.8")]
    [InlineData("100.64.0.1")]
    [InlineData("192.168.1.1")]
    [InlineData("224.0.0.1")]
    [InlineData("fd00::1")]
    [InlineData("fe80::1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:10.0.0.1")]
    public void PrivateAndSpecialAddressesAreNotPublic(string address) => Assert.False(UserDatabases.PublicAddress(IPAddress.Parse(address)));
    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("2606:4700::1111")]
    [InlineData("::ffff:1.1.1.1")]
    public void PublicAddressesAreAllowed(string address) => Assert.True(UserDatabases.PublicAddress(IPAddress.Parse(address)));
    [Theory]
    [InlineData("SELECT 1; COMMIT; DELETE FROM t")]
    [InlineData("commit")]
    [InlineData("  BEGIN; DELETE FROM t")]
    [InlineData("SET default_transaction_read_only = off")]
    [InlineData("select set_config('default_transaction_read_only','off',false)")]
    [InlineData("COPY (SELECT 1) TO PROGRAM 'x'")]
    [InlineData("DO $$ BEGIN PERFORM 1; END $$")]
    [InlineData("SELECT dblink_exec('x', 'DELETE FROM t')")]
    [InlineData("/* note */ RESET ALL")]
    [InlineData("SELECT \"SET_CONFIG\"('a','b',false)")]
    public void StatementsThatCanLeaveTheReadOnlyTransactionNeedApproval(string sql) => Assert.True(SqlSafety.NeedsApproval(sql));
    [Theory]
    [InlineData("SELECT 'COMMIT; SET x' AS text, $$commit$$ AS body -- commit\nFROM t")]
    [InlineData("WITH x AS (SELECT 1) SELECT * FROM x")]
    [InlineData("SELECT start_date, \"end\" FROM t WHERE note = E'it\\'s; commit'")]
    [InlineData("EXPLAIN SELECT 1")]
    [InlineData("SELECT $1::int")]
    public void OrdinaryReadsDoNotNeedApproval(string sql) => Assert.False(SqlSafety.NeedsApproval(sql));
    [Fact] public void CannotSendCommerceTemplatesToAnotherSchema() => Assert.Throws<ArgumentException>(() => Gateway.Compile(Gateway.Monthly, [new("orders", "id", "int4")], false, "finance"));
}
public class LargeSchemaTests
{
    private static List<Column> Wide(int tables) => [.. Enumerable.Range(0, tables).SelectMany(t => Enumerable.Range(0, 12).Select(c => new Column("table_" + t, "column_" + c, "integer")))];
    [Fact] public void SmallSchemasAreSentWhole() => Assert.Contains("column_11", QueryMind.Intelligence.Assistant.SchemaOverview(Wide(3), 8000));
    [Fact]
    public void LargeSchemasBecomeATableListWithinTheLimit()
    {
        var overview = QueryMind.Intelligence.Assistant.SchemaOverview(Wide(300), 8000);
        Assert.True(overview.Length <= 8000);
        Assert.Contains("table_0 (12)", overview);
        Assert.Contains("get_table_details", overview);
    }
    [Fact]
    public void LongToolResultsAreCut()
    {
        var cut = Assert.IsType<string>(QueryMind.Intelligence.Assistant.Bounded(new string('x', 20000), 8000));
        Assert.True(cut.Length <= 8000);
        Assert.Contains("\"truncated\":true", cut);
        Assert.Equal("short", QueryMind.Intelligence.Assistant.Bounded("short", 8000));
    }
}
