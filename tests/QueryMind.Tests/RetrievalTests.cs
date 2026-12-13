using QueryMind.Intelligence;
namespace QueryMind.Tests;

public class ValueHintTests
{
    static readonly Dictionary<string, string[]> Columns = new() { ["customers.city"] = ["Istanbul", "Ankara", "London"], ["orders.status"] = ["completed", "cancelled"], ["payments.method"] = ["Card"] };
    [Theory]
    [InlineData("İstanbul'daki müşterilerin siparişleri", "customers.city = 'Istanbul'")]
    [InlineData("ISTANBUL siparişleri", "customers.city = 'Istanbul'")]
    [InlineData("Ankarada kaç sipariş var", "customers.city = 'Ankara'")]
    [InlineData("show cancelled orders", "orders.status = 'cancelled'")]
    public void NamesStoredValuesAcrossCaseAccentsAndSuffixes(string question, string expected) => Assert.Contains(expected, ValueHints.Match(question, Columns));
    [Theory]
    [InlineData("Son 1 yılın siparişleri")]
    [InlineData("Londra müşterileri")]
    [InlineData("car sales")]
    public void IgnoresUnrelatedWords(string question) => Assert.Empty(ValueHints.Match(question, Columns));
    [Fact] public void QuotesValuesForSql() => Assert.Equal(["t.c = 'O''Brien'"], ValueHints.Match("o'brien orders", new Dictionary<string, string[]> { ["t.c"] = ["O'Brien"] }));
}

public class RetrievalTests
{
    [Fact]
    public void BothChannelsContributeToRankWithoutDuplicateCitations()
    {
        var a = new Citation(Guid.NewGuid(), "Revenue", "A"); var b = new Citation(Guid.NewGuid(), "Sales", "B"); var c = new Citation(Guid.NewGuid(), "Orders", "C");
        var fused = SemanticSearch.Fuse([a, b], [c, b]);
        Assert.Equal(b, fused.First()); Assert.Equal(3, fused.Count);
    }
}
