using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(Turret), "FixedUpdate")]
internal static class StormguardTraverseHold
{
	private static bool Prefix(Turret __instance)
	{
		if (!__instance.TryGetComponent<StormguardTurretHold>(out var component) || component.Rig == null)
        {
            return true;
        }
        if (component.Rig.Transporting) return false;
        if (!component.Rig.HoldingDeparture)
		{
			return true;
		}
		component.Rig.HoldBearing();
		return false;
	}

	private static void Postfix(Turret __instance)
	{
		if (__instance.TryGetComponent<StormguardTurretHold>(out var component) && component.Rig != null && !component.Rig.Transporting && component.Rig.HoldingDeparture)
		{
			component.Rig.HoldBearing();
		}
	}
}
