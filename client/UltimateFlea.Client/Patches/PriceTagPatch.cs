using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SPTushonka.Reflection.Patching;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UltimateFlea.Client.Patches;

// Unity recycles inventory views. Keep one non-interactive tag per live view.
internal sealed class PriceTag
{
    private static readonly Dictionary<IntPtr, PriceTag> Active = new();
    private static readonly HashSet<PriceTag> Pending = new();
    private static readonly List<PriceTag> Batch = new();
    private readonly GridItemView view;
    private readonly IntPtr key;
    private RectTransform panelRect;
    private TextMeshProUGUI label;
    private double displayed;

    private PriceTag(GridItemView view)
    {
        this.view = view;
        key = view.Pointer;
    }

    public static void Track(GridItemView view)
    {
        if (!Active.TryGetValue(view.Pointer, out var tag))
        {
            tag = new PriceTag(view);
            Active.Add(view.Pointer, tag);
            if (view.GetComponent<PriceTagCellEvents>() == null)
                view.gameObject.AddComponent<PriceTagCellEvents>();
        }
        Pending.Add(tag);
    }

    public static void Remove(GridItemView view)
    {
        if (!Active.Remove(view.Pointer, out var tag)) return;
        Pending.Remove(tag);
        if (tag.panelRect != null) UnityEngine.Object.Destroy(tag.panelRect.gameObject);
    }

    public static void Reposition(ItemView view)
    {
        if (Active.TryGetValue(view.Pointer, out var tag)) Pending.Add(tag);
    }

    public static void Refresh(Dictionary<string, double> prices, bool refreshAll)
    {
        if (refreshAll) Pending.UnionWith(Active.Values);
        if (Pending.Count == 0) return;
        // Resolve the inventory's layout once per batch before measuring the counter and icons.
        if (prices != null) Canvas.ForceUpdateCanvases();
        Batch.AddRange(Pending);
        Pending.Clear();
        foreach (var tag in Batch)
        {
            if (tag.view == null) Active.Remove(tag.key);
            else if (tag.view.isActiveAndEnabled) tag.Render(prices);
        }
        Batch.Clear();
    }

    private void Render(Dictionary<string, double> prices)
    {
        try
        {
            var price = prices != null && view.IsSearched && view.Examined
                ? TooltipPrices.Estimate(view.Item, prices) : 0d;

            if (price <= 0)
            {
                if (panelRect != null) panelRect.gameObject.SetActive(false);
                displayed = 0;
                return;
            }
            if (label == null)
            {
                label = CreateLabel();
                displayed = 0;
            }
            if (price != displayed) label.text = "~" + Compact(price);
            displayed = price;
            Layout();
            if (!panelRect.gameObject.activeSelf) panelRect.gameObject.SetActive(true);
        }
        catch (Exception ex)
        {
            Plugin.Logger.LogDebug($"[UltimateFlea] Could not render price tag: {ex.Message}");
        }
    }

    internal static string Compact(double price)
    {
        if (price >= 1_000_000) return (price / 1_000_000).ToString("0.#", CultureInfo.InvariantCulture) + "m";
        if (price >= 1_000) return Math.Floor(price / 1_000).ToString("0", CultureInfo.InvariantCulture) + "k";
        return price.ToString("0", CultureInfo.InvariantCulture);
    }

