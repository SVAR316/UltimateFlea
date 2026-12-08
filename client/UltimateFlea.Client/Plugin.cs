using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UltimateFlea.Client.Patches;

namespace UltimateFlea.Client
{
    [BepInPlugin("com.zloymolodoy.ultimateflea", "UltimateFlea Client", "1.3.3")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> QuickListFromStash;
        internal static ConfigEntry<string> QuickListPriceMode;

        private void Awake()
        {
            Log = Logger;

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

            new RagfairUpdateSettingsPatch().Enable();
            new SellLevelLockPatch().Enable();
            new BuyLevelLockShowPatch().Enable();
            new BuyLevelLockStatusPatch().Enable();
            new RagfairScreenLockSpritePatch().Enable();
            new CategoryLevelLabelPatch().Enable();
            new CategoryShowPatch().Enable();
            new StashQuickListPatch().Enable();
            new StashQuickListButtonPatch().Enable();
        }
    }
}
