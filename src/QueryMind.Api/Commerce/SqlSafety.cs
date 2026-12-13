namespace QueryMind.Commerce;

// A connected database is used with the user's own login, which can usually write. The read path runs in a READ ONLY
// transaction, which PostgreSQL enforces for every statement inside it; these checks find statements that could leave or
// loosen that transaction (COMMIT, SET, set_config…) or act outside it (COPY … PROGRAM, dblink, file and large-object
// functions). Such SQL is treated as a change, so it runs only after the user confirms it.
public static class SqlSafety
{
    private static readonly HashSet<string> Leading = ["commit", "rollback", "end", "abort", "begin", "start", "prepare", "set", "reset", "discard", "copy", "do", "call", "load", "listen", "checkpoint", "vacuum", "security", "lock"];
    private static readonly HashSet<string> Anywhere = ["set_config", "dblink", "dblink_exec", "dblink_connect", "dblink_connect_u", "dblink_send_query", "pg_terminate_backend", "pg_cancel_backend", "pg_reload_conf", "pg_rotate_logfile",
        "lo_export", "lo_import", "lo_unlink", "pg_file_write", "pg_file_rename", "pg_file_unlink", "pg_logdir_ls", "pg_promote", "pg_switch_wal", "pg_create_restore_point", "pg_replication_origin_create", "pg_drop_replication_slot", "pg_create_logical_replication_slot", "pg_create_physical_replication_slot"];
    public static bool NeedsApproval(string sql)
    {
        foreach (var words in Statements(sql))
        {
            if (words.Count > 0 && Leading.Contains(words[0])) return true;
            if (words.Any(Anywhere.Contains)) return true;
        }
        return false;
    }
    // Splits SQL into statements of lower-case words, skipping comments, string literals, quoted identifiers and dollar-quoted bodies.
    public static List<List<string>> Statements(string sql)
    {
        var all = new List<List<string>>(); var current = new List<string>();
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            if (c == '-' && i + 1 < sql.Length && sql[i + 1] == '-') { while (i < sql.Length && sql[i] != '\n') i++; continue; }
            if (c == '/' && i + 1 < sql.Length && sql[i + 1] == '*')
            {
                var depth = 0;
                while (i < sql.Length)
                {
                    if (sql[i] == '/' && i + 1 < sql.Length && sql[i + 1] == '*') { depth++; i += 2; }
                    else if (sql[i] == '*' && i + 1 < sql.Length && sql[i + 1] == '/') { depth--; i += 2; if (depth == 0) break; }
                    else i++;
                }
                continue;
            }
            if (c == '\'')
            {
                var escapes = i > 0 && (sql[i - 1] is 'e' or 'E') && (i < 2 || !char.IsLetterOrDigit(sql[i - 2]));
                i++;
                while (i < sql.Length)
                {
                    if (escapes && sql[i] == '\\') { i += 2; continue; }
                    if (sql[i] == '\'') { if (i + 1 < sql.Length && sql[i + 1] == '\'') { i += 2; continue; } break; }
                    i++;
                }
                i++; continue;
            }
            if (c == '"')
            {
                var start = ++i;
                while (i < sql.Length && !(sql[i] == '"' && !(i + 1 < sql.Length && sql[i + 1] == '"'))) i += sql[i] == '"' ? 2 : 1;
                current.Add(sql[start..Math.Min(i, sql.Length)].Replace("\"\"", "\"").ToLowerInvariant());
                i++; continue;
            }
            if (c == '$')
            {
                var end = i + 1;
                while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] == '_')) end++;
                if (end < sql.Length && sql[end] == '$' && (end == i + 1 || !char.IsDigit(sql[i + 1])))
                {
                    var tag = sql[i..(end + 1)];
                    var close = sql.IndexOf(tag, end + 1, StringComparison.Ordinal);
                    i = close < 0 ? sql.Length : close + tag.Length;
                    continue;
                }
                i++; continue;
            }
            if (c == ';') { if (current.Count > 0) all.Add(current); current = []; i++; continue; }
            if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] is '_' or '$')) i++;
                current.Add(sql[start..i].ToLowerInvariant());
                continue;
            }
            i++;
        }
        if (current.Count > 0) all.Add(current);
        return all;
    }
}