    private void Layout()
    {
        var cell = view.transform.Cast<RectTransform>();
        var bounds = cell.rect;
        var counter = view.ItemValue;
        var nativeSize = counter != null && counter.fontSize > 0 ? counter.fontSize : 14f;
        label.fontSize = Math.Clamp(nativeSize * 0.77f, 9f, 11f);
        var measured = label.GetPreferredValues(label.text);
        var width = Math.Min(MathF.Ceiling(measured.x) + 5, Math.Max(1, bounds.width - 4));
        var height = MathF.Ceiling(label.fontSize) + 3;
        panelRect.sizeDelta = new Vector2(width, height);

        // Work in cell coordinates so UI scaling and rotated items use the same margins.
        var y = 2f;
        // Counter text may still be waiting for the canvas rebuild on the first frame.
        if (counter != null && counter.isActiveAndEnabled && !string.IsNullOrWhiteSpace(counter.text))
        {
            var countSize = counter.GetPreferredValues(counter.text);
            if (width + countSize.x + 6 > bounds.width)
                y = Math.Max(y, MathF.Ceiling(countSize.y) + 3);
        }
        var bottom = view.BottomPanel;
        if (bottom != null)
        {
            foreach (var graphic in bottom.GetComponentsInChildren<Graphic>())
            {
                if (!graphic.enabled || graphic.color.a <= 0.01f || graphic == counter) continue;
                var rect = graphic.rectTransform;
                var area = rect.rect;
                var text = graphic.TryCast<TextMeshProUGUI>();
                if (text != null)
                {
                    if (string.IsNullOrWhiteSpace(text.text)) continue;
                    // The text container can span the entire item even for a short count.
                    if (text.havePropertiesChanged) text.ForceMeshUpdate();
                    var ink = text.textBounds;
                    if (ink.size.x > 0)
                        area = Rect.MinMaxRect(ink.min.x, ink.min.y, ink.max.x, ink.max.y);
                }
                var a = cell.InverseTransformPoint(rect.TransformPoint(area.min));
                var b = cell.InverseTransformPoint(rect.TransformPoint(area.max));
                var left = Math.Min(a.x, b.x) - bounds.xMin;
                var right = Math.Max(a.x, b.x) - bounds.xMin;
                var top = Math.Max(a.y, b.y) - bounds.yMin;
                if (left >= width + 4 || right <= 0 || top <= 0 || top > bounds.height * 0.6f) continue;
                y = Math.Max(y, top + 2);
            }
        }
        panelRect.anchoredPosition = new Vector2(2, Math.Min(y, Math.Max(2, bounds.height - height - 2)));
    }

    private TextMeshProUGUI CreateLabel()
    {
        var font = view.Caption != null ? view.Caption.font : view.ItemValue.font;
        var panel = new GameObject("UltimateFlea.Price", Il2CppType.Of<RectTransform>());
        var rect = panel.transform.Cast<RectTransform>();
        panelRect = rect;
        rect.SetParent(view.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        var background = panel.AddComponent<Image>();
        background.raycastTarget = false;
        background.color = new Color(0.03f, 0.035f, 0.04f, 0.82f);

        var child = new GameObject("Price", Il2CppType.Of<RectTransform>());
        var textRect = child.transform.Cast<RectTransform>();
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        var text = child.AddComponent<TextMeshProUGUI>();
        text.raycastTarget = false;
        text.font = font;
        text.color = new Color(0.91f, 0.87f, 0.76f);
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = false;
        text.enableWordWrapping = false;
        panel.SetActive(false);
        return text;
    }
}

// Inventory grids can be populated while hidden. Measure them when they become visible.
public sealed class PriceTagCellEvents(IntPtr ptr) : MonoBehaviour(ptr)
{
    public void OnEnable() => QueueLayout();
    public void OnRectTransformDimensionsChange() => QueueLayout();

    private void QueueLayout()
    {
        var view = GetComponent<GridItemView>();
        if (view != null) PriceTag.Reposition(view);
    }
}

// Only touch Unity objects on the main thread, after the async refresh publishes a new table.
public sealed class PriceTagUpdater(IntPtr ptr) : MonoBehaviour(ptr)
{
    private static Dictionary<string, double> previous;

    public void LateUpdate()
    {
        var prices = TooltipPrices.Tags;
        PriceTag.Refresh(prices, !ReferenceEquals(previous, prices));
        previous = prices;
    }
}

public class PriceTagInitPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GridItemView), "Init");

    [PatchPostfix]
    public static void Postfix(GridItemView __instance) => PriceTag.Track(__instance);
}

public class PriceTagUpdatePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GridItemView), "UpdateInfo");

    [PatchPostfix]
    public static void Postfix(GridItemView __instance) => PriceTag.Track(__instance);
}

public class PriceTagKillPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GridItemView), "Kill");

    [PatchPrefix]
    public static void Prefix(GridItemView __instance) => PriceTag.Remove(__instance);
}

public class PriceTagCounterPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GridItemView), "UpdateValueText");

    [PatchPostfix]
    public static void Postfix(GridItemView __instance) => PriceTag.Reposition(__instance);
}

public class PriceTagMagazinePatch : ModulePatch
{
    protected override MethodBase GetTargetMethod() =>
        AccessTools.DeclaredMethod(typeof(GridItemView), "EFT.IMagazineChangedHandler.OnMagazineChange");

    [PatchPostfix]
    public static void Postfix(GridItemView __instance, EFT.InventoryLogic.Magazine __0)
    {
        if (__instance.Item?.Pointer == __0?.Pointer) PriceTag.Reposition(__instance);
    }
}
