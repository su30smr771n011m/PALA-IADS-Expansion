using HarmonyLib;

namespace LocalStormguard;

[HarmonyPatch(typeof(MissileLauncher), "Fire")]
internal static class StormguardLaunchInterlock
{
	private static bool Prefix(MissileLauncher __instance, Unit owner, Unit target, ref int ___currentCell, ref int __state)
	{
		__state = -1;
		if (__instance.missile == null || __instance.missile.jsonKey != "vks_ward_er")
		{
			return true;
		}
		StormguardRig stormguardRig = ((owner != null) ? owner.GetComponent<StormguardRig>() : null);
		if (stormguardRig == null || !stormguardRig.CanFire || !StormguardRangeSelection.InRange(stormguardRig, target))
		{
			return false;
		}
		___currentCell = stormguardRig.NextLoadedCell(___currentCell);
		__state = __instance.GetAmmoLoaded() * 8 + ___currentCell;
		return true;
	}

	private static void Postfix(MissileLauncher __instance, Unit owner, int ___currentCell, int __state)
	{
		if (__state >= 0 && __instance.GetAmmoLoaded() < __state / 8)
		{
			owner.GetComponent<StormguardRig>()?.Fired(__state % 8);
		}
	}
}
