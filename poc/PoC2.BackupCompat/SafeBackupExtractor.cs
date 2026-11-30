using System.IO.Compression;
using System.Text.Json;

namespace PoC2.BackupCompat;

public sealed record BackupManifest(string? AppName, string? AppVersion, string? BackupTime, string? DbName);

public sealed record ExtractedBackupLayout(
    string ExtractRoot,
    string SqlFilePath,
    string? AssetsDir,
    BackupManifest? Manifest,
    bool HasWrapperDirectory,
    int AssetCount);

public static class SafeBackupExtractor
{
    public const long DefaultMaxTotalBytes = 512L * 1024 * 1024; // 512 MB
    public const int DefaultMaxEntries = 50_000;

    public static ExtractedBackupLayout ExtractAndValidate(
        string zipPath,
        string destinationDir,
        long maxTotalBytes = DefaultMaxTotalBytes,
        int maxEntries = DefaultMaxEntries)
    {
        if (!File.Exists(zipPath))
            throw new FileNotFoundException("Backup archive not found.", zipPath);

        if (Directory.Exists(destinationDir))
            Directory.Delete(destinationDir, recursive: true);
        Directory.CreateDirectory(destinationDir);

        string destRootFull = Path.GetFullPath(destinationDir);
        if (!destRootFull.EndsWith(Path.DirectorySeparatorChar))
            destRootFull += Path.DirectorySeparatorChar;

        long totalUncompressed = 0;
        int entryCount = 0;

        using (var archive = ZipFile.OpenRead(zipPath))
        {
            foreach (var entry in archive.Entries)
            {
                entryCount++;
                if (entryCount > maxEntries)
                    throw new InvalidDataException($"Zip entry count exceeded limit ({maxEntries}).");

                // 防止绝对路径、盘符、UNC 或 .. 穿越
                string normalized = entry.FullName.Replace('\\', '/');
                if (string.IsNullOrEmpty(normalized) || normalized.StartsWith('/') || normalized.Contains(':'))
                    throw new InvalidDataException($"Unsafe zip entry path: {entry.FullName}");

                string targetFull = Path.GetFullPath(Path.Combine(destRootFull, normalized));
                if (!targetFull.StartsWith(destRootFull, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"Zip Slip path traversal detected: {entry.FullName}");

                if (normalized.EndsWith('/'))
                {
                    Directory.CreateDirectory(targetFull);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(targetFull)!);
                using var src = entry.Open();
                using var dst = new FileStream(targetFull, FileMode.CreateNew, FileAccess.Write, FileShare.None);

                byte[] buffer = new byte[81920];
                int read;
                while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                {
                    totalUncompressed += read;
                    if (totalUncompressed > maxTotalBytes)
                        throw new InvalidDataException($"Zip uncompressed size exceeded limit ({maxTotalBytes} bytes).");
                    dst.Write(buffer, 0, read);
                }
            }
        }

        // 支持根目录直接存放，或外层包裹一层目录（如真实备份 temp_<uuid>/...）
        string contentRoot = destRootFull.TrimEnd(Path.DirectorySeparatorChar);
        bool hasWrapper = false;
        var rootSqls = Directory.GetFiles(contentRoot, "*.sql", SearchOption.TopDirectoryOnly);
        if (rootSqls.Length == 0)
        {
            var topDirs = Directory.GetDirectories(contentRoot);
            var topFiles = Directory.GetFiles(contentRoot);
            if (topDirs.Length == 1 && topFiles.Length == 0)
            {
                contentRoot = topDirs[0];
                hasWrapper = true;
            }
        }

        var sqlFiles = Directory.GetFiles(contentRoot, "*.sql", SearchOption.TopDirectoryOnly);
        if (sqlFiles.Length != 1)
            throw new InvalidDataException($"Expected exactly 1 SQL file in backup, found {sqlFiles.Length}.");

        BackupManifest? manifest = null;
        string manifestPath = Path.Combine(contentRoot, "backup-manifest.json");
        if (File.Exists(manifestPath))
        {
            using var fs = File.OpenRead(manifestPath);
            using var doc = JsonDocument.Parse(fs);
            var root = doc.RootElement;
            string? appName = root.TryGetProperty("appName", out var a) ? a.GetString() : null;
            string? appVer = root.TryGetProperty("appVersion", out var v) ? v.GetString() : null;
            string? bakTime = root.TryGetProperty("backupTime", out var t) ? t.GetString() : null;
            string? dbName = root.TryGetProperty("dbName", out var d) ? d.GetString() : null;
            manifest = new BackupManifest(appName, appVer, bakTime, dbName);

            if (!string.Equals(appName, "MoneyPOS", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(dbName, "money_pos", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Unsupported backup manifest: appName={appName}, dbName={dbName}");
            }
        }

        string assetsPath = Path.Combine(contentRoot, "assets");
        string? actualAssets = Directory.Exists(assetsPath) ? assetsPath : null;
        int assetCount = actualAssets is null ? 0 : Directory.GetFiles(actualAssets, "*", SearchOption.AllDirectories).Length;

        return new ExtractedBackupLayout(contentRoot, sqlFiles[0], actualAssets, manifest, hasWrapper, assetCount);
    }
}
