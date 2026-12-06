using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// Matches Common-ContentIdentity.ps1 byte for byte. Only repository metadata
// and build output directories are excluded; all game content extensions count.
sealed record ContentIdentity(string Kind, string FingerprintSha256, int FileCount)
{
    public const string Contract = "content-path-sha256-v1";

    public static ContentIdentity FromJson(JsonElement identity)
    {
        var result = new ContentIdentity(identity.GetProperty("kind").GetString() ?? "",
            identity.GetProperty("fingerprintSha256").GetString() ?? "", identity.GetProperty("fileCount").GetInt32());
        if (result.Kind != Contract || result.FileCount < 1 || result.FingerprintSha256.Length != 64
            || result.FingerprintSha256.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
            throw new ArgumentException("Item catalog: invalid revision2 Content identity.");
        return result;
    }

    public static ContentIdentity Compute(string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(contentRoot) || !Directory.Exists(contentRoot))
            throw new ArgumentException("Item catalog: revision2 requires an existing explicit CONTENT_PATH.");
        var root = Path.GetFullPath(contentRoot);
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Visit(DirectoryInfo directory)
        {
            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new ArgumentException("Item catalog: Content links are unsupported: " + directory.FullName);
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                if (entry.Name.Equals(".git", StringComparison.OrdinalIgnoreCase)
                    || entry.Name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                    || entry.Name.Equals("obj", StringComparison.OrdinalIgnoreCase)) continue;
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new ArgumentException("Item catalog: Content links are unsupported: " + entry.FullName);
                if (entry is DirectoryInfo subdirectory) Visit(subdirectory);
                else
                {
                    using var stream = File.OpenRead(entry.FullName);
                    using var hash = SHA256.Create();
                    files.Add(Path.GetRelativePath(root, entry.FullName).Replace('\\', '/'), Convert.ToHexString(hash.ComputeHash(stream)).ToLowerInvariant());
                }
            }
        }
        Visit(new DirectoryInfo(root));
        var canonical = new StringBuilder();
        foreach (var entry in files) canonical.Append(entry.Key).Append('\0').Append(entry.Value).Append('\n');
        return new ContentIdentity(Contract, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()))).ToLowerInvariant(), files.Count);
    }

    public static ContentIdentity RequireMatch(string contentRoot, ContentIdentity expected)
    {
        var actual = Compute(contentRoot);
        if (actual != expected) throw new ArgumentException("Item catalog: current runtime Content differs from accepted revision2 hashes.");
        return actual;
    }
}
