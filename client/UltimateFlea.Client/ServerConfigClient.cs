using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using SPTushonka.Common.Http;

namespace UltimateFlea.Client
{
    /// <summary>
    /// Pulls the quick list settings (quickListFromStash, quickListPriceMode) from the server mod.
    /// </summary>
    internal static class ServerConfigClient
    {
        // Dashboard routes return plain JSON. SPT 5's GetJsonAsync expects packed game responses.
        internal static Task<string> GetDashboardJsonAsync(string route, CancellationToken token = default)
        {
            var url = new Uri(new Uri(RequestHandler.Host), route);
            return RequestHandler.HttpClient.HttpClient.GetStringAsync(url, token);
        }

        public static void Sync()
        {
            try
            {
                var json = GetDashboardJsonAsync("/ultimateflea/api/config/mod").GetAwaiter().GetResult();
                var mod = JsonSerializer.Deserialize<ModConfigDto>(json);
                if (mod == null)
                {
                    return;
                }

                if (Plugin.QuickListFromStash != null)
                {
                    Plugin.QuickListFromStash.Value = mod.QuickListFromStash;
                    Plugin.Logger.LogInfo($"[UltimateFlea] Quick list from stash: {mod.QuickListFromStash}");
                }

                if (Plugin.QuickListPriceMode != null && !string.IsNullOrEmpty(mod.QuickListPriceMode))
                {
                    Plugin.QuickListPriceMode.Value = mod.QuickListPriceMode;
                    Plugin.Logger.LogInfo($"[UltimateFlea] Quick list price mode: {mod.QuickListPriceMode}");
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"[UltimateFlea] Could not sync config from server: {ex.Message}");
            }
        }

        private sealed class ModConfigDto
        {
            [JsonPropertyName("quickListFromStash")]
            public bool QuickListFromStash { get; set; } = true;

            [JsonPropertyName("quickListPriceMode")]
            public string QuickListPriceMode { get; set; } = "avg";
        }
    }
}
