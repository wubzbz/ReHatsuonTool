using System.Text;

namespace ReHatsuonTool.Services;

/// <summary>
/// Reader/writer for the two-column script CSV ("character name, serif"), plus the encoding
/// detection both directions rely on.
/// </summary>
/// <remarks>
/// Written fields follow RFC 4180: a field containing a comma, a quote or a line break is wrapped
/// in double quotes and inner quotes are doubled. Reading accepts both that form and the older
/// unquoted form, so scripts saved by earlier versions still import.
/// </remarks>
public static class CsvFile
{
    /// <summary>Builds the CSV text for the given rows, using CRLF line endings.</summary>
    public static string Write(IEnumerable<(string Character, string Text)> rows)
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            AppendField(sb, row.Character);
            sb.Append(',');
            AppendField(sb, row.Text);
            sb.Append("\r\n");
        }
        return sb.ToString();
    }

    private static void AppendField(StringBuilder sb, string? value)
    {
        value ??= string.Empty;
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            sb.Append(value);
            return;
        }

        sb.Append('"');
        sb.Append(value.Replace("\"", "\"\""));
        sb.Append('"');
    }

    /// <summary>Parses the records of <paramref name="text"/>.</summary>
    public static List<(string Character, string Text)> Parse(string text) => Parse(text, out _);

    /// <summary>
    /// Parses the records of <paramref name="text"/>. Records without a character name or without a
    /// second field are counted in <paramref name="skipped"/> and dropped; the serif is kept verbatim,
    /// including line breaks and spaces.
    /// </summary>
    /// <remarks>
    /// A double quote only starts a quoted field at the beginning of a field, so quotes inside an
    /// unquoted legacy value stay literal. Legacy files were written without quoting, so a serif
    /// containing commas was split across fields; those extra fields are joined back with commas.
    /// </remarks>
    public static List<(string Character, string Text)> Parse(string text, out int skipped)
    {
        skipped = 0;
        var rows = new List<(string, string)>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var atFieldStart = true;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (quoted)
            {
                if (c != '"')
                {
                    field.Append(c);
                    continue;
                }

                if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                }
                continue;
            }

            switch (c)
            {
                case '"' when atFieldStart:
                    quoted = true;
                    atFieldStart = false;
                    break;
                case '"':
                    // A quote inside an unquoted (legacy) field is data, not a field delimiter.
                    field.Append(c);
                    atFieldStart = false;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    atFieldStart = true;
                    break;
                case '\r':
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    AddRecord(rows, fields, ref skipped);
                    fields.Clear();
                    atFieldStart = true;
                    break;
                default:
                    field.Append(c);
                    atFieldStart = false;
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            AddRecord(rows, fields, ref skipped);
        }

        return rows;
    }

    private static void AddRecord(List<(string, string)> rows, List<string> fields, ref int skipped)
    {
        // Blank lines (including the trailing one) are not data and are not reported as skipped.
        if (fields.Count == 0 || fields.All(f => f.Trim().Length == 0))
            return;

        if (fields.Count < 2)
        {
            skipped++;
            return;
        }

        var character = fields[0].Trim();
        if (character.Length == 0)
        {
            skipped++;
            return;
        }

        // Extra fields can only come from an unquoted legacy record whose serif contained commas.
        var text = fields.Count == 2 ? fields[1] : string.Join(',', fields.Skip(1));
        rows.Add((character, text));
    }

    /// <summary>
    /// Decodes the file bytes. A BOM wins; otherwise strict UTF-8, GBK and Shift-JIS are tried and
    /// the candidate matching the most known character names is used (a tie keeps the earlier one:
    /// UTF-8, then GBK, then Shift-JIS). Strict UTF-8 is what fixes scripts whose character names
    /// are ASCII but whose text is GBK: they used to be decoded as broken UTF-8.
    /// </summary>
    /// <param name="bytes">Raw file content.</param>
    /// <param name="score">Counts how many character names in the candidate text are known.</param>
    public static string Decode(byte[] bytes, Func<string, int> score)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        var candidates = new List<(string Text, int Score)>();

        if (TryDecodeStrictUtf8(bytes, out var utf8))
            candidates.Add((utf8, score(utf8)));

        // GBK first: this tool targets Mandarin scripts, and GBK/Shift-JIS can both decode the
        // same bytes, so the earlier candidate wins ties. A Japanese script whose character names
        // are non-ASCII still wins with Shift-JIS, because only that decode matches the names.
        foreach (var name in new[] { "gbk", "shift_jis" })
        {
            try
            {
                var text = Encoding.GetEncoding(name).GetString(bytes);
                candidates.Add((text, score(text)));
            }
            catch
            {
                // Encoding provider not available: skip the candidate.
            }
        }

        if (candidates.Count == 0)
            return Encoding.UTF8.GetString(bytes);

        var best = candidates[0];
        foreach (var candidate in candidates)
        {
            if (candidate.Score > best.Score)
                best = candidate;
        }

        return best.Text;
    }

    private static bool TryDecodeStrictUtf8(byte[] bytes, out string text)
    {
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }
}
