using System.Text.Json.Serialization;

namespace UltimateFlea.Configs;

/// <summary>
/// Optional overrides on top of SPT 5's native flea level lock (RagfairLevelToTrade on handbook
/// categories and items). Nothing here is needed for the lock itself; the file only changes values.
/// </summary>
public record LevelLocksConfig
{
    /// <summary>On: apply the overrides below. Off: SPT's own values are restored.</summary>
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>Overrides globals RagFair.minUserLevel (flea unlock level). 0 keeps the SPT value.</summary>
    [JsonPropertyName("minUserLevel")]
    public int MinUserLevel { get; set; }

    /// <summary>Replace native levels within configured handbook branches. The most specific rule wins.</summary>
    [JsonPropertyName("overrideChildLevels")]
    public bool OverrideChildLevels { get; set; }

    /// <summary>Temporarily open the flea from level one, keeping the saved rules intact.</summary>
    [JsonPropertyName("unlockAllLevels")]
    public bool UnlockAllLevels { get; set; }

    /// <summary>Item TPL -> RagfairLevelToTrade of that item. 0 clears the item's own lock, -1 = never tradeable.</summary>
    [JsonPropertyName("items")]
    public Dictionary<string, int> Items { get; set; } = new();

    /// <summary>Handbook category ID -> RagfairLevelToTrade of that category (children inherit it). 0 clears the category's own lock.</summary>
    [JsonPropertyName("categories")]
    public Dictionary<string, int> Categories { get; set; } = new();

    // Keys of the SPT 4 self-made lock module. Read only so an old levels.json still loads; they are
    // ignored (one warning) and dropped on the next save.
    [JsonPropertyName("baseTable")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BaseTable { get; set; }

    [JsonPropertyName("useSptDefaults")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? UseSptDefaults { get; set; }

    [JsonPropertyName("lockBuying")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LockBuying { get; set; }

    [JsonPropertyName("lockSelling")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LockSelling { get; set; }
}
