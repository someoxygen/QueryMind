using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
namespace QueryMind.Intelligence;

public sealed class QuotaException : Exception;
public sealed class ProviderQuotaException : Exception;
public sealed class Quota(Store store, IConfiguration config)
{
    // Rough token estimate for serialized prompt text; providers count roughly four characters per token.
    // The reservation is replaced by the provider's reported count once the call returns.
    public static int EstimateTokens(int characters) => characters / 4 + 1;

    public async Task<Usage> Reserve(Guid workspace, string user, ApprovedModel model, CancellationToken ct, int reservedTokens = 2048)
    {
        // A per-minute window frees up within a minute, so waiting briefly is better than failing the whole question.
        var waitLimit = DateTime.UtcNow.AddSeconds(Math.Clamp(config.GetValue("AI_MAX_QUOTA_WAIT_SECONDS", 65), 0, 120));
        while (true)
        {
            var wait = await TryReserve(workspace, user, model, reservedTokens, ct);
            if (wait.Usage != null) return wait.Usage;
            if (DateTime.UtcNow + wait.Delay > waitLimit) throw new ProviderQuotaException();
            await Task.Delay(wait.Delay, ct);
        }
    }

    private async Task<(Usage? Usage, TimeSpan Delay)> TryReserve(Guid workspace, string user, ApprovedModel model, int reservedTokens, CancellationToken ct)
    {
        var day = DateTime.UtcNow.Date;
        await using var tx = await store.Database.BeginTransactionAsync(ct);
        await store.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(78214357)", ct);
        var today = store.Usage.Where(x => x.At >= day);
        if (await store.ProviderSwitches.AnyAsync(p => p.Id == model.Provider && !p.Enabled, ct)) throw new ProviderQuotaException();
        if (await today.CountAsync(ct) >= config.GetValue("AI_MAX_GLOBAL_REQUESTS_PER_DAY", 50) || await today.CountAsync(x => x.UserId == user, ct) >= config.GetValue("AI_MAX_USER_REQUESTS_PER_DAY", 10)) throw new QuotaException();
        var provider = today.Where(x => x.Provider == model.Provider && x.Model == model.Model);
        var now = DateTime.UtcNow;
        var minute = now.AddMinutes(-1);
        var recent = store.Usage.Where(x => x.Provider == model.Provider && x.Model == model.Model && x.At >= minute);
        async Task<bool> OverBudget(IQueryable<Usage> window, string requests, string tokens)
        {
            var requestCap = config.GetValue<int?>(model.Provider + requests);
            var tokenCap = config.GetValue<long?>(model.Provider + tokens);
            if (tokenCap.HasValue && reservedTokens > tokenCap.Value) throw new ProviderQuotaException();
            return requestCap.HasValue && await window.CountAsync(ct) >= requestCap.Value ||
                tokenCap.HasValue && (await window.SumAsync(x => (long?)(x.Tokens > 0 ? x.Tokens : x.ReservedTokens), ct) ?? 0) + reservedTokens > tokenCap.Value;
        }
        if (await OverBudget(provider, "_MAX_REQUESTS_DAY", "_MAX_TOKENS_DAY")) throw new ProviderQuotaException();
        if (await OverBudget(recent, "_MAX_REQUESTS_MINUTE", "_MAX_TOKENS_MINUTE"))
        {
            var oldest = await recent.MinAsync(x => (DateTime?)x.At, ct) ?? now;
            var delay = oldest.AddMinutes(1) - now + TimeSpan.FromMilliseconds(250);
            return (null, delay < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : delay);
        }
        var usage = new Usage { WorkspaceId = workspace, UserId = user, Provider = model.Provider, Model = model.Model, ReservedTokens = reservedTokens };
        store.Add(usage); await store.SaveChangesAsync(ct); await tx.CommitAsync(ct); return (usage, TimeSpan.Zero);
    }
}
