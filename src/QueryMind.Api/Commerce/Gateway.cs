using System.Text.RegularExpressions;

namespace QueryMind.Commerce;

public sealed record Relation(string Table, string Column, string Target, string Key);

// Compiles the supported read-only SELECT subset. Input is tokenized and parsed, every identifier is resolved
// against the discovered schema and foreign keys, and the statement is rebuilt from validated parts only.
public static partial class Gateway
{
    public const string Monthly = "SELECT to_char(ordered_on,'YYYY-MM') AS month, sum(net) AS revenue, count(*) AS orders FROM commerce.sales GROUP BY 1 ORDER BY 1";
    public const string Totals = "SELECT sum(net) AS revenue, count(*) AS orders, round(avg(net),2) AS average, sum(refunds) AS refunds FROM commerce.sales";
    public const string Cities = "SELECT c.city, sum(s.net) AS revenue FROM commerce.sales s JOIN commerce.customers c ON c.id=s.customer_id GROUP BY c.city ORDER BY revenue DESC";
    public const string Recent = "SELECT id, ordered_on, customer_id, net FROM commerce.sales ORDER BY id DESC LIMIT 8";
    public static readonly string[] Templates = AnalysisTemplates.Queries.Append(Totals).Distinct().ToArray();
    public const string Grammar = "SELECT item, item... | * FROM commerce.table [alias] [[INNER|LEFT] JOIN commerce.table [alias] ON a.col = b.col]... [WHERE col op value [AND col op value]...] [GROUP BY col, ...] [ORDER BY col_or_alias [ASC|DESC], ...] [LIMIT n]; " +
        "up to 3 joins, and each ON must be a single equality along a foreign key from get_table_relationships; columns may be qualified as alias.col and must be qualified when ambiguous; " +
        "item is col, COUNT(*), COUNT([DISTINCT] col), SUM/AVG([DISTINCT] numeric_col) or MIN/MAX(col), each optionally followed by AS alias; with aggregates or GROUP BY every plain item must be listed in GROUP BY and ORDER BY may use only grouped columns or item aliases; " +
        "op is =, <>, <, <=, >, >= or IS [NOT] NULL; value is a number, a 'text' or 'YYYY-MM-DD' literal without quotes inside, TRUE, FALSE or CURRENT_DATE [- INTERVAL 'n day|week|month|year']. " +
        "No other functions, expressions, OR, HAVING, subqueries or set operations; for those use an exact template from list_sql_templates.";

