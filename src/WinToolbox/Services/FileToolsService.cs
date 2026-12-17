using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using QRCoder;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Writers;

namespace WinToolbox.Services;

public sealed record RenameRuleOptions(
    string Find,
    string Replace,
    bool UseRegex,
    string Prefix,
    string Suffix,
    bool UseNumbering,
    int StartNumber,
    int PadDigits,
    string CaseMode, // None, Lower, Upper, Title
    string NewExtension);

public sealed record RenamePreviewItem(string OriginalPath, string OriginalName, string NewName, string NewPath, bool HasConflict);

public sealed record DuplicateGroup(long FileSize, string Hash, List<string> FilePaths);

public sealed record ArchiveEntryInfo(string Key, long Size, long CompressedSize, bool IsDirectory);

public sealed record OrganizePlanItem(string SourcePath, string FileName, string TargetFolder, string TargetPath);

public static class FileToolsService
{
    public static byte[] GenerateQrPng(string payload, QRCodeGenerator.ECCLevel ecc, System.Drawing.Color fg, System.Drawing.Color bg, int pixelsPerModule = 12)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(payload, ecc);
        using var qr = new PngByteQRCode(data);
        return qr.GetGraphic(pixelsPerModule, new[] { fg.R, fg.G, fg.B }, new[] { bg.R, bg.G, bg.B });
    }

    public static string GenerateQrSvg(string payload, QRCodeGenerator.ECCLevel ecc, string fgHex = "#000000", string bgHex = "#FFFFFF")
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(payload, ecc);
        using var qr = new SvgQRCode(data);
        return qr.GetGraphic(10, fgHex, bgHex);
    }

    public static List<RenamePreviewItem> PreviewBatchRename(List<string> filePaths, RenameRuleOptions opts)
    {
        var rawResults = new List<(string OrigPath, string OrigName, string NewName, string NewPath)>();
        int num = opts.StartNumber;

        foreach (var path in filePaths)
        {
            string dir = Path.GetDirectoryName(path) ?? "";
            string name = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);

            if (!string.IsNullOrEmpty(opts.Find))
            {
                name = opts.UseRegex
                    ? Regex.Replace(name, opts.Find, opts.Replace ?? "")
                    : name.Replace(opts.Find, opts.Replace ?? "");
            }

            name = opts.CaseMode switch
            {
                "Lower" => name.ToLowerInvariant(),
                "Upper" => name.ToUpperInvariant(),
                "Title" => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.ToLower()),
                _ => name
            };

            string numStr = opts.UseNumbering ? num.ToString().PadLeft(Math.Max(1, opts.PadDigits), '0') : "";
            num++;

            string finalBase = $"{opts.Prefix}{name}{opts.Suffix}{numStr}";
            string finalExt = string.IsNullOrWhiteSpace(opts.NewExtension)
                ? ext
                : (opts.NewExtension.StartsWith('.') ? opts.NewExtension : "." + opts.NewExtension);

            string newName = finalBase + finalExt;
            string newPath = Path.Combine(dir, newName);
            rawResults.Add((path, Path.GetFileName(path), newName, newPath));
        }

        var counts = rawResults.GroupBy(r => r.NewPath, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        return rawResults.Select(r => new RenamePreviewItem(
            r.OrigPath, r.OrigName, r.NewName, r.NewPath,
            counts[r.NewPath] > 1 || string.IsNullOrWhiteSpace(r.NewName))).ToList();
    }

    public static List<(string OldPath, string NewPath)> ExecuteBatchRename(List<RenamePreviewItem> items)
    {
        if (items.Any(i => i.HasConflict))
            throw new InvalidOperationException("Resolve filename conflicts before renaming.");

        var history = new List<(string OldPath, string NewPath)>();
        var tempMap = new List<(string TempPath, string OldPath, string NewPath)>();

        // Phase 1: move to unique temp names to avoid swap collisions
        foreach (var item in items)
        {
            if (string.Equals(item.OriginalPath, item.NewPath, StringComparison.OrdinalIgnoreCase)) continue;
            string dir = Path.GetDirectoryName(item.OriginalPath)!;
            string temp = Path.Combine(dir, $".wtb_tmp_{Guid.NewGuid():N}");
            File.Move(item.OriginalPath, temp);
            tempMap.Add((temp, item.OriginalPath, item.NewPath));
        }

        // Phase 2: move to final names
        foreach (var t in tempMap)
        {
            File.Move(t.TempPath, t.NewPath);
            history.Add((t.OldPath, t.NewPath));
        }
        return history;
    }

    public static void UndoBatchRename(List<(string OldPath, string NewPath)> history)
    {
        var tempMap = new List<(string TempPath, string OldPath)>();
        foreach (var h in history)
        {
            if (!File.Exists(h.NewPath)) continue;
            string temp = Path.Combine(Path.GetDirectoryName(h.NewPath)!, $".wtb_undo_{Guid.NewGuid():N}");
            File.Move(h.NewPath, temp);
            tempMap.Add((temp, h.OldPath));
        }
        foreach (var t in tempMap)
            File.Move(t.TempPath, t.OldPath);
    }

    public static async Task<List<DuplicateGroup>> FindDuplicatesAsync(
        IEnumerable<string> folders, long minSizeBytes, IProgress<string>? status = null, CancellationToken ct = default)
    {
        return await Task.Run(() =>
        {
            var allFiles = new List<FileInfo>();
            var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var dir in folders)
            {
                if (!Directory.Exists(dir)) continue;
                status?.Report($"Scanning {dir}...");
                foreach (var f in Directory.EnumerateFiles(dir, "*", opts))
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        var fi = new FileInfo(f);
                        if (fi.Length >= minSizeBytes) allFiles.Add(fi);
                    }
                    catch { }
                }
            }

            // Stage 1: Group by exact file size
            var sizeGroups = allFiles.GroupBy(f => f.Length).Where(g => g.Count() > 1).ToList();
            status?.Report($"Checking {sizeGroups.Count} potential size groups...");

            // Stage 2: Partial 8KB head+tail hash
            var partialGroups = new Dictionary<string, List<FileInfo>>();
            foreach (var sg in sizeGroups)
            {
                foreach (var fi in sg)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        string ph = ComputePartialHash(fi.FullName, fi.Length);
                        string key = $"{fi.Length}:{ph}";
                        if (!partialGroups.TryGetValue(key, out var list))
                            partialGroups[key] = list = new List<FileInfo>();
                        list.Add(fi);
                    }
                    catch { }
                }
            }

            // Stage 3: Full SHA-256 hash
            var fullGroups = new Dictionary<string, List<string>>();
            foreach (var pg in partialGroups.Values.Where(v => v.Count > 1))
            {
                foreach (var fi in pg)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        string fh = ComputeFullSha256(fi.FullName);
                        string key = $"{fi.Length}:{fh}";
                        if (!fullGroups.TryGetValue(key, out var list))
                            fullGroups[key] = list = new List<string>();
                        list.Add(fi.FullName);
                    }
                    catch { }
                }
            }

            return fullGroups
                .Where(kv => kv.Value.Count > 1)
                .Select(kv =>
                {
                    var parts = kv.Key.Split(':', 2);
                    return new DuplicateGroup(long.Parse(parts[0]), parts[1], kv.Value);
                })
                .OrderByDescending(g => g.FileSize * (g.FilePaths.Count - 1))
                .ToList();
        }, ct);
    }

    private static string ComputePartialHash(string path, long len)
    {
        using var fs = File.OpenRead(path);
        using var sha = SHA256.Create();
        var buf = new byte[4096];
        int r1 = fs.Read(buf, 0, buf.Length);
        sha.TransformBlock(buf, 0, r1, null, 0);
        if (len > 8192)
        {
            fs.Seek(-4096, SeekOrigin.End);
            int r2 = fs.Read(buf, 0, buf.Length);
            sha.TransformBlock(buf, 0, r2, null, 0);
        }
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!);
    }

    private static string ComputeFullSha256(string path)
    {
        using var fs = File.OpenRead(path);
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(fs));
    }

    public static List<ArchiveEntryInfo> ListArchiveEntries(string archivePath)
    {
        using var archive = ArchiveFactory.Open(archivePath);
        return archive.Entries
            .Select(e => new ArchiveEntryInfo(e.Key ?? "", e.Size, e.CompressedSize, e.IsDirectory))
            .ToList();
    }

    public static async Task ExtractArchiveAsync(string archivePath, string outputDir, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        await Task.Run(() =>
        {
            Directory.CreateDirectory(outputDir);
            using var archive = ArchiveFactory.Open(archivePath);
            var entries = archive.Entries.Where(e => !e.IsDirectory).ToList();
            int done = 0;
            foreach (var entry in entries)
            {
                ct.ThrowIfCancellationRequested();
                entry.WriteToDirectory(outputDir, new ExtractionOptions { ExtractFullPath = true, Overwrite = true });
                done++;
                progress?.Report(done * 100.0 / Math.Max(1, entries.Count));
            }
        }, ct);
    }

    public static async Task CreateArchiveAsync(IEnumerable<string> paths, string outputArchive, bool tarGz = false, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        await Task.Run(() =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputArchive))!);
            var allFiles = new List<(string FullPath, string EntryName)>();
            foreach (var p in paths)
            {
                if (File.Exists(p))
                {
                    allFiles.Add((p, Path.GetFileName(p)));
                }
                else if (Directory.Exists(p))
                {
                    string parent = Path.GetDirectoryName(p.TrimEnd('\\')) ?? p;
                    foreach (var f in Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories))
                        allFiles.Add((f, Path.GetRelativePath(parent, f)));
                }
            }

            using var fs = File.Create(outputArchive);
            var type = tarGz ? ArchiveType.Tar : ArchiveType.Zip;
            var comp = tarGz ? CompressionType.GZip : CompressionType.Deflate;
            using var writer = WriterFactory.Open(fs, type, new WriterOptions(comp));
            for (int i = 0; i < allFiles.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                writer.Write(allFiles[i].EntryName, allFiles[i].FullPath);
                progress?.Report((i + 1) * 100.0 / Math.Max(1, allFiles.Count));
            }
        }, ct);
    }

    public static string? ReadZoneIdentifierHostUrl(string filePath)
    {
        try
        {
            string ads = filePath + ":Zone.Identifier";
            if (!File.Exists(ads)) return null;
            string content = File.ReadAllText(ads);
            foreach (var line in content.Split('\n'))
            {
                if (line.StartsWith("HostUrl=", StringComparison.OrdinalIgnoreCase))
                {
                    string url = line[8..].Trim();
                    if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                        return uri.Host;
                }
            }
        }
        catch { }
        return null;
    }

    public static List<OrganizePlanItem> PlanOrganizeDownloads(string folder, int mode /* 0=Category, 1=Extension, 2=SourceDomain */)
    {
        var plan = new List<OrganizePlanItem>();
        if (!Directory.Exists(folder)) return plan;

        foreach (var file in Directory.GetFiles(folder))
        {
            string name = Path.GetFileName(file);
            if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            string sub = mode switch
            {
                1 => string.IsNullOrEmpty(ext) ? "No Extension" : ext.TrimStart('.').ToUpperInvariant(),
                2 => ReadZoneIdentifierHostUrl(file) ?? "Local & Unknown Source",
                _ => ClassifyExtension(ext)
            };

            string targetDir = Path.Combine(folder, sub);
            string targetPath = Path.Combine(targetDir, name);
            plan.Add(new OrganizePlanItem(file, name, sub, targetPath));
        }
        return plan;
    }

    private static string ClassifyExtension(string ext) => ext switch
    {
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".bmp" or ".heic" or ".svg" or ".ico" => "Images",
        ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm" or ".wmv" => "Videos",
        ".mp3" or ".wav" or ".flac" or ".m4a" or ".ogg" or ".aac" => "Audio",
        ".pdf" or ".doc" or ".docx" or ".xls" or ".xlsx" or ".ppt" or ".pptx" or ".txt" or ".md" or ".csv" => "Documents",
        ".zip" or ".rar" or ".7z" or ".tar" or ".gz" or ".iso" => "Archives",
        ".exe" or ".msi" or ".msix" or ".appx" => "Installers",
        ".cs" or ".py" or ".js" or ".ts" or ".json" or ".xml" or ".html" or ".css" => "Code",
        _ => "Other"
    };

    public static List<(string Src, string Dst)> ExecuteOrganize(List<OrganizePlanItem> plan)
    {
        var moved = new List<(string Src, string Dst)>();
        foreach (var item in plan)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(item.TargetPath)!);
            string dst = item.TargetPath;
            int n = 1;
            while (File.Exists(dst))
            {
                dst = Path.Combine(Path.GetDirectoryName(item.TargetPath)!,
                    $"{Path.GetFileNameWithoutExtension(item.TargetPath)}_{n++}{Path.GetExtension(item.TargetPath)}");
            }
            File.Move(item.SourcePath, dst);
            moved.Add((item.SourcePath, dst));
        }
        return moved;
    }

    public static void UndoOrganize(List<(string Src, string Dst)> moved)
    {
        foreach (var m in moved)
        {
            if (File.Exists(m.Dst) && !File.Exists(m.Src))
                File.Move(m.Dst, m.Src);
        }
    }
}
