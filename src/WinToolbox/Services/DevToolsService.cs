using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;

namespace WinToolbox.Services;

public sealed record JwtDecodedResult(
    bool IsValidFormat,
    string HeaderJson,
    string PayloadJson,
    string SignatureHex,
    string? Algorithm,
    DateTimeOffset? IssuedAt,
    DateTimeOffset? ExpiresAt,
    bool? IsExpired,
    string Error);

public sealed record UnicodeCharInfo(
    int Index,
    string DisplayChar,
    string CodePoint,
    string Category,
    string Utf8Hex,
    string Utf16Hex,
    string HtmlEntity,
    string EscapeSeq,
    bool IsInvisible);

public static class DevToolsService
{
    public static (bool Ok, string Output, string? Error) FormatJson(string input, bool minify = false, bool sortKeys = false, int indent = 2)
    {
        try
        {
            var node = JsonNode.Parse(input);
            if (sortKeys && node != null) node = SortJsonNode(node);
            var opts = new JsonSerializerOptions { WriteIndented = !minify };
            string json = node?.ToJsonString(opts) ?? "null";
            if (!minify && indent == 4)
                json = Regex.Replace(json, "^( +)", m => new string(' ', m.Value.Length * 2), RegexOptions.Multiline);
            return (true, json, null);
        }
        catch (JsonException ex)
        {
            return (false, "", $"Line {ex.LineNumber + 1}, Pos {ex.BytePositionInLine}: {ex.Message}");
        }
    }

