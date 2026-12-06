using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

sealed class ItemCatalog
{
    public const string ShopConstraintContract = LeagueSandbox.GameServer.Inventory.Shop.InventoryConstraintsContract;
    readonly HashSet<int> allowed;
    public string CatalogVersion { get; }
    public int Revision { get; }
    public string Patch { get; }
    public string Sha256 { get; }
    public int[] ItemIds { get; }
    public bool RequiresInventoryConstraints { get; }
    readonly string? expectedEngineSha256;
    readonly ContentIdentity? expectedContent;
    bool runtimeIdentityVerified;
    ItemCatalog(string version, int revision, string patch, string hash, int[] ids, bool requiresConstraints,
        string? engineSha256, ContentIdentity? content)
    {
        CatalogVersion = version; Revision = revision; Patch = patch; Sha256 = hash; ItemIds = ids;
        allowed = ids.ToHashSet();
        RequiresInventoryConstraints = requiresConstraints;
        expectedEngineSha256 = engineSha256;
        expectedContent = content;
    }
    public bool Allows(int id) => allowed.Contains(id);
    public void ValidateRuntime(string configText)
    {
        if (Revision < 2) return;
        var actualEngine = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(LeagueSandbox.GameServer.Game).Assembly.Location))).ToLowerInvariant();
        if (!string.Equals(actualEngine, expectedEngineSha256, StringComparison.Ordinal))
            throw new ArgumentException("Item catalog: runtime engine differs from accepted revision2 hash.");
        using var config = JsonDocument.Parse(configText, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        if (!config.RootElement.TryGetProperty("gameInfo", out var info)
            || !info.TryGetProperty("CONTENT_PATH", out var path) || path.ValueKind != JsonValueKind.String)
            throw new ArgumentException("Item catalog: revision2 requires explicit CONTENT_PATH.");
        ContentIdentity.RequireMatch(path.GetString() ?? "", expectedContent!);
        runtimeIdentityVerified = true;
    }
    public object Metadata => new { catalogVersion = CatalogVersion, revision = Revision, patch = Patch, sha256 = Sha256,
        itemIds = ItemIds, membershipEnforced = true, constraintsEnforced = RequiresInventoryConstraints,
        inventoryConstraintContract = RequiresInventoryConstraints ? ShopConstraintContract : null,
        constraintEnforcementOwner = RequiresInventoryConstraints ? "engine_shop" : null,
        runtimeIdentityVerified, engineSha256 = expectedEngineSha256, contentIdentity = expectedContent };
    public static ItemCatalog Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        using var document = JsonDocument.Parse(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
        var root = document.RootElement;
        void Need(bool valid, string message) { if (!valid) throw new ArgumentException("Item catalog: " + message); }
        Need(root.GetProperty("schemaVersion").GetInt32() == 1, "unsupported schemaVersion.");
        Need(root.GetProperty("status").GetString() == "accepted", "only accepted catalogs can be enforced.");
        Need(root.GetProperty("mapId").GetInt32() == 11, "mapId must be 11.");
        var patch = root.GetProperty("patch").GetString(); Need(patch == "4.20.1", "patch must be 4.20.1.");
        var policy = root.GetProperty("policy");
        Need(policy.GetProperty("onUnsupportedItem").GetString() == "reject" && policy.GetProperty("errorCode").GetString() == "unsupported_item", "policy must reject unsupported items explicitly.");
        bool requiresConstraints = false;
        if (policy.TryGetProperty("requireInventoryConstraints", out var strict))
        {
            Need(strict.ValueKind is JsonValueKind.True or JsonValueKind.False, "requireInventoryConstraints must be boolean.");
            requiresConstraints = strict.GetBoolean();
        }
        var constraintContract = policy.TryGetProperty("inventoryConstraintContract", out var contract) ? contract.GetString() : null;
        Need(!requiresConstraints || constraintContract == ShopConstraintContract,
            "strict inventory policy requires the supported inventoryConstraintContract: " + ShopConstraintContract + ".");
        Need(constraintContract == null || constraintContract == ShopConstraintContract, "unsupported inventoryConstraintContract.");
        var ids = root.GetProperty("itemIds").EnumerateArray().Select(id => id.GetInt32()).ToArray();
        Need(ids.Length > 0 && ids.All(id => id > 0 && id < 5000) && ids.Distinct().Count() == ids.Length, "itemIds must be unique non-rune IDs.");
        var version = root.GetProperty("catalogVersion").GetString();
        Need(!string.IsNullOrWhiteSpace(version), "catalogVersion required.");
        var revision = root.GetProperty("revision").GetInt32(); Need(revision >= 1, "revision must be positive.");
        string? engineSha256 = null;
        ContentIdentity? content = null;
        if (revision >= 2)
        {
            var validation = root.GetProperty("validation");
            engineSha256 = validation.GetProperty("engineSha256").GetString()?.ToLowerInvariant();
            Need(engineSha256 != null && engineSha256.Length == 64
                && engineSha256.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'), "invalid revision2 engine hash.");
            content = ContentIdentity.FromJson(validation.GetProperty("contentIdentity"));
        }
        return new ItemCatalog(version!, revision, patch!, Convert.ToHexString(SHA256.HashData(bytes)), ids.OrderBy(id => id).ToArray(), requiresConstraints, engineSha256, content);
    }
}

sealed class RequestFailureException : ArgumentException
{
    public string Code { get; }
    public RequestFailureException(string code, string message) : base(message) { Code = code; }
}
