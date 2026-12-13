using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace QueryMind.Intelligence;

// Finds stored categorical values that the question names, so the model writes 'Istanbul' when the user typed "İstanbul'daki".
// Runs entirely in the application: the database values are never sent to an embedding service.
public static partial class ValueHints
{
    [GeneratedRegex(@"\p{L}[\p{L}\p{N}]*")]
    private static partial Regex Word();
    // Case- and accent-insensitive form that also treats the Turkish dotted and dotless i as i.
    public static string Fold(string text)
    {
        var decomposed = text.Replace('İ', 'I').Replace('ı', 'i').ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var folded = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) folded.Append(c);
        return folded.ToString().Normalize(NormalizationForm.FormC);
    }
    public static List<string> Match(string question, IReadOnlyDictionary<string, string[]> columns, int take = 10)
    {
        var words = Word().Matches(Fold(question)).Select(m => m.Value).ToHashSet();
        if (words.Count == 0) return [];
        var hints = new List<string>();
        foreach (var (column, values) in columns)
            foreach (var value in values)
            {
                var parts = Word().Matches(Fold(value)).Select(m => m.Value).ToArray();
                if (parts.Length == 0 || parts.Sum(p => p.Length) < 3) continue;
                // Every word of the value must appear; a question word may carry a suffix ("ankarada" names "Ankara").
                var named = parts.All(p => words.Any(w => w == p || p.Length >= 4 && w.StartsWith(p, StringComparison.Ordinal)));
                if (named) hints.Add($"{column} = '{value.Replace("'", "''")}'");
                if (hints.Count == take) return hints;
            }
        return hints;
    }
}