    private static JsonNode SortJsonNode(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            var sorted = new JsonObject();
            foreach (var kv in obj.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                sorted[kv.Key] = kv.Value != null ? SortJsonNode(kv.Value) : null;
            }
            return sorted;
        }
        if (node is JsonArray arr)
        {
            var newArr = new JsonArray();
            foreach (var item in arr)
                newArr.Add(item != null ? SortJsonNode(item) : null);
            return newArr;
        }
        return node.DeepClone();
    }

    public static string EncodeBase64(string text, bool urlSafe = false)
    {
        string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        return urlSafe ? b64.TrimEnd('=').Replace('+', '-').Replace('/', '_') : b64;
    }

    public static string DecodeBase64(string base64)
    {
        string s = base64.Trim().Replace('-', '+').Replace('_', '/');
        while (s.Length % 4 != 0) s += '=';
        return Encoding.UTF8.GetString(Convert.FromBase64String(s));
    }

    public static Dictionary<string, string> ComputeAllHashes(byte[] data)
    {
        return new Dictionary<string, string>
        {
            ["MD5"] = Convert.ToHexString(MD5.HashData(data)).ToLowerInvariant(),
            ["SHA-1"] = Convert.ToHexString(SHA1.HashData(data)).ToLowerInvariant(),
            ["SHA-256"] = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant(),
            ["SHA-384"] = Convert.ToHexString(SHA384.HashData(data)).ToLowerInvariant(),
            ["SHA-512"] = Convert.ToHexString(SHA512.HashData(data)).ToLowerInvariant(),
            ["CRC32"] = ComputeCrc32(data).ToString("x8")
        };
    }

    public static async Task<Dictionary<string, string>> ComputeFileHashesAsync(string path, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var bytes = File.ReadAllBytes(path);
            return ComputeAllHashes(bytes);
        }, ct);
    }

    public static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }

    public static string GenerateUuid(string version, bool uppercase, bool noHyphens, bool braces)
    {
        Guid g = version switch
        {
            "v7" => Guid.CreateVersion7(),
            "nil" => Guid.Empty,
            _ => Guid.NewGuid()
        };
        string fmt = noHyphens ? "N" : braces ? "B" : "D";
        string s = g.ToString(fmt);
        return uppercase ? s.ToUpperInvariant() : s.ToLowerInvariant();
    }

    public static JwtDecodedResult DecodeJwt(string token)
    {
        var parts = token.Trim().Split('.');
        if (parts.Length < 2 || parts.Length > 3)
            return new JwtDecodedResult(false, "", "", "", null, null, null, null, "JWT must have 2 or 3 dot-separated segments.");
        try
        {
            string hRaw = DecodeBase64(parts[0]);
            string pRaw = DecodeBase64(parts[1]);
            string hPretty = FormatJson(hRaw).Output;
            string pPretty = FormatJson(pRaw).Output;
            string sigHex = parts.Length == 3 && !string.IsNullOrEmpty(parts[2])
                ? Convert.ToHexString(Convert.FromBase64String(PadBase64Url(parts[2]))).ToLowerInvariant()
                : "";

            string? alg = null;
            using (var hd = JsonDocument.Parse(hRaw))
                if (hd.RootElement.TryGetProperty("alg", out var a)) alg = a.GetString();

            DateTimeOffset? iat = null, exp = null;
            using (var pd = JsonDocument.Parse(pRaw))
            {
                if (pd.RootElement.TryGetProperty("iat", out var iatEl) && iatEl.TryGetInt64(out var iatSec))
                    iat = DateTimeOffset.FromUnixTimeSeconds(iatSec);
                if (pd.RootElement.TryGetProperty("exp", out var expEl) && expEl.TryGetInt64(out var expSec))
                    exp = DateTimeOffset.FromUnixTimeSeconds(expSec);
            }
            bool? isExpired = exp.HasValue ? exp.Value < DateTimeOffset.UtcNow : null;
            return new JwtDecodedResult(true, hPretty, pPretty, sigHex, alg, iat, exp, isExpired, "");
        }
        catch (Exception ex)
        {
            return new JwtDecodedResult(false, "", "", "", null, null, null, null, ex.Message);
        }
    }

    public static bool VerifyJwtHs256(string token, string secret)
    {
        var parts = token.Trim().Split('.');
        if (parts.Length != 3) return false;
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var computed = hmac.ComputeHash(Encoding.UTF8.GetBytes($"{parts[0]}.{parts[1]}"));
        string b64 = Convert.ToBase64String(computed).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return string.Equals(b64, parts[2], StringComparison.Ordinal);
    }

    private static string PadBase64Url(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        while (s.Length % 4 != 0) s += '=';
        return s;
    }

    public static string FormatRelativeTime(DateTimeOffset dt)
    {
        var diff = DateTimeOffset.UtcNow - dt;
        bool future = diff.TotalSeconds < 0;
        var abs = diff.Duration();
        string span = abs.TotalSeconds < 60 ? $"{(int)abs.TotalSeconds}s"
            : abs.TotalMinutes < 60 ? $"{(int)abs.TotalMinutes}m"
            : abs.TotalHours < 24 ? $"{(int)abs.TotalHours}h"
            : abs.TotalDays < 365 ? $"{(int)abs.TotalDays}d"
            : $"{(int)(abs.TotalDays / 365)}y";
        return future ? $"in {span}" : $"{span} ago";
    }

    public static SideBySideDiffModel BuildSideBySideDiff(string oldText, string newText, bool ignoreWhitespace = false)
    {
        var builder = new SideBySideDiffBuilder(new Differ());
        return builder.BuildDiffModel(oldText, newText, ignoreWhitespace);
    }

    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source","utm_medium","utm_campaign","utm_term","utm_content","utm_id","utm_source_platform",
        "fbclid","gclid","dclid","gbraid","wbraid","msclkid","yclid","igshid","igsh","si",
        "mc_cid","mc_eid","_hsenc","_hsmi","mkt_tok","ref","ref_src","ref_url","spm",
        "vero_id","oly_enc_id","oly_anon_id","__s","s_kwcid","wickedid","twclid","ttclid"
    };

    public static (string CleanUrl, List<string> RemovedParams) CleanUrl(string rawUrl)
    {
        var removed = new List<string>();
        if (!Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out var uri))
            return (rawUrl, removed);

        string path = uri.AbsolutePath;
        if (uri.Host.Contains("amazon.", StringComparison.OrdinalIgnoreCase))
        {
            int refIdx = path.IndexOf("/ref=", StringComparison.OrdinalIgnoreCase);
            if (refIdx >= 0)
            {
                removed.Add("amazon /ref");
                path = path[..refIdx];
            }
        }

        var kept = new List<string>();
        if (!string.IsNullOrEmpty(uri.Query))
        {
            foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                string key = Uri.UnescapeDataString(eq >= 0 ? pair[..eq] : pair);
                if (TrackingParams.Contains(key) || key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase))
                    removed.Add(key);
                else
                    kept.Add(pair);
            }
        }

        var ub = new UriBuilder(uri)
        {
            Path = path,
            Query = kept.Count > 0 ? string.Join("&", kept) : ""
        };
        return (ub.Uri.AbsoluteUri, removed);
    }

    private static readonly HashSet<int> InvisibleCodePoints = new()
    {
        0x200B, 0x200C, 0x200D, 0x200E, 0x200F, 0xFEFF, 0x00AD, 0x202A, 0x202B, 0x202C, 0x202D, 0x202E, 0x2060
    };

    public static List<UnicodeCharInfo> InspectUnicode(string text)
    {
        var list = new List<UnicodeCharInfo>();
        int idx = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            string s = rune.ToString();
            var cat = Rune.GetUnicodeCategory(rune);
            bool inv = InvisibleCodePoints.Contains(rune.Value) || cat == UnicodeCategory.Format;
            string disp = inv ? $"[{rune.Value:X4}]" : rune.Value == '\n' ? "\\n" : rune.Value == '\r' ? "\\r" : rune.Value == '\t' ? "\\t" : s;
            string utf8 = BitConverter.ToString(Encoding.UTF8.GetBytes(s)).Replace("-", " ");
            string utf16 = BitConverter.ToString(Encoding.Unicode.GetBytes(s)).Replace("-", " ");
            string esc = rune.Value <= 0xFFFF ? $"\\u{rune.Value:X4}" : $"\\U{rune.Value:X8}";
            list.Add(new UnicodeCharInfo(idx++, disp, $"U+{rune.Value:X4}", cat.ToString(), utf8, utf16, $"&#{rune.Value};", esc, inv));
        }
        return list;
    }

    public static string StripInvisibleChars(string text)
    {
        var sb = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            if (!InvisibleCodePoints.Contains(rune.Value) && Rune.GetUnicodeCategory(rune) != UnicodeCategory.Format)
                sb.Append(rune.ToString());
        }
        return sb.ToString();
    }

    private static readonly string[] LoremWords =
    {
        "lorem","ipsum","dolor","sit","amet","consectetur","adipiscing","elit","sed","do","eiusmod","tempor",
        "incididunt","ut","labore","et","dolore","magna","aliqua","enim","ad","minim","veniam","quis",
        "nostrud","exercitation","ullamco","laboris","nisi","aliquip","ex","ea","commodo","consequat",
        "duis","aute","irure","in","reprehenderit","voluptate","velit","esse","cillum","fugiat","nulla",
        "pariatur","excepteur","sint","occaecat","cupidatat","non","proident","sunt","culpa","qui","officia"
    };

    public static string GenerateLoremIpsum(string unit, int count, bool startClassic = true, bool wrapHtmlP = false)
    {
        var rng = Random.Shared;
        string MakeSentence(bool first)
        {
            int len = rng.Next(8, 16);
            var words = new List<string>();
            if (first && startClassic)
            {
                words.AddRange(new[] { "Lorem", "ipsum", "dolor", "sit", "amet,", "consectetur", "adipiscing", "elit." });
                return string.Join(" ", words);
            }
            for (int i = 0; i < len; i++)
            {
                string w = LoremWords[rng.Next(LoremWords.Length)];
                if (i == 0) w = char.ToUpper(w[0]) + w[1..];
                words.Add(w);
            }
            return string.Join(" ", words) + ".";
        }

        if (unit == "Words")
        {
            var words = new List<string>();
            for (int i = 0; i < count; i++)
                words.Add(i < 5 && startClassic ? LoremWords[i] : LoremWords[rng.Next(LoremWords.Length)]);
            return string.Join(" ", words);
        }
        if (unit == "Sentences")
        {
            return string.Join(" ", Enumerable.Range(0, count).Select(i => MakeSentence(i == 0)));
        }

        var paras = new List<string>();
        for (int p = 0; p < count; p++)
        {
            int sc = rng.Next(3, 6);
            string para = string.Join(" ", Enumerable.Range(0, sc).Select(s => MakeSentence(p == 0 && s == 0)));
            paras.Add(wrapHtmlP ? $"<p>{para}</p>" : para);
        }
        return string.Join(Environment.NewLine + Environment.NewLine, paras);
    }

    public static (string Password, double EntropyBits) GeneratePassword(
        int length, bool upper, bool lower, bool digits, bool symbols, bool excludeAmbiguous)
    {
        var pool = new StringBuilder();
        if (upper) pool.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZ");
        if (lower) pool.Append("abcdefghijklmnopqrstuvwxyz");
        if (digits) pool.Append("0123456789");
        if (symbols) pool.Append("!@#$%^&*()-_=+[]{}|;:,.<>?");
        if (pool.Length == 0) pool.Append("abcdefghijklmnopqrstuvwxyz0123456789");

        string chars = pool.ToString();
        if (excludeAmbiguous)
            chars = new string(chars.Where(c => !"0O1lI".Contains(c)).ToArray());

        var sb = new StringBuilder(length);
        for (int i = 0; i < length; i++)
            sb.Append(chars[RandomNumberGenerator.GetInt32(chars.Length)]);

        double entropy = length * Math.Log2(Math.Max(2, chars.Length));
        return (sb.ToString(), entropy);
    }

    public static List<List<string>> ParseCsv(string csv, char delimiter = ',')
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < csv.Length; i++)
        {
            char c = csv[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '"') { cell.Append('"'); i++; }
                    else inQuotes = false;
                }
                else cell.Append(c);
            }
            else
            {
                if (c == '"') inQuotes = true;
                else if (c == delimiter) { row.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n') { row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new(); }
                else cell.Append(c);
            }
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }

    public static string CsvToJson(string csv, char delimiter = ',', bool hasHeader = true, bool pretty = true)
    {
        var rows = ParseCsv(csv.Trim(), delimiter);
        if (rows.Count == 0) return "[]";

        var opts = new JsonSerializerOptions { WriteIndented = pretty };
        if (!hasHeader) return JsonSerializer.Serialize(rows, opts);

        var headers = rows[0];
        var objs = new List<Dictionary<string, string>>();
        for (int r = 1; r < rows.Count; r++)
        {
            var dict = new Dictionary<string, string>();
            for (int c = 0; c < headers.Count; c++)
            {
                string key = string.IsNullOrWhiteSpace(headers[c]) ? $"col_{c + 1}" : headers[c];
                dict[key] = c < rows[r].Count ? rows[r][c] : "";
            }
            objs.Add(dict);
        }
        return JsonSerializer.Serialize(objs, opts);
    }

    public static string JsonToCsv(string json, char delimiter = ',')
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("JSON root must be an array of objects.");

        var rows = doc.RootElement.EnumerateArray().ToList();
        if (rows.Count == 0) return "";

        var headers = new List<string>();
        foreach (var el in rows)
        {
            if (el.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in el.EnumerateObject())
                    if (!headers.Contains(p.Name)) headers.Add(p.Name);
            }
        }

        string Escape(string v) =>
            v.Contains(delimiter) || v.Contains('"') || v.Contains('\n')
                ? $"\"{v.Replace("\"", "\"\"")}\""
                : v;

        var sb = new StringBuilder();
        sb.AppendLine(string.Join(delimiter, headers.Select(Escape)));
        foreach (var el in rows)
        {
            var vals = headers.Select(h => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(h, out var v) ? Escape(v.ToString()) : "");
            sb.AppendLine(string.Join(delimiter, vals));
        }
        return sb.ToString().TrimEnd();
    }
}
