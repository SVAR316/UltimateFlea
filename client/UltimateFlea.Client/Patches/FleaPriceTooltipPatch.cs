using System;
using System.Reflection;
using EFT.UI;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace UltimateFlea.Client.Patches;

// SimpleTooltip is shared by many screens. Only decorate calls made by a grid item.
public class GridTooltipPatch : ModulePatch
{
    [ThreadStatic] internal static double UnitPrice;

    protected override MethodBase GetTargetMethod() =>
        AccessTools.Method(typeof(GridItemView), "ShowTooltip", Type.EmptyTypes);

    [PatchPrefix]
    public static void Prefix(GridItemView __instance)
    {
        UnitPrice = 0;
        try
        {
            if (Plugin.FleaPriceTooltip.Value == TooltipMode.Off ||
                !__instance.IsSearched || !__instance.Examined) return;

            UnitPrice = TooltipPrices.Lookup(__instance.Item);
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogDebug($"[UltimateFlea] Tooltip unavailable: {ex.Message}");
        }
    }

    [PatchPostfix]
    public static void Postfix() => UnitPrice = 0;
}

public class FleaPriceTooltipPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(SimpleTooltip), "Show");

    [PatchPrefix]
    public static void Prefix(ref string text)
    {
        var price = GridTooltipPatch.UnitPrice;
        if (price <= 0 || string.IsNullOrEmpty(text)) return;

        var label = QuickListState.L("Барахолка за шт.", "Flea price per item");
        text += $"\n<color=#B9D89B>{label}: ~{QuickListState.FormatMoney(price)}</color>";
    }
}
