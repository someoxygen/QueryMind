using QueryMind.Intelligence;
namespace QueryMind.Tests;

public class ChunkTests
{
    [Fact]
    public void LongUnbrokenMarkdownIsBoundedAndTailSurvives()
    {
        var chunks = KnowledgeIngestion.Chunks(new string('x', 1900) + "tail").ToList();
        Assert.All(chunks, c => Assert.InRange(c.Length, 1, 700)); Assert.EndsWith("tail", chunks.Last());
        Assert.Equal(chunks[0][^80..], chunks[1][..80]);
    }
}
