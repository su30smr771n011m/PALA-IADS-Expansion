using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

[HarmonyPatch(typeof(Application), "version", MethodType.Getter)]
internal static class GroundVersion
{
    private const string Tag = "_pala-iads-"+Plugin.Version;

    internal static byte Parts => (byte)(
        (Loaded(Plugin.Id,Plugin.Version)?1:0) |
        (Loaded("com.rvaleworks.pala.sites",Plugin.Version)?2:0) |
        (Loaded("local.t9k45",Plugin.Version)?4:0) |
        (Loaded("local.c75.stormguard.cargo","1.0.0")?8:0));

    private static bool Loaded(string id, string version) =>
        Chainloader.PluginInfos.TryGetValue(id, out var entry) &&
        entry.Instance && entry.Metadata.Version.ToString() == version;

    [HarmonyPriority(Priority.Last)]
    [HarmonyAfter("com.resolute.nuclearoption", "com.nikkorap.blueprinter")]
    private static void Postfix(ref string __result)
    {
        if (__result.Contains(Tag)) return;
        __result += Tag;
        // Incomplete installs should not look identical to a full pack in Steam lobbies.
        if (!Loaded("com.rvaleworks.pala.sites", Plugin.Version)) __result += "-nosites";
        if (!Loaded("local.t9k45", Plugin.Version)) __result += "-no45";
        if (!Loaded("local.c75.stormguard.cargo", "1.0.0")) __result += "-nocargo";
    }
}
