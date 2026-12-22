using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(ARHSeeker), "Initialize")]
internal static class WardErInitialize
{
	private static void Postfix(ARHSeeker __instance, Unit target)
	{
		__instance.GetComponent<WardErGuidance>()?.Initialize(target);
	}
}
