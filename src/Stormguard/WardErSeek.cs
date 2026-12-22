using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(ARHSeeker), "Seek")]
internal static class WardErSeek
{
	private static bool Prefix(ARHSeeker __instance)
	{
		if (!__instance.TryGetComponent<WardErGuidance>(out var component))
		{
			return true;
		}
		component.Guide();
		return false;
	}
}
