using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using QueryMind.Commerce;
namespace QueryMind.Intelligence;

public sealed record CachedAnswer(string Answer, string? Sql, Citation[] Sources);
public sealed class AnswerCache(IMemoryCache memory)
{
    public static string Key(Guid workspace, string user, ApprovedModel model, string question, List<Column> schema, IEnumerable<Citation> sources, DateTime? latestAsset)
    {
        var data = JsonSerializer.Serialize(new { workspace, user, connection = "synthetic-commerce", prompt = 2, model.Provider, model.Model, question = question.Trim().Normalize(), schema, sources, latestAsset });
        return "answer:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data)));
    }
    public CachedAnswer? Read(string key) => memory.Get<CachedAnswer>(key);
    public void Write(string key, CachedAnswer value) => memory.Set(key, value, TimeSpan.FromMinutes(5));
}
