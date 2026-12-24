using HarmonyLib;
using NuclearOption.Networking;

namespace LocalStormguard;

[HarmonyPatch(typeof(NetworkManagerNuclearOption), "ClientStarted")]
internal static class WardMotorClientStarted
{
	private static void Postfix(NetworkManagerNuclearOption __instance)
	{
		WardMotorNetwork.Register(__instance);
        TurntableNetwork.Register(__instance);
        PackJoin.ClientStarted(__instance);
	}
}
