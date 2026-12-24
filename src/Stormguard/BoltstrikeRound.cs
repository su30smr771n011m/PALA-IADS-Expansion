using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

internal static partial class Stormguard
{
    private static GameObject roundTemplate;

    private static void InstallModernSkin(Missile missile,MissileDefinition definition,Transform parent)
    {
        // The stock RAM-45 has exactly one root renderer. Preserve its native visibility,
        // flight effects, launcher offsets, camera, collision and disappearance at detonation.
        var filter=missile.GetComponent<MeshFilter>();
        var renderer=missile.GetComponent<MeshRenderer>();
        if (!filter || !filter.sharedMesh || filter.sharedMesh.name!="missile_radar1" || !renderer)
            throw new InvalidDataException("RAM-45 root visual changed");
        var folder=Path.Combine(Plugin.AssetFolder,"RAM45M");
        var donor=renderer.sharedMaterial;
        roundTemplate=VisualLoader.LoadFromFolder(folder,"RAM45M",parent,Plugin.Log,(row,owned)=>{
            var material=WardFactory.Paint(folder,row,owned,donor);
            material.name="RAM-45M paint";
            return material;
        });
        Mesh Read(string id)
        {
            var part=roundTemplate.transform.Find(id);
            if(!part || part.localPosition.sqrMagnitude>.000001f || Quaternion.Angle(part.localRotation,Quaternion.identity)>.1f ||
                (part.localScale-Vector3.one).sqrMagnitude>.000001f)
                throw new InvalidDataException("Unexpected RAM-45M transform "+id);
            return part.GetComponent<MeshFilter>().sharedMesh;
        }
        var packed=Read("ram45m_launch");
        var open=Read("ram45m_flight");
        filter.sharedMesh=packed;
        renderer.sharedMaterial=roundTemplate.transform.Find("ram45m_launch").GetComponent<MeshRenderer>().sharedMaterial;
        definition.width=packed.bounds.size.x;
        definition.height=packed.bounds.size.y;
        definition.length=packed.bounds.size.z;
        var fin=missile.gameObject.AddComponent<BoltstrikeFins>();
        fin.Body=missile;
        fin.Filter=filter;
        fin.Flight=open;
        fin.Packed=packed;
    }
}

internal sealed class BoltstrikeFins:MonoBehaviour
{
    public Missile Body;
    public MeshFilter Filter;
    public Mesh Packed, Flight;

    private void OnEnable()
    {
        if(Filter && Packed)Filter.sharedMesh=Packed;
    }

    private void LateUpdate()
    {
        if (!Body || !Body.enabled || Body.disabled || Body.timeSinceSpawn<=0 || !Filter || Filter.sharedMesh==Flight)return;
        var carrier=Body.owner;
        if(!carrier)
        {
            // A late client can receive an already airborne round without its launcher.
            // Only live missiles advance the flight clock. Allow time for normal ejection.
            if(Body.timeSinceSpawn>=.5f)Filter.sharedMesh=Flight;
            return;
        }
        // Measure clearance in launcher space to account for slopes and motion. The nozzle is
        // 1.261 m behind the origin. Wait until the entire aft section is above the open doors.
        if(TailClear(Body,carrier))Filter.sharedMesh=Flight;
    }

    internal static bool TailClear(Missile missile,Unit carrier) =>
        carrier.transform.InverseTransformPoint(missile.transform.TransformPoint(0f,0f,-1.261096f)).y>3.28f;
}

// An optical contact can cue the turret even when its own illuminator is unavailable.
// Suppress only the M's SARH launch until its source is working, before ammunition bookkeeping.
[HarmonyPatch(typeof(WeaponStation),nameof(WeaponStation.Fire),new[]{typeof(Unit),typeof(Unit)})]
internal static class BoltstrikeIllumination
{
    private static bool Prefix(WeaponStation __instance,Unit owner,Unit target)
    {
        if(!owner || !Stormguard.Modern || owner.definition!=Stormguard.Modern)return true;
        var source=owner.radar as Radar;
        return source && source.GetAttachedUnit()==owner && source.IsOperational() && source.activated && !source.IsJammed()
            && owner.LocalSim && source.TryGetComponent<ModernArray>(out var array) &&
            array.RequestLaunch(__instance,target);
    }
}

// Test the sector before even the native 0.2 s cached tracking return.
// A turn away invokes stock search, memory and loss handling. Other SARH
// rounds, including vanilla RAM-45s, retain their own detection path.
[HarmonyPatch(typeof(SARHSeeker),"GetTrackingStrength")]
internal static class BoltstrikeSector
{
    static bool Prefix(Missile ___missile, Radar ___radarSource, Unit targetUnit,
        ref float ___trackingStrength,ref float __result)
    {
        if(!___missile || !___missile.LocalSim || !___missile.definition ||
           ___missile.definition.jsonKey!=Stormguard.UpgradedRound)return true;
        if(___radarSource && ___radarSource.GetAttachedUnit()==___missile.owner &&
           ___radarSource.TryGetComponent<ModernArray>(out var array) && array.Covers(targetUnit))return true;
        ___trackingStrength=__result=0f;
        return false;
    }
}

// Turret.FixedUpdate calls ChooseTarget(false) after Fire even when no round
// left. Defer only that call. Periodic scans and target losses still run.
[HarmonyPatch(typeof(Turret),"ChooseTarget")]
internal static class BoltstrikeDoorRetry
{
    private static bool Prefix(Turret __instance,bool clearAfterSearch) =>
        clearAfterSearch || !__instance || !__instance.TryGetComponent<ModernArray>(out var rig) ||
        !rig.WaitingForDoors;
}

[HarmonyPatch(typeof(Missile),"StartMissile")]
internal static class BoltstrikeDeparture
{
    private static void Postfix(Missile __instance)
    {
        var owner=__instance.owner;
        if(!owner || !Stormguard.Modern || owner.definition!=Stormguard.Modern ||
           !__instance.definition || __instance.definition.jsonKey!=Stormguard.UpgradedRound)return;
        var rig=owner.GetComponentInChildren<ModernArray>();
        if(rig && rig.Ready)rig.Departing(__instance);
    }
}