    private const int MaxJoins = 3, MaxItems = 32, MaxConditions = 5, MaxGroups = 8, MaxKeys = 3;
    private static readonly HashSet<string> Keywords = ["select", "from", "where", "and", "or", "not", "group", "by", "order", "limit", "offset", "fetch", "join", "inner", "left", "right", "full", "outer", "cross", "natural", "using", "lateral", "on", "as", "asc", "desc", "is", "null", "true", "false", "current_date", "interval", "distinct", "all", "having", "window", "union", "except", "intersect", "with", "into", "for", "returning", "case", "when", "then", "else", "end"];
    private static readonly HashSet<string> Aggregates = ["count", "sum", "avg", "min", "max"];
    private static readonly HashSet<string> Numeric = ["smallint", "integer", "bigint", "numeric", "real", "double precision"];
    [GeneratedRegex(@"\A(?<n>[0-9]{1,4})\s+(?<unit>day|week|month|year)s?\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IntervalText();
    [GeneratedRegex(@"\A[a-z][a-z0-9_]{0,62}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SchemaName();

    private static ArgumentException Rejected() => new("sql_rejected");
    private static ArgumentException Unknown() => new("unknown_field");

    private enum Kind { Word, Name, Number, Text, Symbol, End }
    private readonly record struct Token(Kind Kind, string Value);

    private static bool IsIdentifierStart(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or '_';
    private static bool IsIdentifierPart(char c) => IsIdentifierStart(c) || char.IsAsciiDigit(c);
    // Any Unicode letter or digit (for example Turkish names) plus a few separators; never quotes, backslashes or control characters.
    private static bool IsTextCharacter(char c) => char.IsLetterOrDigit(c) || c is ' ' or '_' or '-' or '.' or ':' or '/' or '@';

    private static List<Token> Tokenize(string sql)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            var start = i;
            if (IsIdentifierStart(c))
            {
                while (i < sql.Length && IsIdentifierPart(sql[i])) i++;
                if (i - start > 63) throw Rejected();
                tokens.Add(new(Kind.Word, sql[start..i].ToLowerInvariant()));
            }
            else if (c == '"')
            {
                // Quoted identifiers are accepted only in the canonical lowercase form this compiler emits.
                var end = sql.IndexOf('"', i + 1);
                if (end < 0) throw Rejected();
                var name = sql[(i + 1)..end];
                if (name.Length is 0 or > 63 || !IsIdentifierStart(name[0]) || name.Any(ch => !IsIdentifierPart(ch) || char.IsAsciiLetterUpper(ch))) throw Rejected();
                tokens.Add(new(Kind.Name, name));
                i = end + 1;
            }
            else if (c == '\'')
            {
                // Text literals exclude quotes and backslashes, so they can be emitted unchanged.
                var end = sql.IndexOf('\'', i + 1);
                if (end < 0) throw Rejected();
                var text = sql[(i + 1)..end];
                if (text.Length > 100 || text.Any(ch => !IsTextCharacter(ch))) throw Rejected();
                tokens.Add(new(Kind.Text, text));
                i = end + 1;
            }
            else if (char.IsAsciiDigit(c))
            {
                while (i < sql.Length && char.IsAsciiDigit(sql[i])) i++;
                if (i - start > 15) throw Rejected();
                if (i + 1 < sql.Length && sql[i] == '.' && char.IsAsciiDigit(sql[i + 1]))
                {
                    var fraction = ++i;
                    while (i < sql.Length && char.IsAsciiDigit(sql[i])) i++;
                    if (i - fraction > 6) throw Rejected();
                }
                if (i < sql.Length && IsIdentifierPart(sql[i])) throw Rejected();
                tokens.Add(new(Kind.Number, sql[start..i]));
            }
            else
            {
                var pair = i + 1 < sql.Length ? sql.Substring(i, 2) : "";
                if (pair is "<>" or "!=" or "<=" or ">=") { tokens.Add(new(Kind.Symbol, pair)); i += 2; }
                else if (c is ',' or '(' or ')' or '*' or '.' or '=' or '<' or '>' or '-') { tokens.Add(new(Kind.Symbol, c.ToString())); i++; }
                else throw Rejected();
            }
        }
        tokens.Add(new(Kind.End, ""));
        return tokens;
    }

    private sealed record Ref(string? Qualifier, string Name);
    private sealed record SelectItem(string? Function, bool Distinct, Ref? Argument, string? Alias);
    private sealed record Source(string Table, string Alias);
    private sealed record JoinClause(Source Source, bool Left, Ref First, Ref Second);
    private sealed record Condition(Ref Column, string Operator, string Value);
    private sealed record SortKey(Ref Key, bool Descending);
    private sealed record Query(bool Star, List<SelectItem> Items, List<Source> Sources, List<JoinClause> Joins, List<Condition> Conditions, List<Ref> Groups, List<SortKey> Keys, int? Limit);

    private sealed class Parser(List<Token> tokens, string targetSchema)
    {
        private int position;
        private Token Peek(int ahead = 0) => tokens[Math.Min(position + ahead, tokens.Count - 1)];
        private Token Next() => tokens[position < tokens.Count - 1 ? position++ : position];
        private bool AcceptWord(string word) { if (Peek() is { Kind: Kind.Word } t && t.Value == word) { position++; return true; } return false; }
        private void ExpectWord(string word) { if (!AcceptWord(word)) throw Rejected(); }
        private bool AcceptSymbol(string symbol) { if (Peek() is { Kind: Kind.Symbol } t && t.Value == symbol) { position++; return true; } return false; }
        private void ExpectSymbol(string symbol) { if (!AcceptSymbol(symbol)) throw Rejected(); }
        private bool AtIdentifier(int ahead = 0) => Peek(ahead) is { Kind: Kind.Name } || Peek(ahead) is { Kind: Kind.Word } t && !Keywords.Contains(t.Value);
        private string Identifier() => AtIdentifier() ? Next().Value : throw Rejected();
        private Ref Reference()
        {
            var first = Identifier();
            return AcceptSymbol(".") ? new(first, Identifier()) : new(null, first);
        }
        private string? OptionalAlias() => AcceptWord("as") ? Identifier() : AtIdentifier() ? Identifier() : null;

        public Query Parse()
        {
            ExpectWord("select");
            var star = AcceptSymbol("*");
            var items = new List<SelectItem>();
            if (!star)
                do { items.Add(Item()); if (items.Count > MaxItems) throw Rejected(); } while (AcceptSymbol(","));
            ExpectWord("from");
            var sources = new List<Source> { Table() };
            var joins = new List<JoinClause>();
            while (true)
            {
                bool left;
                if (AcceptWord("left")) { left = true; AcceptWord("outer"); ExpectWord("join"); }
                else if (AcceptWord("inner")) { left = false; ExpectWord("join"); }
                else if (AcceptWord("join")) left = false;
                else break;
                if (joins.Count == MaxJoins) throw Rejected();
                var source = Table();
                ExpectWord("on");
                var first = Reference();
                ExpectSymbol("=");
                joins.Add(new(source, left, first, Reference()));
                sources.Add(source);
            }
            var conditions = new List<Condition>();
            if (AcceptWord("where"))
                do { conditions.Add(Filter()); if (conditions.Count > MaxConditions) throw Rejected(); } while (AcceptWord("and"));
            var groups = new List<Ref>();
            if (AcceptWord("group"))
            {
                ExpectWord("by");
                do { groups.Add(Reference()); if (groups.Count > MaxGroups) throw Rejected(); } while (AcceptSymbol(","));
            }
            var keys = new List<SortKey>();
            if (AcceptWord("order"))
            {
                ExpectWord("by");
                do
                {
                    var key = Reference();
                    var descending = AcceptWord("desc");
                    if (!descending) AcceptWord("asc");
                    keys.Add(new(key, descending));
                    if (keys.Count > MaxKeys) throw Rejected();
                } while (AcceptSymbol(","));
            }
            int? limit = null;
            if (AcceptWord("limit"))
            {
                var t = Next();
                if (t.Kind != Kind.Number || t.Value.Length > 4 || t.Value.Contains('.')) throw Rejected();
                limit = int.Parse(t.Value);
            }
            if (Peek().Kind != Kind.End) throw Rejected();
            return new(star, items, sources, joins, conditions, groups, keys, limit);
        }

        private SelectItem Item()
        {
            if (Peek() is { Kind: Kind.Word } t && Aggregates.Contains(t.Value) && Peek(1) is { Kind: Kind.Symbol, Value: "(" })
            {
                position += 2;
                var function = t.Value;
                if (function == "count" && AcceptSymbol("*")) { ExpectSymbol(")"); return new(function, false, null, OptionalAlias()); }
                var distinct = AcceptWord("distinct");
                var argument = Reference();
                ExpectSymbol(")");
                return new(function, distinct, argument, OptionalAlias());
            }
            var column = Reference();
            return new(null, false, column, OptionalAlias());
        }

        private Source Table()
        {
            var name = Identifier();
            if (AcceptSymbol("."))
            {
                if (name != "commerce" && name != targetSchema) throw Rejected();
                name = Identifier();
            }
            return new(name, OptionalAlias() ?? name);
        }

        private Condition Filter()
        {
            var column = Reference();
            if (AcceptWord("is"))
            {
                var op = AcceptWord("not") ? "IS NOT" : "IS";
                ExpectWord("null");
                return new(column, op, "NULL");
            }
            var symbol = Next();
            if (symbol.Kind != Kind.Symbol || symbol.Value is not ("=" or "<>" or "!=" or "<" or "<=" or ">" or ">=")) throw Rejected();
            var oper = symbol.Value == "!=" ? "<>" : symbol.Value;
            string value;
            if (AcceptWord("true")) value = oper is "=" or "<>" ? "TRUE" : throw Rejected();
            else if (AcceptWord("false")) value = oper is "=" or "<>" ? "FALSE" : throw Rejected();
            else if (AcceptWord("current_date"))
            {
                value = "CURRENT_DATE";
                if (AcceptSymbol("-"))
                {
                    ExpectWord("interval");
                    var text = Next();
                    var m = text.Kind == Kind.Text ? IntervalText().Match(text.Value) : Match.Empty;
                    if (!m.Success) throw Rejected();
                    value += $" - INTERVAL '{int.Parse(m.Groups["n"].Value)} {m.Groups["unit"].Value.ToLowerInvariant()}s'";
                }
            }
            else if (Peek() is { Kind: Kind.Text }) value = $"'{Next().Value}'";
            else if (Peek() is { Kind: Kind.Number }) value = Next().Value;
            else if (Peek() is { Kind: Kind.Symbol, Value: "-" } && Peek(1) is { Kind: Kind.Number }) { position++; value = "-" + Next().Value; }
            else throw Rejected();
            return new(column, oper, value);
        }
    }

    private sealed record Output(string Sql, string Name, (string Source, string Column)? Plain, bool Aggregate, bool Named);

    public static string Compile(string sql, IReadOnlyList<Column> schema, bool allowTemplates = true, string targetSchema = "commerce", IReadOnlyList<Relation>? relations = null)
    {
        if (string.IsNullOrWhiteSpace(sql) || sql.Length > 12000) throw Rejected();
        sql = sql.Trim();
        if (sql.EndsWith(';')) sql = sql[..^1].TrimEnd();
        if (allowTemplates && Templates.Contains(sql)) return sql;
        if (!SchemaName().IsMatch(targetSchema)) throw new ArgumentException("invalid_schema");
        var query = new Parser(Tokenize(sql), targetSchema).Parse();

        var sources = query.Sources;
        if (sources.Select(s => s.Alias).Distinct().Count() != sources.Count) throw Rejected();
        var tables = sources.ToDictionary(s => s.Alias, s => schema.Where(c => c.Table == s.Table).ToArray());
        if (tables.Values.Any(t => t.Length == 0)) throw Unknown();
        var multi = sources.Count > 1;

        // Resolves a column against the first `visible` sources, as PostgreSQL scopes ON clauses.
        (string Source, Column Column) Resolve(Ref r, int visible)
        {
            if (r.Qualifier is { } q)
            {
                var index = sources.FindIndex(s => s.Alias == q);
                if (index < 0 || index >= visible) throw Unknown();
                return (q, tables[q].FirstOrDefault(c => c.Name == r.Name) ?? throw Unknown());
            }
            var matches = sources.Take(visible).Select(s => (s.Alias, Column: tables[s.Alias].FirstOrDefault(c => c.Name == r.Name))).Where(x => x.Column is not null).ToList();
            return matches.Count switch { 0 => throw Unknown(), 1 => (matches[0].Alias, matches[0].Column!), _ => throw Rejected() };
        }
        string Render((string Source, Column Column) c) => multi ? $"\"{c.Source}\".\"{c.Column.Name}\"" : $"\"{c.Column.Name}\"";
        string From(Source s) => multi ? $"{targetSchema}.\"{s.Table}\" AS \"{s.Alias}\"" : $"{targetSchema}.\"{s.Table}\"";

        var joins = new List<string>();
        for (var j = 0; j < query.Joins.Count; j++)
        {
            if (relations is null) throw Rejected();
            var join = query.Joins[j];
            var first = Resolve(join.First, j + 2);
            var second = Resolve(join.Second, j + 2);
            // One side must be the newly joined table and the other an earlier one, connected by a declared foreign key.
            if ((first.Source == join.Source.Alias) == (second.Source == join.Source.Alias)) throw Rejected();
            var a = (Table: sources.First(s => s.Alias == first.Source).Table, first.Column.Name);
            var b = (Table: sources.First(s => s.Alias == second.Source).Table, second.Column.Name);
            if (!relations.Any(r => r.Table == a.Table && r.Column == a.Name && r.Target == b.Table && r.Key == b.Name ||
                                    r.Table == b.Table && r.Column == b.Name && r.Target == a.Table && r.Key == a.Name)) throw Rejected();
            joins.Add($" {(join.Left ? "LEFT JOIN" : "JOIN")} {From(join.Source)} ON {Render(first)} = {Render(second)}");
        }

        var all = sources.Count;
        var outputs = new List<Output>();
        if (query.Star)
            foreach (var s in sources)
                foreach (var c in tables[s.Alias])
                    outputs.Add(new(Render((s.Alias, c)), c.Name, (s.Alias, c.Name), false, false));
        foreach (var item in query.Items)
        {
            if (item.Function is null)
            {
                var c = Resolve(item.Argument!, all);
                outputs.Add(new(Render(c), item.Alias ?? c.Column.Name, (c.Source, c.Column.Name), false, item.Alias is not null));
                continue;
            }
            if (item.Argument is null) { outputs.Add(new("count(*)", item.Alias ?? "count", null, true, true)); continue; }
            var arg = Resolve(item.Argument, all);
            if (item.Function is "sum" or "avg" && !Numeric.Contains(arg.Column.Type)) throw Rejected();
            outputs.Add(new($"{item.Function}({(item.Distinct ? "DISTINCT " : "")}{Render(arg)})", item.Alias ?? $"{item.Function}_{arg.Column.Name}", null, true, true));
        }
        if (outputs.Count > MaxItems) throw Rejected();
        // Unnamed plain columns that share a name (for example two joined ids) are renamed after their table alias.
        outputs = outputs.Select(o => !o.Named && outputs.Count(x => x.Name == o.Name) > 1 ? o with { Name = $"{o.Plain!.Value.Source}_{o.Name}" } : o).ToList();
        if (outputs.Select(o => o.Name).Distinct().Count() != outputs.Count) throw Rejected();
        string Item(Output o) => o.Aggregate ? $"{o.Sql} AS \"{o.Name}\"" : o.Name == o.Plain!.Value.Column ? o.Sql : $"{o.Sql} AS \"{o.Name}\"";

        var groups = query.Groups.Select(g => Resolve(g, all)).DistinctBy(g => (g.Source, g.Column.Name)).ToList();
        bool Grouped((string Source, string Column) c) => groups.Any(g => g.Source == c.Source && g.Column.Name == c.Column);
        var aggregating = groups.Count > 0 || outputs.Any(o => o.Aggregate);
        if (aggregating && (query.Star || outputs.Any(o => !o.Aggregate && !Grouped(o.Plain!.Value)))) throw Rejected();

        var keys = new List<string>();
        foreach (var key in query.Keys)
        {
            string target;
            // An unqualified output name wins over a table column, as in PostgreSQL.
            if (key.Key.Qualifier is null && outputs.Any(o => o.Name == key.Key.Name)) target = $"\"{key.Key.Name}\"";
            else
            {
                var c = Resolve(key.Key, all);
                if (aggregating && !Grouped((c.Source, c.Column.Name))) throw Rejected();
                target = Render(c);
            }
            keys.Add($"{target} {(key.Descending ? "DESC" : "ASC")}");
        }

        var conditions = query.Conditions.Select(c => $"{Render(Resolve(c.Column, all))} {c.Operator} {c.Value}").ToList();
        var where = conditions.Count == 0 ? "" : " WHERE " + string.Join(" AND ", conditions);
        var group = groups.Count == 0 ? "" : " GROUP BY " + string.Join(", ", groups.Select(Render));
        var order = keys.Count == 0 ? "" : " ORDER BY " + string.Join(", ", keys);
        var limit = Math.Min(1000, query.Limit ?? 100);
        return $"SELECT {string.Join(", ", outputs.Select(Item))} FROM {From(sources[0])}{string.Concat(joins)}{where}{group}{order} LIMIT {limit}";
    }
}
