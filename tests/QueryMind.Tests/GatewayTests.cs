using QueryMind.Commerce;
using QueryMind.Intelligence;
using Microsoft.Extensions.Configuration;
namespace QueryMind.Tests;

public class GatewayTests
{
    static readonly Column[] Schema = [new("orders", "id", "integer"), new("orders", "status", "text"), new("orders", "created_on", "date"), new("orders", "customer_id", "integer"), new("orders", "net", "numeric")];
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
    [InlineData("SELECT * FROM orders WHERE secret = 1")]
    [InlineData("SELECT * FROM orders WHERE id = 1 OR 1 = 1")]
    [InlineData("SELECT * FROM orders WHERE status = 'a' || 'b'")]
    [InlineData("SELECT * FROM orders WHERE status = 'it''s'")]
    [InlineData("SELECT * FROM orders WHERE status = 'a\\'")]
    [InlineData("SELECT * FROM orders WHERE id = (SELECT 1)")]
    [InlineData("SELECT * FROM orders WHERE id IS 1")]
    [InlineData("SELECT * FROM orders WHERE id = NULL")]
    [InlineData("SELECT * FROM orders WHERE created_on >= CURRENT_DATE - INTERVAL '1 century'")]
    [InlineData("SELECT * FROM orders WHERE id = 1; DROP TABLE orders")]
    [InlineData("SELECT * FROM orders WHERE status = 'a’b'")]
    [InlineData("SELECT * FROM orders WHERE status = 'a\nb'")]
    [InlineData("SELECT * FROM orders WHERE status = 'a\"b'")]
    [InlineData("SELECT status, count(*) FROM orders")]
    [InlineData("SELECT * FROM orders GROUP BY status")]
    [InlineData("SELECT count(*) FROM orders GROUP BY secret")]
    [InlineData("SELECT sum(status) FROM orders")]
    [InlineData("SELECT avg(created_on) FROM orders")]
    [InlineData("SELECT sum(*) FROM orders")]
    [InlineData("SELECT count(secret) FROM orders")]
    [InlineData("SELECT count(*) FROM pg_catalog.pg_class")]
    [InlineData("SELECT count(*) FROM secrets")]
    [InlineData("SELECT count(id + 1) FROM orders")]
    [InlineData("SELECT count(pg_sleep(3)) FROM orders")]
    [InlineData("SELECT string_agg(status) FROM orders")]
    [InlineData("SELECT status, count(*) FROM orders GROUP BY status HAVING count(*) > 1")]
    [InlineData("SELECT status, count(*) FROM orders GROUP BY status ORDER BY id")]
    [InlineData("SELECT count(*) AS n, count(id) AS n FROM orders")]
    [InlineData("SELECT count(*) AS \"X Y\" FROM orders")]
    [InlineData("SELECT count(*) AS n FROM orders ORDER BY missing")]
    public void RejectsUnsupportedStatements(string sql) => Assert.Throws<ArgumentException>(() => Gateway.Compile(sql, Schema));
    [Theory]
    [InlineData("select id from orders where created_on >= current_date - interval '1 year' and status != 'cancelled' order by created_on desc limit 50",
        "SELECT \"id\" FROM commerce.\"orders\" WHERE \"created_on\" >= CURRENT_DATE - INTERVAL '1 years' AND \"status\" <> 'cancelled' ORDER BY \"created_on\" DESC LIMIT 50")]
    [InlineData("SELECT * FROM commerce.orders WHERE id>10 AND status IS NOT NULL AND created_on < '2026-01-01'",
        "SELECT \"id\", \"status\", \"created_on\", \"customer_id\", \"net\" FROM commerce.\"orders\" WHERE \"id\" > 10 AND \"status\" IS NOT NULL AND \"created_on\" < '2026-01-01' LIMIT 100")]
    public void CompilesConstrainedFilters(string sql, string expected) => Assert.Equal(expected, Gateway.Compile(sql, Schema));
    [Theory]
    [InlineData("SELECT COUNT(DISTINCT customer_id) AS customers FROM commerce.orders WHERE created_on >= CURRENT_DATE - INTERVAL '1 year'",
        "SELECT count(DISTINCT \"customer_id\") AS \"customers\" FROM commerce.\"orders\" WHERE \"created_on\" >= CURRENT_DATE - INTERVAL '1 years' LIMIT 100")]
    [InlineData("select status, count(*), sum(net) as revenue, avg(net), min(created_on), max(id) from orders where status <> 'cancelled' group by status order by revenue desc, status limit 10",
        "SELECT \"status\", count(*) AS \"count\", sum(\"net\") AS \"revenue\", avg(\"net\") AS \"avg_net\", min(\"created_on\") AS \"min_created_on\", max(\"id\") AS \"max_id\" FROM commerce.\"orders\" WHERE \"status\" <> 'cancelled' GROUP BY \"status\" ORDER BY \"revenue\" DESC, \"status\" ASC LIMIT 10")]
    [InlineData("SELECT customer_id AS customer, count(*) AS orders FROM orders GROUP BY customer_id ORDER BY orders DESC",
        "SELECT \"customer_id\" AS \"customer\", count(*) AS \"orders\" FROM commerce.\"orders\" GROUP BY \"customer_id\" ORDER BY \"orders\" DESC LIMIT 100")]
    [InlineData("SELECT id FROM orders WHERE status = 'İstanbul Şişli ğüöç'",
        "SELECT \"id\" FROM commerce.\"orders\" WHERE \"status\" = 'İstanbul Şişli ğüöç' LIMIT 100")]
    [InlineData("SELECT status FROM orders GROUP BY status",
        "SELECT \"status\" FROM commerce.\"orders\" GROUP BY \"status\" LIMIT 100")]
    public void CompilesAggregates(string sql, string expected) => Assert.Equal(expected, Gateway.Compile(sql, Schema));
    static readonly Column[] Joined = [.. Schema, new("customers", "id", "integer"), new("customers", "name", "text"), new("customers", "city", "text"), new("customers", "segment_id", "integer"), new("segments", "id", "integer"), new("segments", "label", "text"), new("notes", "id", "integer"), new("notes", "order_id", "integer")];
    static readonly Relation[] Keys = [new("orders", "customer_id", "customers", "id"), new("customers", "segment_id", "segments", "id")];
    [Theory]
    [InlineData("SELECT c.name, sum(o.net) AS spending FROM commerce.orders o JOIN commerce.customers c ON o.customer_id = c.id GROUP BY c.id, c.name ORDER BY spending DESC LIMIT 5",
        "SELECT \"c\".\"name\", sum(\"o\".\"net\") AS \"spending\" FROM commerce.\"orders\" AS \"o\" JOIN commerce.\"customers\" AS \"c\" ON \"o\".\"customer_id\" = \"c\".\"id\" GROUP BY \"c\".\"id\", \"c\".\"name\" ORDER BY \"spending\" DESC LIMIT 5")]
    [InlineData("select city, count(*) as orders from orders inner join customers on customers.id = orders.customer_id where status <> 'cancelled' group by city order by orders desc",
        "SELECT \"customers\".\"city\", count(*) AS \"orders\" FROM commerce.\"orders\" AS \"orders\" JOIN commerce.\"customers\" AS \"customers\" ON \"customers\".\"id\" = \"orders\".\"customer_id\" WHERE \"orders\".\"status\" <> 'cancelled' GROUP BY \"customers\".\"city\" ORDER BY \"orders\" DESC LIMIT 100")]
    [InlineData("SELECT o.id, c.id, s.label FROM orders AS o LEFT OUTER JOIN customers AS c ON c.id = o.customer_id LEFT JOIN segments s ON s.id = c.segment_id ORDER BY o.id DESC LIMIT 20",
        "SELECT \"o\".\"id\" AS \"o_id\", \"c\".\"id\" AS \"c_id\", \"s\".\"label\" FROM commerce.\"orders\" AS \"o\" LEFT JOIN commerce.\"customers\" AS \"c\" ON \"c\".\"id\" = \"o\".\"customer_id\" LEFT JOIN commerce.\"segments\" AS \"s\" ON \"s\".\"id\" = \"c\".\"segment_id\" ORDER BY \"o\".\"id\" DESC LIMIT 20")]
    public void CompilesForeignKeyJoins(string sql, string expected) => Assert.Equal(expected, Gateway.Compile(sql, Joined, relations: Keys));
    [Theory]
    [InlineData("SELECT o.id FROM orders o JOIN customers c ON o.id = c.id")]
    [InlineData("SELECT o.id FROM orders o JOIN notes n ON n.order_id = o.id")]
    [InlineData("SELECT o.id FROM orders o JOIN customers c ON c.id = o.customer_id AND c.city = 'x'")]
    [InlineData("SELECT o.id FROM orders o JOIN customers c ON c.id = o.customer_id OR 1 = 1")]
    [InlineData("SELECT o.id FROM orders o JOIN customers c ON c.id > o.customer_id")]
    [InlineData("SELECT o.id FROM orders o CROSS JOIN customers c")]
    [InlineData("SELECT o.id FROM orders o, customers c")]
    [InlineData("SELECT o.id FROM orders o JOIN customers c USING (id)")]
    [InlineData("SELECT o.id FROM orders o NATURAL JOIN customers c")]
    [InlineData("SELECT o.id FROM orders o RIGHT JOIN customers c ON c.id = o.customer_id")]
    [InlineData("SELECT id FROM orders o JOIN customers c ON c.id = o.customer_id")]
    [InlineData("SELECT o.id FROM orders o JOIN customers o ON o.id = o.customer_id")]
    [InlineData("SELECT o.id FROM orders o JOIN customers c ON c.id = s.id JOIN segments s ON s.id = c.segment_id")]
    [InlineData("SELECT x.id FROM orders o JOIN customers c ON c.id = o.customer_id")]
    [InlineData("SELECT o.id FROM orders o JOIN pg_catalog.pg_class c ON c.id = o.customer_id")]
    [InlineData("SELECT o.id FROM orders o JOIN (SELECT id FROM customers) c ON c.id = o.customer_id")]
    [InlineData("SELECT o.id FROM orders o JOIN customers c ON c.id = o.customer_id JOIN customers c2 ON c2.id = o.customer_id JOIN customers c3 ON c3.id = o.customer_id JOIN customers c4 ON c4.id = o.customer_id")]
    [InlineData("SELECT c.city, o.status, count(*) FROM orders o JOIN customers c ON c.id = o.customer_id GROUP BY c.city")]
    [InlineData("SELECT o.id FROM orders o UNION SELECT c.id FROM customers c")]
    public void RejectsUnsafeJoins(string sql) => Assert.Throws<ArgumentException>(() => Gateway.Compile(sql, Joined, relations: Keys));
    [Fact] public void RejectsJoinsWithoutForeignKeys() => Assert.Throws<ArgumentException>(() => Gateway.Compile("SELECT o.id FROM orders o JOIN customers c ON c.id = o.customer_id", Joined));
    [Theory]
    [InlineData("select id, status from orders where created_on >= current_date - interval '30 days' order by id")]
    [InlineData("select status, count(distinct customer_id) as customers, sum(net) from orders group by status order by customers desc")]
    [InlineData("SELECT c.city, s.label, count(*) FROM orders o JOIN customers c ON c.id = o.customer_id LEFT JOIN segments s ON s.id = c.segment_id WHERE o.created_on >= CURRENT_DATE - INTERVAL '1 year' AND o.net > -5.5 GROUP BY c.city, s.label ORDER BY count DESC, c.city")]
    [InlineData("SELECT * FROM orders o JOIN customers c ON c.id = o.customer_id")]
    public void AcceptsItsOwnCanonicalOutput(string sql)
    {
        var once = Gateway.Compile(sql, Joined, relations: Keys);
        Assert.Equal(once, Gateway.Compile(once, Joined, relations: Keys));
    }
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
