using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace UltimateFlea.Economy;

// Пишем в Templates.Prices и ItemPriceOverrideRouble, новые офферы подхватят.
[Injectable(InjectionType.Singleton)]
public class PriceApplier(
    ConfigManager configManager,
    TemplateTable templates,
    RagfairConfig ragfairConfig)
{
    // The engine owns the lock for both SetPrice and Restore. LocalPriceSource reads
    // these very tables, so never seed the next market from our last marked-up price.
    private readonly Dictionary<MongoId, (double? Price, double? Override)> _originals = new();

    public void Restore()
    {
        var overrides = ragfairConfig.Dynamic.ItemPriceOverrideRouble;
        foreach (var (tpl, original) in _originals)
        {
            if (original.Price is { } price) templates.Prices[tpl] = price;
            else templates.Prices.Remove(tpl);
            if (original.Override is { } value) overrides[tpl] = value;
            else overrides.Remove(tpl);
        }
        _originals.Clear();
    }

    public void SetPrice(MongoId tpl, double price)
    {
        // priceSource = "spt": SPT's own flea pricing stays in charge.
        if (configManager.Mod.IsSptPricing)
        {
            return;
        }

        if (!_originals.ContainsKey(tpl))
        {
            _originals[tpl] = (templates.Prices.TryGetValue(tpl, out var old) ? old : null,
                ragfairConfig.Dynamic.ItemPriceOverrideRouble.TryGetValue(tpl, out var prior) ? prior : null);
        }

        var rounded = Math.Max(1, Math.Round(price));

        templates.Prices[tpl] = rounded;
        ragfairConfig.Dynamic.ItemPriceOverrideRouble[tpl] = rounded;
    }
}
