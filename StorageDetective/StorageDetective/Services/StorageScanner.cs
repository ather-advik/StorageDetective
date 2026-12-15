using Microsoft.Data.Sqlite;
using System.IO;

namespace StorageDetective.Services;

public sealed record ScanProgress(long Files, long Folders, long Errors, string CurrentPath);
public sealed record ScanSummary(long Files, long Folders, long Errors, bool Cancelled);

public sealed class StorageScanner
{
    private readonly string _databasePath;
    public StorageScanner(string databasePath) => _databasePath = databasePath;

    public async Task<ScanSummary> ScanAsync(string scope, IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        string userRoot = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string driveRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? @"C:\";
        string scanRoot = scope switch
        {
            "User Folder" => userRoot,
            "C Drive" or "Both" => driveRoot,
            _ => userRoot
        };

        if (string.IsNullOrWhiteSpace(scanRoot) || !Directory.Exists(scanRoot))
            throw new DirectoryNotFoundException($"Scan location was not found: {scanRoot}");

        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        var cs = new SqliteConnectionStringBuilder { DataSource = _databasePath }.ToString();
        await using var connection = new SqliteConnection(cs);
        await connection.OpenAsync(cancellationToken);

        await using (var setup = connection.CreateCommand())
        {
            setup.CommandText = """
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS entries (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    root_name TEXT NOT NULL, name TEXT NOT NULL, path TEXT NOT NULL,
                    kind TEXT NOT NULL, size_bytes INTEGER NOT NULL, modified_unix REAL NOT NULL
                );
                CREATE INDEX IF NOT EXISTS idx_entries_size ON entries(size_bytes DESC);
                CREATE INDEX IF NOT EXISTS idx_entries_kind ON entries(kind);
                DELETE FROM entries;
                """;
            await setup.ExecuteNonQueryAsync(cancellationToken);
        }

        long files = 0, folders = 0, errors = 0;
        string userFull = Path.GetFullPath(userRoot).TrimEnd(Path.DirectorySeparatorChar);
        string userPrefix = userFull + Path.DirectorySeparatorChar;

        string Classify(string path)
        {
            string full = Path.GetFullPath(path);
            return full.StartsWith(userPrefix, StringComparison.OrdinalIgnoreCase)
                || string.Equals(full, userFull, StringComparison.OrdinalIgnoreCase)
                ? "User Folder" : "C Drive";
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var insert = connection.CreateCommand();
        insert.Transaction = (SqliteTransaction)transaction;
        insert.CommandText = """
            INSERT INTO entries(root_name,name,path,kind,size_bytes,modified_unix)
            VALUES($root,$name,$path,$kind,$size,$modified);
            """;
        var rootParam = insert.Parameters.Add("$root", SqliteType.Text);
        var nameParam = insert.Parameters.Add("$name", SqliteType.Text);
        var pathParam = insert.Parameters.Add("$path", SqliteType.Text);
        var kindParam = insert.Parameters.Add("$kind", SqliteType.Text);
        var sizeParam = insert.Parameters.Add("$size", SqliteType.Integer);
        var modifiedParam = insert.Parameters.Add("$modified", SqliteType.Real);
        await insert.PrepareAsync(cancellationToken);

        async Task AddRow(string path, string kind, long size, DateTime modified)
        {
            rootParam.Value = Classify(path);
            string name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            nameParam.Value = string.IsNullOrEmpty(name) ? path : name;
            pathParam.Value = path;
            kindParam.Value = kind;
            sizeParam.Value = size;
            modifiedParam.Value = new DateTimeOffset(modified).ToUnixTimeSeconds();
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        static long SafeAdd(long a, long b) => b > 0 && a > long.MaxValue - b ? long.MaxValue : a + b;

        async Task<long> ScanDirectory(string directory)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long total = 0;
            string[] children;
            try { children = Directory.GetFileSystemEntries(directory); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                errors++;
                return 0;
            }

            foreach (string child in children)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var attributes = File.GetAttributes(child);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        long size = await ScanDirectory(child);
                        total = SafeAdd(total, size);
                        DateTime modified;
                        try { modified = Directory.GetLastWriteTime(child); }
                        catch { modified = DateTime.MinValue; }
                        await AddRow(child, "Folder", size, modified);
                        folders++;
                    }
                    else
                    {
                        var info = new FileInfo(child);
                        long size = info.Length;
                        total = SafeAdd(total, size);
                        await AddRow(child, "File", size, info.LastWriteTime);
                        files++;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException
                    or System.Security.SecurityException or ArgumentException or NotSupportedException)
                {
                    errors++;
                }

                if ((files + folders) % 250 == 0)
                    progress?.Report(new ScanProgress(files, folders, errors, directory));
            }
            return total;
        }

        try
        {
            long total = await ScanDirectory(scanRoot);
            DateTime rootModified;
            try { rootModified = Directory.GetLastWriteTime(scanRoot); }
            catch { rootModified = DateTime.MinValue; }
            await AddRow(scanRoot, "Root", total, rootModified);
            await transaction.CommitAsync(CancellationToken.None);
            progress?.Report(new ScanProgress(files, folders, errors, scanRoot));
            return new ScanSummary(files, folders, errors, false);
        }
        catch (OperationCanceledException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new ScanSummary(files, folders, errors, true);
        }
    }
}
