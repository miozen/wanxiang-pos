using System.Globalization;
using System.Text;

namespace PoC2.BackupCompat;

public enum SqlValueKind
{
    Null,
    String,
    Number,
    HexBlob
}

public readonly record struct SqlValue(SqlValueKind Kind, string RawText, byte[]? BinaryBytes = null)
{
    public bool IsNull => Kind == SqlValueKind.Null;

    public string AsString() => Kind switch
    {
        SqlValueKind.Null => throw new InvalidOperationException("Value is NULL"),
        SqlValueKind.String or SqlValueKind.Number => RawText,
        SqlValueKind.HexBlob => Encoding.UTF8.GetString(BinaryBytes ?? []),
        _ => RawText
    };

    public string? AsNullableString() => IsNull ? null : AsString();

    public long AsInt64() => long.Parse(RawText, NumberStyles.Integer, CultureInfo.InvariantCulture);

    public long? AsNullableInt64() => IsNull ? null : AsInt64();

    public decimal AsDecimal() => decimal.Parse(RawText, NumberStyles.Number, CultureInfo.InvariantCulture);

    public decimal? AsNullableDecimal() => IsNull ? null : AsDecimal();
}

public sealed record TableColumnSchema(string Name, string RawType, int? Scale);

public sealed record TableSchema(string TableName, IReadOnlyList<TableColumnSchema> Columns);

/// <summary>
/// 面向 mysqldump（MariaDB/MySQL）格式的状态机流式解析器，不使用简单正则替换。
/// 支持多行 INSERT、字符串转义、NULL 与 '' 区分、UTF-8/Emoji、0x/X''/_binary 十六进制及 DECIMAL 精确字符串。
/// </summary>
public sealed class MysqldumpSqlParser
{
    public sealed record ParseResult(
        IReadOnlyDictionary<string, TableSchema> Schemas,
        IReadOnlyDictionary<string, int> RowCounts);

    public ParseResult ParseFile(
        string sqlFilePath,
        Action<string, IReadOnlyList<string>, IReadOnlyList<SqlValue>> onRow)
    {
        var schemas = new Dictionary<string, TableSchema>(StringComparer.OrdinalIgnoreCase);
        var rowCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        using var reader = new StreamReader(sqlFilePath, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, bufferSize: 65536);
        foreach (string stmt in ReadStatements(reader))
        {
            string trimmed = stmt.TrimStart();
            if (trimmed.StartsWith("CREATE TABLE", StringComparison.OrdinalIgnoreCase))
            {
                var schema = ParseCreateTable(trimmed);
                if (schema is not null)
                {
                    schemas[schema.TableName] = schema;
                }
            }
            else if (trimmed.StartsWith("INSERT INTO", StringComparison.OrdinalIgnoreCase))
            {
                int rows = ParseInsertStatement(trimmed, schemas, onRow, out string tableName);
                rowCounts[tableName] = rowCounts.GetValueOrDefault(tableName) + rows;
            }
        }

        return new ParseResult(schemas, rowCounts);
    }

    private static IEnumerable<string> ReadStatements(TextReader reader)
    {
        var sb = new StringBuilder(4096);
        bool inSingleQuote = false;
        bool inBacktick = false;
        bool inLineComment = false;
        bool inBlockComment = false;
        bool escaped = false;
        int prev = -1;

        while (true)
        {
            int cInt = reader.Read();
            if (cInt == -1) break;
            char c = (char)cInt;

            if (inLineComment)
            {
                if (c == '\n') inLineComment = false;
                prev = c;
                continue;
            }

            if (inBlockComment)
            {
                if (prev == '*' && c == '/') inBlockComment = false;
                prev = c;
                continue;
            }

            if (!inSingleQuote && !inBacktick)
            {
                // 处理 -- 注释（MariaDB dump 中常见 "-- " 或 "--\n"）
                if (c == '-' && prev == '-' && sb.Length > 0 && sb[^1] == '-')
                {
                    sb.Length--;
                    inLineComment = true;
                    prev = c;
                    continue;
                }
                if (c == '#' && sb.ToString().Trim().Length == 0)
                {
                    inLineComment = true;
                    prev = c;
                    continue;
                }
                if (c == '*' && prev == '/' && sb.Length > 0 && sb[^1] == '/')
                {
                    // 注意 mysqldump 条件注释 /*!40101 ... */ 仅在非表数据区出现，可直接跳过
                    sb.Length--;
                    inBlockComment = true;
                    prev = c;
                    continue;
                }
            }

            sb.Append(c);

            if (inSingleQuote)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '\'')
                {
                    // 检查 '' 双单引号转义
                    if (reader.Peek() == '\'')
                    {
                        sb.Append((char)reader.Read());
                    }
                    else
                    {
                        inSingleQuote = false;
                    }
                }
            }
            else if (inBacktick)
            {
                if (c == '`')
                {
                    inBacktick = false;
                }
            }
            else
            {
                if (c == '\'') inSingleQuote = true;
                else if (c == '`') inBacktick = true;
                else if (c == ';')
                {
                    string s = sb.ToString();
                    sb.Clear();
                    if (!string.IsNullOrWhiteSpace(s)) yield return s;
                }
            }

