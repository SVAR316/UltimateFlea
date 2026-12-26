using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UltimateFlea.Client.Patches;

namespace UltimateFlea.Client
{
    public enum TooltipMode { Server, On, Off }

    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.sptushonka.core")]
    public class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.zloymolodoy.ultimateflea";
        public const string PluginName = "UltimateFlea Client";
        public const string PluginVersion = "2.1.0";

        internal static ManualLogSource Logger;
        internal static ConfigEntry<bool> QuickListFromStash;
        internal static ConfigEntry<string> QuickListPriceMode;
        internal static ConfigEntry<TooltipMode> FleaPriceTooltip;
        internal static ConfigEntry<TooltipMode> FleaPriceTags;

        public override void Load()
        {
            Logger = Log;

            FleaPriceTooltip = Config.Bind(
                "Selling", "FleaPriceTooltip", TooltipMode.Server,
                "Show the flea reference price per item on hover. Server follows the web dashboard. On and Off override it locally.");

            FleaPriceTags = Config.Bind(
                "Selling", "FleaPriceTags", TooltipMode.Server,
                "Show compact flea prices on inventory items. Server follows the web dashboard. On and Off override it locally.");

            QuickListFromStash = Config.Bind(
                "Selling",
                "QuickListFromStash",
                true,
                "Show UltimateFlea: List in stash context menu and list immediately");

            QuickListPriceMode = Config.Bind(
                "Selling",
                "QuickListPriceMode",
                "avg",
                "Quick list price: min, avg or max flea price (synced from the server)");

            ServerConfigClient.Sync();

            TryEnable(new GridTooltipPatch());
            TryEnable(new FleaPriceTooltipPatch());
            ClassInjector.RegisterTypeInIl2Cpp<PriceTagCellEvents>();
            TryEnable(new PriceTagInitPatch());
            TryEnable(new PriceTagUpdatePatch());
            TryEnable(new PriceTagKillPatch());
            TryEnable(new PriceTagCounterPatch());
            TryEnable(new PriceTagMagazinePatch());
            AddComponent<PriceTagUpdater>();
            FleaPriceTags.SettingChanged += (_, _) => TooltipPrices.Restart();
            FleaPriceTooltip.SettingChanged += (_, _) => TooltipPrices.Restart();
            TooltipPrices.Restart();

            TryEnable(new StashQuickListPatch());
            TryEnable(new StashQuickListButtonPatch());
        }

        public override bool Unload()
        {
            TooltipPrices.Stop();
            return base.Unload();
        }

        private static void TryEnable(SPTushonka.Reflection.Patching.ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (System.Exception ex)
            {
                Logger.LogError($"[UltimateFlea] Failed to enable {patch.GetType().Name}: {ex.Message}");
            }
        }
    }
}
