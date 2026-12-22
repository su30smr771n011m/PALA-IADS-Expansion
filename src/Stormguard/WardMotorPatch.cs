using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(Missile), "MotorThrust")]
internal static class WardMotorPatch
{
	private static bool Prefix(Missile __instance)
	{
		if (__instance.TryGetComponent<WardMotor>(out var component))
		{
			return component.BeforeThrust();
		}
		return true;
	}
}
