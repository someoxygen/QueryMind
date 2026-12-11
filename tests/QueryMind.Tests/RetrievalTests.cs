using QueryMind.Intelligence;
namespace QueryMind.Tests;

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
