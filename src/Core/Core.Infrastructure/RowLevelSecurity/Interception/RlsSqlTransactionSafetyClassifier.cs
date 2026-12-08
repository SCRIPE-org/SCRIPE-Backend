namespace Core.Infrastructure.RowLevelSecurity.Interception;

/// <summary>
/// Classifies PostgreSQL statements that cannot legally execute inside a transaction block
/// (such as <c>VACUUM</c>, <c>CREATE/DROP DATABASE</c>, <c>ALTER SYSTEM</c>, and <c>* CONCURRENTLY</c>).
/// </summary>
internal static class RlsSqlTransactionSafetyClassifier
{
    public static bool CannotWrapInPostgreSqlTransaction(string? commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText))
            return false;

        var tokens = ReadLeadingSqlKeywords(commandText, maxTokens: 5);
        if (tokens.Count == 0)
            return false;

        var first = tokens[0];
        if (first.Equals("VACUUM", StringComparison.OrdinalIgnoreCase))
            return true;

        if (
            tokens.Count >= 2
            && (
                (
                    first.Equals("CREATE", StringComparison.OrdinalIgnoreCase)
                    && tokens[1].Equals("DATABASE", StringComparison.OrdinalIgnoreCase)
                )
                || (
                    first.Equals("DROP", StringComparison.OrdinalIgnoreCase)
                    && tokens[1].Equals("DATABASE", StringComparison.OrdinalIgnoreCase)
                )
                || (
                    first.Equals("ALTER", StringComparison.OrdinalIgnoreCase)
                    && tokens[1].Equals("SYSTEM", StringComparison.OrdinalIgnoreCase)
                )
            )
        )
        {
            return true;
        }

        // CREATE [UNIQUE] INDEX CONCURRENTLY ...
        if (
            first.Equals("CREATE", StringComparison.OrdinalIgnoreCase)
            && (
                (
                    tokens.Count >= 3
                    && tokens[1].Equals("INDEX", StringComparison.OrdinalIgnoreCase)
                    && tokens[2].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
                )
                || (
                    tokens.Count >= 4
                    && tokens[1].Equals("UNIQUE", StringComparison.OrdinalIgnoreCase)
                    && tokens[2].Equals("INDEX", StringComparison.OrdinalIgnoreCase)
                    && tokens[3].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
                )
            )
        )
        {
            return true;
        }

        // DROP INDEX CONCURRENTLY ...
        if (
            first.Equals("DROP", StringComparison.OrdinalIgnoreCase)
            && tokens.Count >= 3
            && tokens[1].Equals("INDEX", StringComparison.OrdinalIgnoreCase)
            && tokens[2].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        // REFRESH MATERIALIZED VIEW CONCURRENTLY ...
        if (
            first.Equals("REFRESH", StringComparison.OrdinalIgnoreCase)
            && tokens.Count >= 4
            && tokens[1].Equals("MATERIALIZED", StringComparison.OrdinalIgnoreCase)
            && tokens[2].Equals("VIEW", StringComparison.OrdinalIgnoreCase)
            && tokens[3].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        // REINDEX [(...)] {INDEX|TABLE|SCHEMA|DATABASE|SYSTEM} CONCURRENTLY ...
        return first.Equals("REINDEX", StringComparison.OrdinalIgnoreCase)
            && tokens
                .Skip(1)
                .Any(t => t.Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> ReadLeadingSqlKeywords(string sql, int maxTokens)
    {
        var tokens = new List<string>(maxTokens);
        var i = 0;
        var len = sql.Length;

        while (i < len && tokens.Count < maxTokens)
        {
            while (i < len)
            {
                if (char.IsWhiteSpace(sql[i]))
                {
                    i++;
                    continue;
                }

                if (i + 1 < len && sql[i] == '-' && sql[i + 1] == '-')
                {
                    i += 2;
                    while (i < len && sql[i] != '\n' && sql[i] != '\r')
                    {
                        i++;
                    }
                    continue;
                }

                if (i + 1 < len && sql[i] == '/' && sql[i + 1] == '*')
                {
                    i += 2;
                    var depth = 1;
                    while (i < len && depth > 0)
                    {
                        if (i + 1 < len && sql[i] == '/' && sql[i + 1] == '*')
                        {
                            depth++;
                            i += 2;
                        }
                        else if (i + 1 < len && sql[i] == '*' && sql[i + 1] == '/')
                        {
                            depth--;
                            i += 2;
                        }
                        else
                        {
                            i++;
                        }
                    }
                    continue;
                }

                break;
            }

            if (i >= len)
                break;

            if (sql[i] == '(')
            {
                var parenDepth = 1;
                i++;
                while (i < len && parenDepth > 0)
                {
                    if (sql[i] == '(')
                        parenDepth++;
                    else if (sql[i] == ')')
                        parenDepth--;
                    i++;
                }
                continue;
            }

            if (!char.IsLetter(sql[i]) && sql[i] != '_')
                break;

            var start = i;
            while (i < len && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
            {
                i++;
            }

            tokens.Add(sql[start..i]);
        }

        return tokens;
    }
}
