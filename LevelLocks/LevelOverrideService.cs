using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Ragfair;

namespace UltimateFlea.LevelLocks;

// Thin wrapper over SPT 5's native flea level lock. SPT reads RagfairLevelToTrade from the item
// template and from every handbook category up the item's chain (RagfairLevelService), so this
// service only writes the user's overrides into those fields. The original SPT values are
// snapshotted on first touch and restored before every re-apply, so removing an override (or
// disabling the module) brings the SPT default back without a restart.
[Injectable(InjectionType.Singleton)]
public class LevelOverrideService(
    ISptLogger<LevelOverrideService> logger,
    ConfigManager configManager,
    TemplateTable templates,
    GlobalTable globals,
    RagfairLevelService sptLevels)
{
    private readonly object _gate = new();

    // Original values, captured the first time an override touches the field.
    private readonly Dictionary<MongoId, int> _originalItems = new();
    private readonly Dictionary<MongoId, int?> _originalCategories = new();
    private double? _originalMinUserLevel;
    private bool _minUserLevelTouched;

    private int _appliedItems;
    private int _appliedCategories;

    public bool Enabled => configManager.Mod.Enabled && configManager.Levels.Enabled;

    public LevelOverrideStatus GetStatus()
    {
        lock (_gate)
        {
            var ragfair = globals.Configuration.RagFair;
            return new LevelOverrideStatus(
                Enabled,
                sptLevels.Enabled,
                (int)ragfair.MinUserLevel,
                _minUserLevelTouched,
                _appliedItems,
                _appliedCategories);
        }
    }

    public void Apply()
    {
        lock (_gate)
        {
            Restore();

            _appliedItems = 0;
            _appliedCategories = 0;

            if (!Enabled)
            {
                logger.Info("[UltimateFlea] Level overrides disabled: SPT's native flea level lock is untouched.");
                return;
            }

            var cfg = configManager.Levels;

            foreach (var (raw, level) in cfg.Items)
            {
                if (!TryParse(raw, level, "items", out var id))
                {
                    continue;
                }

                if (!templates.Items.TryGetValue(id, out var item) || item.Properties is null)
                {
                    logger.Warning($"[UltimateFlea] levels.json items: unknown item {raw}, ignored.");
                    continue;
                }

                _originalItems.TryAdd(id, item.Properties.RagfairLevelToTrade);
                item.Properties.RagfairLevelToTrade = level;
                _appliedItems++;
            }

            var categories = templates.Handbook.Categories.ToDictionary(c => c.Id);
            foreach (var (raw, level) in cfg.Categories)
            {
                if (!TryParse(raw, level, "categories", out var id))
                {
                    continue;
                }

                if (!categories.TryGetValue(id, out var category))
                {
                    logger.Warning($"[UltimateFlea] levels.json categories: unknown handbook category {raw}, ignored.");
                    continue;
                }

                _originalCategories.TryAdd(id, category.RagfairLevelToTrade);
                category.RagfairLevelToTrade = level;
                _appliedCategories++;
            }

            if (cfg.MinUserLevel > 0)
            {
                var ragfair = globals.Configuration.RagFair;
                if (!_minUserLevelTouched)
                {
                    _originalMinUserLevel = ragfair.MinUserLevel;
                    _minUserLevelTouched = true;
                }

                ragfair.MinUserLevel = cfg.MinUserLevel;
            }

            logger.Success(
                $"[UltimateFlea] Level overrides applied on top of SPT's native lock: {_appliedItems} items, " +
                $"{_appliedCategories} categories" +
                (cfg.MinUserLevel > 0 ? $", flea unlock level {cfg.MinUserLevel}." : "."));
        }
    }

    private void Restore()
    {
        foreach (var (id, original) in _originalItems)
        {
            if (templates.Items.TryGetValue(id, out var item) && item.Properties is not null)
            {
                item.Properties.RagfairLevelToTrade = original;
            }
        }

        _originalItems.Clear();

        if (_originalCategories.Count > 0)
        {
            var categories = templates.Handbook.Categories.ToDictionary(c => c.Id);
            foreach (var (id, original) in _originalCategories)
            {
                if (categories.TryGetValue(id, out var category))
                {
                    category.RagfairLevelToTrade = original;
                }
            }

            _originalCategories.Clear();
        }

        if (_minUserLevelTouched && _originalMinUserLevel is { } min)
        {
            globals.Configuration.RagFair.MinUserLevel = min;
        }

        _minUserLevelTouched = false;
        _originalMinUserLevel = null;
    }

    private bool TryParse(string raw, int level, string section, out MongoId id)
    {
        id = default;
        if (!MongoId.IsValidMongoId(raw))
        {
            logger.Warning($"[UltimateFlea] Ignoring invalid ID in levels.json {section}: '{raw}'");
            return false;
        }

        if (level < -1)
        {
            logger.Warning($"[UltimateFlea] levels.json {section} {raw}: level {level} is invalid (use -1, 0 or a positive level), ignored.");
            return false;
        }

        id = new MongoId(raw);
        return true;
    }
}

/// <param name="Enabled">Overrides are switched on (mod and levels.json).</param>
/// <param name="SptLockEnabled">SPT's own per-category lock is on (globals RagfairMinUserLevelByCategory).</param>
/// <param name="MinUserLevel">Effective flea unlock level right now.</param>
/// <param name="MinUserLevelOverridden">levels.json minUserLevel is currently applied.</param>
public readonly record struct LevelOverrideStatus(
    bool Enabled,
    bool SptLockEnabled,
    int MinUserLevel,
    bool MinUserLevelOverridden,
    int Items,
    int Categories);
