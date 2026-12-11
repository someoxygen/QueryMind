using Microsoft.EntityFrameworkCore;
using QueryMind.Data;
namespace QueryMind.Intelligence;

public sealed class QuotaException : Exception;
public sealed class ProviderQuotaException : Exception;
public sealed class Quota(Store store, IConfiguration config)
{
    public async Task<Usage> Reserve(Guid workspace, string user, ApprovedModel model, CancellationToken ct, int reservedTokens = 2048)
    {
        var day = DateTime.UtcNow.Date;
        await using var tx = await store.Database.BeginTransactionAsync(ct);
        await store.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(78214357)", ct);
        var today = store.Usage.Where(x => x.At >= day);
        if (await store.ProviderSwitches.AnyAsync(p => p.Id == model.Provider && !p.Enabled, ct)) throw new ProviderQuotaException();
        if (await today.CountAsync(ct) >= config.GetValue("AI_MAX_GLOBAL_REQUESTS_PER_DAY", 50) || await today.CountAsync(x => x.UserId == user, ct) >= config.GetValue("AI_MAX_USER_REQUESTS_PER_DAY", 10)) throw new QuotaException();
        var provider = today.Where(x => x.Provider == model.Provider && x.Model == model.Model);
        var minute = DateTime.UtcNow.AddMinutes(-1);
        var recent = store.Usage.Where(x => x.Provider == model.Provider && x.Model == model.Model && x.At >= minute);
        async Task<bool> OverBudget(IQueryable<Usage> window, string requests, string tokens)
        {
            var requestCap = config.GetValue<int?>(model.Provider + requests);
            var tokenCap = config.GetValue<long?>(model.Provider + tokens);
            return requestCap.HasValue && await window.CountAsync(ct) >= requestCap.Value ||
                tokenCap.HasValue && (await window.SumAsync(x => (long?)(x.Tokens > 0 ? x.Tokens : x.ReservedTokens), ct) ?? 0) + reservedTokens > tokenCap.Value;
        }
        if (await OverBudget(provider, "_MAX_REQUESTS_DAY", "_MAX_TOKENS_DAY") || await OverBudget(recent, "_MAX_REQUESTS_MINUTE", "_MAX_TOKENS_MINUTE"))
            throw new ProviderQuotaException();
        var usage = new Usage { WorkspaceId = workspace, UserId = user, Provider = model.Provider, Model = model.Model, ReservedTokens = reservedTokens };
        store.Add(usage); await store.SaveChangesAsync(ct); await tx.CommitAsync(ct); return usage;
    }
}
