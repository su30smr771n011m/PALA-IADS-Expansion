using System;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

[HarmonyPatch(typeof(Spawner), "SpawnMissile", new Type[]
{
	typeof(MissileDefinition),
	typeof(Vector3),
	typeof(Quaternion),
	typeof(Vector3),
	typeof(Unit),
	typeof(Unit)
})]
internal static class StormguardDeparture
{
	private static void Postfix(Unit owner, Missile __result)
	{
		if (__result != null && __result.definition.jsonKey == "vks_ward_er" && owner != null)
		{
			owner.GetComponent<StormguardRig>()?.HoldFor(__result);
		}
	}
}
