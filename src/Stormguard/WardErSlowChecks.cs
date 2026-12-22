using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(ARHSeeker), "SlowChecks")]
internal static class WardErSlowChecks
{
	private static bool Prefix(ARHSeeker __instance)
	{
		if (!__instance.TryGetComponent<WardErGuidance>(out var component))
		{
			return true;
		}
		component.SlowChecks();
		return false;
	}
}
