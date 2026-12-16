using QueryMind.Intelligence;
namespace QueryMind.Tests;

public class CacheTests
{
    [Fact]
    public void AnswerCacheSeparatesWorkspaceUserAndModel()
    {
        var model = new ApprovedModel("fixture", "one", "unused", new("https://example.invalid"));
        var w = Guid.NewGuid();
        string Key(Guid workspace, string user, ApprovedModel m) => AnswerCache.Key(workspace, user, m, "revenue", [], [], null);
        Assert.NotEqual(Key(w, "u", model), Key(Guid.NewGuid(), "u", model));
        Assert.NotEqual(Key(w, "u", model), Key(w, "v", model));
        Assert.NotEqual(Key(w, "u", model), Key(w, "u", model with { Model = "two" }));
    }

    [Fact]
    public async Task IndexSignalWakesOnceForQueuedJobsAndOtherwiseWaits()
    {
        var signal = new IndexSignal();
        Assert.False(await signal.Wait(TimeSpan.FromMilliseconds(20), CancellationToken.None));
        signal.Notify(); signal.Notify();
        Assert.True(await signal.Wait(TimeSpan.Zero, CancellationToken.None));
        Assert.False(await signal.Wait(TimeSpan.FromMilliseconds(20), CancellationToken.None));
    }
}