            prev = c;
        }

        if (sb.Length > 0)
        {
            string tail = sb.ToString();
            if (!string.IsNullOrWhiteSpace(tail)) yield return tail;
        }
    }

    private static TableSchema? ParseCreateTable(string stmt)
    {
        int idx = 0;
        SkipWhitespace(stmt, ref idx);
        // CREATE TABLE [IF NOT EXISTS] `name`
        if (!ConsumeKeyword(stmt, ref idx, "CREATE")) return null;
        SkipWhitespace(stmt, ref idx);
        if (!ConsumeKeyword(stmt, ref idx, "TABLE")) return null;
        SkipWhitespace(stmt, ref idx);
        if (TryConsumeKeyword(stmt, ref idx, "IF"))
        {
            SkipWhitespace(stmt, ref idx);
            ConsumeKeyword(stmt, ref idx, "NOT");
            SkipWhitespace(stmt, ref idx);
            ConsumeKeyword(stmt, ref idx, "EXISTS");
            SkipWhitespace(stmt, ref idx);
        }

        string tableName = ReadIdentifier(stmt, ref idx);
        SkipWhitespace(stmt, ref idx);
        if (idx >= stmt.Length || stmt[idx] != '(') return null;
        idx++; // '('

        int bodyEnd = FindMatchingParen(stmt, idx - 1);
        string body = stmt.Substring(idx, bodyEnd - idx);

        var cols = new List<TableColumnSchema>();
        foreach (string item in SplitTopLevelComma(body))
        {
            string colDef = item.Trim();
            if (!colDef.StartsWith('`')) continue; // PRIMARY KEY, UNIQUE KEY, KEY, CONSTRAINT 等非列定义
            int p = 0;
            string colName = ReadIdentifier(colDef, ref p);
            SkipWhitespace(colDef, ref p);
            string rest = colDef[p..].Trim();
            int? scale = ExtractDecimalScale(rest);
            cols.Add(new TableColumnSchema(colName, rest, scale));
        }

        return new TableSchema(tableName, cols);
    }

    private static int? ExtractDecimalScale(string typeDef)
    {
        int pos = typeDef.IndexOf("decimal(", StringComparison.OrdinalIgnoreCase);
        if (pos < 0) return null;
        int close = typeDef.IndexOf(')', pos);
        if (close < 0) return null;
        string inside = typeDef[(pos + 8)..close];
        var parts = inside.Split(',');
        if (parts.Length == 2 && int.TryParse(parts[1].Trim(), out int scale))
            return scale;
        return null;
    }

    private static int ParseInsertStatement(
        string stmt,
        IReadOnlyDictionary<string, TableSchema> schemas,
        Action<string, IReadOnlyList<string>, IReadOnlyList<SqlValue>> onRow,
        out string tableName)
    {
        int idx = 0;
        SkipWhitespace(stmt, ref idx);
        ConsumeKeyword(stmt, ref idx, "INSERT");
        SkipWhitespace(stmt, ref idx);
        TryConsumeKeyword(stmt, ref idx, "IGNORE");
        SkipWhitespace(stmt, ref idx);
        ConsumeKeyword(stmt, ref idx, "INTO");
        SkipWhitespace(stmt, ref idx);

        tableName = ReadIdentifier(stmt, ref idx);
        SkipWhitespace(stmt, ref idx);

        List<string> columns;
        if (idx < stmt.Length && stmt[idx] == '(')
        {
            idx++;
            columns = [];
            while (idx < stmt.Length && stmt[idx] != ')')
            {
                SkipWhitespace(stmt, ref idx);
                columns.Add(ReadIdentifier(stmt, ref idx));
                SkipWhitespace(stmt, ref idx);
                if (idx < stmt.Length && stmt[idx] == ',') idx++;
            }
            if (idx < stmt.Length && stmt[idx] == ')') idx++;
            SkipWhitespace(stmt, ref idx);
        }
        else if (schemas.TryGetValue(tableName, out var schema))
        {
            columns = schema.Columns.Select(c => c.Name).ToList();
        }
        else
        {
            throw new InvalidDataException($"INSERT INTO `{tableName}` without column list and no prior CREATE TABLE schema.");
        }

        if (!ConsumeKeyword(stmt, ref idx, "VALUES"))
            throw new InvalidDataException($"Expected VALUES in INSERT INTO `{tableName}`.");

        int count = 0;
        var rowValues = new List<SqlValue>(columns.Count);
        while (idx < stmt.Length)
        {
            SkipWhitespace(stmt, ref idx);
            if (idx >= stmt.Length || stmt[idx] == ';') break;
            if (stmt[idx] == ',')
            {
                idx++;
                continue;
            }
            if (stmt[idx] != '(')
                throw new InvalidDataException($"Unexpected token '{stmt[idx]}' while parsing VALUES for `{tableName}`.");

            idx++; // '('
            rowValues.Clear();
            while (idx < stmt.Length)
            {
                SkipWhitespace(stmt, ref idx);
                rowValues.Add(ReadSqlValue(stmt, ref idx));
                SkipWhitespace(stmt, ref idx);
                if (idx < stmt.Length && stmt[idx] == ',')
                {
                    idx++;
                    continue;
                }
                if (idx < stmt.Length && stmt[idx] == ')')
                {
                    idx++;
                    break;
                }
                throw new InvalidDataException($"Malformed tuple in `{tableName}` at pos {idx}.");
            }

            if (rowValues.Count != columns.Count)
            {
                throw new InvalidDataException(
                    $"Column count mismatch in `{tableName}`: expected {columns.Count}, got {rowValues.Count}.");
            }

            onRow(tableName, columns, rowValues);
            count++;
        }

        return count;
    }

    private static SqlValue ReadSqlValue(string s, ref int idx)
    {
        if (idx >= s.Length) throw new InvalidDataException("Unexpected end of SQL value.");

        // _binary '...' 或 _utf8mb4 '...'
        if (s[idx] == '_')
        {
            int save = idx;
            while (idx < s.Length && (char.IsLetterOrDigit(s[idx]) || s[idx] == '_')) idx++;
            SkipWhitespace(s, ref idx);
            if (idx < s.Length && s[idx] == '\'')
            {
                string decoded = ReadQuotedString(s, ref idx, out byte[] rawBytes);
                string prefix = s[save..idx];
                if (prefix.StartsWith("_binary", StringComparison.OrdinalIgnoreCase))
                {
                    return new SqlValue(SqlValueKind.HexBlob, decoded, rawBytes);
                }
                return new SqlValue(SqlValueKind.String, decoded);
            }
            idx = save;
        }

        // X'...' hex literal
        if ((s[idx] == 'X' || s[idx] == 'x') && idx + 1 < s.Length && s[idx + 1] == '\'')
        {
            idx += 2;
            int start = idx;
            while (idx < s.Length && s[idx] != '\'') idx++;
            string hex = s[start..idx];
            if (idx < s.Length) idx++;
            return new SqlValue(SqlValueKind.HexBlob, hex, Convert.FromHexString(hex));
        }

        // 0x... hex literal
        if (s[idx] == '0' && idx + 1 < s.Length && (s[idx + 1] == 'x' || s[idx + 1] == 'X'))
        {
            idx += 2;
            int start = idx;
            while (idx < s.Length && IsHexDigit(s[idx])) idx++;
            string hex = s[start..idx];
            if (hex.Length % 2 == 1) hex = "0" + hex;
            return new SqlValue(SqlValueKind.HexBlob, "0x" + hex, Convert.FromHexString(hex));
        }

        // '...' string literal
        if (s[idx] == '\'')
        {
            string str = ReadQuotedString(s, ref idx, out _);
            return new SqlValue(SqlValueKind.String, str);
        }

        // NULL / numbers / unquoted tokens
        int tokStart = idx;
        while (idx < s.Length && s[idx] != ',' && s[idx] != ')' && !char.IsWhiteSpace(s[idx])) idx++;
        string token = s[tokStart..idx];
        if (string.Equals(token, "NULL", StringComparison.OrdinalIgnoreCase))
            return new SqlValue(SqlValueKind.Null, string.Empty);

        return new SqlValue(SqlValueKind.Number, token);
    }

    private static string ReadQuotedString(string s, ref int idx, out byte[] rawBytes)
    {
        idx++; // skip opening '\''
        var sb = new StringBuilder();
        var bytes = new List<byte>();
        while (idx < s.Length)
        {
            char c = s[idx++];
            if (c == '\\')
            {
                if (idx >= s.Length) throw new InvalidDataException("Dangling backslash in SQL string.");
                char esc = s[idx++];
                char decoded = esc switch
                {
                    '0' => '\0',
                    'b' => '\b',
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'Z' => '\x1A',
                    '\'' => '\'',
                    '"' => '"',
                    '\\' => '\\',
                    _ => esc
                };
                sb.Append(decoded);
                bytes.Add((byte)decoded);
            }
            else if (c == '\'')
            {
                if (idx < s.Length && s[idx] == '\'')
                {
                    idx++;
                    sb.Append('\'');
                    bytes.Add((byte)'\'');
                }
                else
                {
                    rawBytes = [.. bytes];
                    return sb.ToString();
                }
            }
            else
            {
                sb.Append(c);
                bytes.Add((byte)c);
            }
        }
        throw new InvalidDataException("Unterminated SQL string literal.");
    }

    private static List<string> SplitTopLevelComma(string s)
    {
        var items = new List<string>();
        int depth = 0;
        bool inQuote = false;
        bool inBacktick = false;
        bool esc = false;
        int start = 0;

        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (inQuote)
            {
                if (esc) esc = false;
                else if (c == '\\') esc = true;
                else if (c == '\'') inQuote = false;
            }
            else if (inBacktick)
            {
                if (c == '`') inBacktick = false;
            }
            else
            {
                if (c == '\'') inQuote = true;
                else if (c == '`') inBacktick = true;
                else if (c == '(') depth++;
                else if (c == ')') depth--;
                else if (c == ',' && depth == 0)
                {
                    items.Add(s[start..i]);
                    start = i + 1;
                }
            }
        }
        if (start < s.Length) items.Add(s[start..]);
        return items;
    }

    private static int FindMatchingParen(string s, int openIdx)
    {
        int depth = 0;
        bool inQuote = false;
        bool inBacktick = false;
        bool esc = false;
        for (int i = openIdx; i < s.Length; i++)
        {
            char c = s[i];
            if (inQuote)
            {
                if (esc) esc = false;
                else if (c == '\\') esc = true;
                else if (c == '\'') inQuote = false;
            }
            else if (inBacktick)
            {
                if (c == '`') inBacktick = false;
            }
            else
            {
                if (c == '\'') inQuote = true;
                else if (c == '`') inBacktick = true;
                else if (c == '(') depth++;
                else if (c == ')')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
        }
        throw new InvalidDataException("Unmatched '(' in CREATE TABLE.");
    }

    private static string ReadIdentifier(string s, ref int idx)
    {
        SkipWhitespace(s, ref idx);
        if (idx < s.Length && s[idx] == '`')
        {
            idx++;
            int start = idx;
            while (idx < s.Length && s[idx] != '`') idx++;
            string name = s[start..idx];
            if (idx < s.Length) idx++;
            return name;
        }
        int sIdx = idx;
        while (idx < s.Length && (char.IsLetterOrDigit(s[idx]) || s[idx] == '_')) idx++;
        return s[sIdx..idx];
    }

    private static void SkipWhitespace(string s, ref int idx)
    {
        while (idx < s.Length && char.IsWhiteSpace(s[idx])) idx++;
    }

    private static bool ConsumeKeyword(string s, ref int idx, string kw)
    {
        if (!TryConsumeKeyword(s, ref idx, kw)) return false;
        return true;
    }

    private static bool TryConsumeKeyword(string s, ref int idx, string kw)
    {
        if (idx + kw.Length > s.Length) return false;
        if (!s.AsSpan(idx, kw.Length).Equals(kw, StringComparison.OrdinalIgnoreCase)) return false;
        if (idx + kw.Length < s.Length && char.IsLetterOrDigit(s[idx + kw.Length])) return false;
        idx += kw.Length;
        return true;
    }

    private static bool IsHexDigit(char c)
        => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
}
