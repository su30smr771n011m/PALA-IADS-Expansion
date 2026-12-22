using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace LocalT9K45;

// C-75 uses the encyclopedia, available HQ inventory and the ordinary UnitCargo
// rectangle packer. Keep the registered definition and the aircraft's cargo list.
[HarmonyPatch]
internal static class Cargo
{
    private static readonly Vector3 BaySize = new Vector3(7f, 4.5f, 20.5f);
    private static readonly AccessTools.FieldRef<GroundVehicle, GameObject> Frame =
        AccessTools.FieldRefAccess<GroundVehicle, GameObject>("parachuteSystem");
    private static readonly AccessTools.FieldRef<CarriedUnit, UnitDefinition> Definition =
        AccessTools.FieldRefAccess<CarriedUnit, UnitDefinition>("definition");
    private static readonly AccessTools.FieldRef<Parachute, float> Canopy =
        AccessTools.FieldRefAccess<Parachute, float>("canopyMass");
    private static readonly AccessTools.FieldRef<Parachute, float> Spring =
        AccessTools.FieldRefAccess<Parachute, float>("lineSpring");

    internal static void Configure()
    {
        var db = Encyclopedia.Lookup;
        var def = Vehicle.Definition;
        if (!def || !def.unitPrefab) return;
        RestoreMass(def);
        if (!db.TryGetValue("6x6_1_APC", out var donor) || !donor || !donor.unitPrefab ||
            !donor.unitPrefab.TryGetComponent<GroundVehicle>(out var apc) ||
            !Frame(apc) || !Frame(apc).GetComponent<CargoDeploymentSystem>())
        {
            Plugin.Log.LogWarning("T9K45 cargo has no APC parachute frame available.");
            return;
        }
        var unit = def.unitPrefab.GetComponent<GroundVehicle>();
        Frame(unit) = Frame(apc);
        Plugin.Log.LogInfo($"T9K45 cargo {def.mass} kg, airdroppable={def.IsAirdroppable}");
    }

    // CacheMass skips inactive descendants on an encyclopedia reload. Keep the
    // donor mass on our template without changing any other vehicle or bay.
    [HarmonyPostfix, HarmonyPatch(typeof(UnitDefinition), nameof(UnitDefinition.CacheMass))]
    private static void RestoreMass(UnitDefinition __instance)
    {
        if (Vehicle.Definition && __instance == Vehicle.Definition) __instance.mass = 40000f;
    }

    // Match the C-75 companion's built-in scenario policy. No custom or saved
    // mission rewrites, unlimited supply overrides or extra automatic spawns.
    [HarmonyPostfix, HarmonyPatch(typeof(FactionHQ), "OnMissionLoad")]
    private static void Stock(FactionHQ __instance, Mission __0)
    {
        var def = Vehicle.Definition;
        if (!def || !__instance.IsServer || GameManager.gameState == GameState.Editor ||
            __instance.ignoreCargoSupply || __instance.reserveVehicles <= 0 ||
            __0 == null || !__0.LoadKey.HasValue ||
            !ReferenceEquals(__0.LoadKey.Value.Group, MissionGroup.BuiltIn) ||
            __instance.VehicleSupply.ContainsKey(def)) return;
        __0.GetFactionFromHq(__instance, out var faction);
        bool carrier = false;
        foreach (var supply in faction.supplies)
        {
            if (supply.UnitType == Vehicle.Key) return;
            if (supply.UnitType == "CargoJet1" && supply.Count > 0) carrier = true;
        }
        if (carrier) __instance.ModifyUnitSupply(def, Math.Min(2, __instance.reserveVehicles));
    }

    // CarriedUnit copies visible renderers only. Its active-only child lookup
    // misses pieces under the inactive template.
    [HarmonyPostfix, HarmonyPatch(typeof(CarriedUnit), "Initialize")]
    private static void Stow(CarriedUnit __instance, UnitDefinition __0, UnitCargo __2)
    {
        if (Vehicle.Definition && __0 == Vehicle.Definition && __2.CargoLimits.dimensions == BaySize)
            Place(__instance.transform, false);
    }

    // The native packer recenters the entire load after each edit. Only the
    // forward station under the sloping ceiling needs the lowered transport pose.
    [HarmonyPostfix, HarmonyPatch(typeof(UnitCargo), "RecalcCentering")]
    private static void Reposition(UnitCargo __instance, List<CarriedUnit> ___carriedUnits)
    {
        if (!Vehicle.Definition || __instance.CargoLimits.dimensions != BaySize) return;
        foreach (var item in ___carriedUnits)
            if (item && Definition(item) == Vehicle.Definition)
                Place(item.transform, item.transform.localPosition.z > 1.8f);
    }

