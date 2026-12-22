using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using UltimateFlea.Client.Patches;

namespace UltimateFlea.Client
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.sptushonka.core")]
    public class Plugin : BasePlugin
    {
        public const string PluginGuid = "com.zloymolodoy.ultimateflea";
        public const string PluginName = "UltimateFlea Client";
        public const string PluginVersion = "2.0.0";

        internal static ManualLogSource Logger;
        internal static ConfigEntry<bool> QuickListFromStash;
        internal static ConfigEntry<string> QuickListPriceMode;

        public override void Load()
        {
            Logger = Log;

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

            TryEnable(new StashQuickListPatch());
            TryEnable(new StashQuickListButtonPatch());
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
