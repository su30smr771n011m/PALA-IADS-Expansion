using System;
using HarmonyLib;
using NuclearOption.SavedMission;

namespace C75
{
    internal static class Supply
    {
        const string Stormguard = "vks_t9k42_stormguard";

        internal static void Register(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(FactionHQ), "OnMissionLoad"),
                postfix: new HarmonyMethod(typeof(Supply), nameof(SeedCargo)));
        }

        // Run after the server builds this faction's stock. Saved missions,
        // workshop content, Free Flight and explicit counts retain their rules.
        static void SeedCargo(FactionHQ __instance, Mission __0)
        {
            if (!__instance.IsServer || GameManager.gameState == GameState.Editor ||
                __instance.ignoreCargoSupply || __instance.reserveVehicles <= 0 ||
                __0 == null || !__0.LoadKey.HasValue ||
                !ReferenceEquals(__0.LoadKey.Value.Group, MissionGroup.BuiltIn)) return;

            __0.GetFactionFromHq(__instance, out var faction);
            bool hasTransport = false;
            foreach (var supply in faction.supplies)
            {
                if (supply.UnitType == Stormguard) return;
                if (supply.UnitType == "CargoJet1" && supply.Count > 0) hasTransport = true;
            }
            if (!hasTransport || !Encyclopedia.Lookup.TryGetValue(Stormguard, out var unit) ||
                !(unit is VehicleDefinition vehicle) || !vehicle ||
                __instance.VehicleSupply.ContainsKey(vehicle)) return;

            // DeployVehicles only auto-spawns stock above reserveVehicles.
            // Cargo reservations and withdrawals still use the native HQ supply.
            __instance.ModifyUnitSupply(vehicle, Math.Min(2, __instance.reserveVehicles));
        }
    }
}
