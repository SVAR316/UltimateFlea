using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using EFT.InventoryLogic;

namespace UltimateFlea.Client;

internal sealed class TooltipPrices
{
    // A late response from a previous F12 mode can only update its own cache.
    private static volatile TooltipPrices current;
    private readonly CancellationTokenSource refresh = new();
    private volatile Snapshot snapshot;

    public static Dictionary<string, double> Tags => current?.snapshot?.TagPrices;

    public static double Lookup(Item item)
    {
        var data = current?.snapshot;
        return data?.tooltip == true ? Estimate(item, data.prices) : 0;
    }

    public static double Estimate(Item item, Dictionary<string, double> prices)
    {
        if (item == null || prices == null || !prices.TryGetValue(item.StringTemplateId, out var total))
            return 0;

        var magazine = item.TryCast<Magazine>();
        if (magazine == null) return total;

        // Revolvers store each round in a separate chamber instead of a cartridge stack.
        var cylinder = magazine.TryCast<CylinderMagazine>();
        if (cylinder != null)
        {
            foreach (var chamber in cylinder.Camoras)
            {
                var round = chamber.ContainedItem;
                if (round != null) total += prices.GetValueOrDefault(round.StringTemplateId);
            }
            return total;
        }

        var stacks = magazine.Cartridges?._items;
        if (stacks == null) return total;
        for (var i = 0; i < stacks.Count; i++)
        {
            var stack = stacks[i];
            total += stack.StackObjectsCount * prices.GetValueOrDefault(stack.StringTemplateId);
        }
        return total;
    }

    public static void Stop()
    {
        var previous = current;
        current = null;
        previous?.refresh.Cancel();
        previous?.refresh.Dispose();
    }

    public static void Restart()
    {
        Stop();
        var mode = Plugin.FleaPriceTooltip.Value;
        var tags = Plugin.FleaPriceTags.Value;
        if (mode == TooltipMode.Off && tags == TooltipMode.Off) return;

        current = new TooltipPrices();
        _ = current.RefreshAsync(mode, tags, current.refresh.Token);
    }

    private async Task RefreshAsync(TooltipMode mode, TooltipMode tags, CancellationToken token)
    {
        var route = $"/ultimateflea/api/tooltip-prices?forceShow={mode == TooltipMode.On}&forceTags={tags == TooltipMode.On}";

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        var loaded = false;
        try
        {
            do
            {
                try
                {
                    var json = await ServerConfigClient.GetDashboardJsonAsync(route, token).ConfigureAwait(false);
                    var data = JsonSerializer.Deserialize<Snapshot>(json);
                    if (token.IsCancellationRequested) return;
                    snapshot = data with { tooltip = mode != TooltipMode.Off && data.tooltip, tags = tags != TooltipMode.Off && data.tags };
                    var prices = data.prices;
                    if (!loaded && prices != null)
                    {
                        Plugin.Logger.LogInfo($"[UltimateFlea] Loaded {prices.Count} flea tooltip prices.");
                    }
                    loaded = prices != null;
                }
                catch (Exception ex)
                {
                    if (token.IsCancellationRequested) return;
                    snapshot = null;
                    Plugin.Logger.LogWarning($"[UltimateFlea] Tooltip price refresh failed: {ex.Message}");
                }
            }
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private sealed record Snapshot(Dictionary<string, double> prices, bool tooltip = true, bool tags = false)
    {
        public Dictionary<string, double> TagPrices => tags ? prices : null;
    }
}
