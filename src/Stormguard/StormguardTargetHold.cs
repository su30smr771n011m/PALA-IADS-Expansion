using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(Turret), "ChooseTarget")]
internal static class StormguardTargetHold
{
	private static bool Prefix(Turret __instance)
	{
		if (__instance != null)
		{
			if (__instance.TryGetComponent<StormguardTurretHold>(out var component) && !(component.Rig == null))
			{
				return !component.Rig.Transporting && !component.Rig.HoldingDeparture;
			}
			return true;
		}
		return false;
	}
}
