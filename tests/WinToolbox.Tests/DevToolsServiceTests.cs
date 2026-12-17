using System.Text;
using WinToolbox.Services;
using Xunit;

namespace WinToolbox.Tests;

public class DevToolsServiceTests
{
    [Fact]
    public void Json_Format_Minify_Sort_And_Error()
    {
        var (ok, formatted, err) = DevToolsService.FormatJson("{\"b\":1,\"a\":2}", minify: false, sortKeys: true);
        Assert.True(ok);
        Assert.Null(err);
        Assert.Contains("\"a\": 2", formatted);
        Assert.True(formatted.IndexOf("\"a\"") < formatted.IndexOf("\"b\""));

        var (okMin, min, _) = DevToolsService.FormatJson(formatted, minify: true);
        Assert.True(okMin);
        Assert.Equal("{\"a\":2,\"b\":1}", min);

        var (okBad, _, errBad) = DevToolsService.FormatJson("{bad json");
        Assert.False(okBad);
        Assert.NotNull(errBad);
    }

    [Fact]
    public void Base64_Standard_And_UrlSafe_Roundtrip()
    {
        string text = "Hello Windows Toolbox! +/=";
        string std = DevToolsService.EncodeBase64(text, urlSafe: false);
        Assert.Equal(text, DevToolsService.DecodeBase64(std));

        string url = DevToolsService.EncodeBase64(text, urlSafe: true);
        Assert.DoesNotContain("+", url);
        Assert.DoesNotContain("/", url);
        Assert.DoesNotContain("=", url);
        Assert.Equal(text, DevToolsService.DecodeBase64(url));
    }

    [Fact]
    public void Hash_Known_Vectors_Match()
    {
        var hashes = DevToolsService.ComputeAllHashes(Encoding.UTF8.GetBytes("hello"));
        Assert.Equal("5d41402abc4b2a76b9719d911017c592", hashes["MD5"]);
        Assert.Equal("2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824", hashes["SHA-256"]);
        Assert.Equal("3610a686", hashes["CRC32"]);
    }

    [Fact]
    public void Uuid_V4_And_V7_Are_Valid()
    {
        string u4 = DevToolsService.GenerateUuid("v4", false, false, false);
        string u7 = DevToolsService.GenerateUuid("v7", true, false, false);
        Assert.True(Guid.TryParse(u4, out var g4));
        Assert.True(Guid.TryParse(u7, out var g7));
        Assert.Equal(4, g4.Version);
        Assert.Equal(7, g7.Version);
    }

    [Fact]
    public void Jwt_Decode_And_Verify_Hs256()
    {
        // Standard HS256 JWT signed with secret "secret"
        string header = DevToolsService.EncodeBase64("{\"alg\":\"HS256\",\"typ\":\"JWT\"}", true);
        string payload = DevToolsService.EncodeBase64("{\"sub\":\"123\",\"exp\":4102444800}", true);
        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes("secret"));
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{header}.{payload}"))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        string jwt = $"{header}.{payload}.{sig}";

        var res = DevToolsService.DecodeJwt(jwt);
        Assert.True(res.IsValidFormat);
        Assert.Equal("HS256", res.Algorithm);
        Assert.False(res.IsExpired);
        Assert.True(DevToolsService.VerifyJwtHs256(jwt, "secret"));
        Assert.False(DevToolsService.VerifyJwtHs256(jwt, "wrong"));
    }

    [Fact]
    public void Diff_CleanUrl_Unicode_Lorem_Password_CsvJson()
    {
        var diff = DevToolsService.BuildSideBySideDiff("a\nb", "a\nc");
        Assert.NotEmpty(diff.NewText.Lines);

        var (clean, removed) = DevToolsService.CleanUrl("https://amazon.com/dp/B001/ref=sr_1_1?id=5&utm_source=x&fbclid=y");
        Assert.DoesNotContain("utm_source", clean);
        Assert.DoesNotContain("fbclid", clean);
        Assert.Contains("id=5", clean);
        Assert.True(removed.Count >= 3);

        string withZw = "Hi\u200BThere";
        var uni = DevToolsService.InspectUnicode(withZw);
        Assert.Contains(uni, u => u.IsInvisible);
        Assert.Equal("HiThere", DevToolsService.StripInvisibleChars(withZw));

        Assert.NotEmpty(DevToolsService.GenerateLoremIpsum("Paragraphs", 2));
        var (pwd, ent) = DevToolsService.GeneratePassword(24, true, true, true, true, true);
        Assert.Equal(24, pwd.Length);
        Assert.True(ent > 100);

        string json = DevToolsService.CsvToJson("name,age\nAlice,30\nBob,25");
        string csv = DevToolsService.JsonToCsv(json);
        Assert.Contains("Alice", csv);
        Assert.Contains("30", csv);
    }
}