    private static void Place(Transform mount, bool forward)
    {
        var root = Vehicle.Definition.unitPrefab.transform;
        var rig = root.GetComponent<T45Rig>();
        var hinge = root.InverseTransformPoint(rig.Fold.position);
        var fold = Quaternion.Euler(-90f, 0f, 0f);
        var foot = root.InverseTransformPoint(rig.Whips.position);
        var forwardFold = Quaternion.Inverse(fold);
        var inverse = Quaternion.Inverse(root.rotation);
        // The forward roof curves down at the sides. Only an off-center
        // placement there needs extra clearance above the launch packs.
        float extra = .88f * Mathf.Max(0f, Mathf.Abs(mount.localPosition.x) - 1.1f);
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            string name = filter.name;
            bool turret = name.EndsWith("__T45", StringComparison.Ordinal);
            if (!turret && filter.transform != root && name != "tracks") continue;
            if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) ||
                !renderer.enabled || renderer.forceRenderingOff || !renderer.sharedMaterial) continue;
            var copy = mount.Find(name);
            if (!copy)
            {
                var piece = new GameObject(name) { layer = mount.gameObject.layer };
                copy = piece.transform;
                copy.SetParent(mount, false);
                piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                piece.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
            var p = root.InverseTransformPoint(filter.transform.position);
            var q = inverse * filter.transform.rotation;
            if (filter.transform.IsChildOf(rig.Fold))
            {
                p = hinge + fold * (p - hinge);
                q = fold * q;
            }
            else if (filter.transform.IsChildOf(rig.Whips))
            {
                p = foot + forwardFold * (p - foot);
                q = forwardFold * q;
            }
            if (forward)
            {
                if (filter.transform == root) p.y -= .08f;
                else if (turret)
                {
                    p.y -= name == "EO__T45" ? .59f : .395f;
                    if (name == "Rack__T45" || name.StartsWith("Cap", StringComparison.Ordinal) ||
                        name.StartsWith("Barrel", StringComparison.Ordinal) ||
                        name.StartsWith("Rod", StringComparison.Ordinal)) p.y -= extra;
                }
            }
            // Center the actual stock track/hull envelope in the packed rectangle.
            copy.SetLocalPositionAndRotation(p + new Vector3(0, .001f, .1684f), q);
            copy.localScale = filter.transform.lossyScale;
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GroundVehicle), "DeployFromRamp")]
    private static void Ramp(GroundVehicle __instance)
    {
        if (!Vehicle.Definition || __instance.definition != Vehicle.Definition ||
            !__instance.TryGetComponent<T45Rig>(out var rig)) return;
        __instance.StowTurrets(true);
        rig.SnapForTransport();
        rig.StartCoroutine(WaitForRamp(__instance));
    }

    private static IEnumerator WaitForRamp(GroundVehicle vehicle)
    {
        // Native RampDeploySequence enables the vehicle after it clears the parent.
        while (vehicle && !vehicle.disabled && !vehicle.enabled) yield return null;
        if (vehicle && !vehicle.disabled && !vehicle.IsSlung()) vehicle.StowTurrets(false);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CargoDeploymentSystem), "Initialize")]
    private static void Drop(CargoDeploymentSystem __instance, Unit attachedUnit,
        List<Parachute> ___listParachutes, ref float ___radialStiffness)
    {
        if (!Vehicle.Definition || !(attachedUnit is GroundVehicle vehicle) ||
            vehicle.definition != Vehicle.Definition || __instance.transform.parent != vehicle.transform ||
            !vehicle.TryGetComponent<T45Rig>(out var rig)) return;
        // RpcAirdrop stows the turret before this callback. Native landing releases it.
        rig.SnapForTransport();
        // Stock Initialize has already assigned payload-dependent drag. Match the
        // APC canopy and spring ratios on the new child frame only, exactly once.
        if (___listParachutes == null || ___listParachutes.Count != 6 || ___radialStiffness != 70000f) return;
        foreach (var chute in ___listParachutes)
            if (!chute || !chute.transform.IsChildOf(__instance.transform) ||
                Canopy(chute) != 40f || Spring(chute) != 2000f) return;
        float ratio = vehicle.definition.mass / 19500f;
        foreach (var chute in ___listParachutes)
        {
            Canopy(chute) *= ratio;
            Spring(chute) *= ratio;
        }
        ___radialStiffness *= ratio;
    }
}
