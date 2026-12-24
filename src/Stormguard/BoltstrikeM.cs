using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Object=UnityEngine.Object;

namespace LocalStormguard;

internal static partial class Stormguard
{
    internal const string ModernKey="local_t9k41m";
    internal const string UpgradedRound="local_t9k41m_ram45";
    internal static VehicleDefinition Modern;
    private static MissileDefinition modernRound;
    private static WeaponInfo modernStore;
    internal const float ModernCadence = 2f;

    private static void EnsureModern(Encyclopedia enc, Transform parent, ManualLogSource log)
    {
        if (!Modern)
        {
            if (Encyclopedia.Lookup.ContainsKey(ModernKey) || Encyclopedia.Lookup.ContainsKey(UpgradedRound))
                throw new InvalidOperationException("Duplicate Boltstrike-M provider");
            var folder=Path.Combine(Plugin.AssetFolder,"BoltstrikeM");
            var paint=new GroundPaint(folder,green);
            GameObject art=VisualLoader.LoadFromFolder(folder,"BoltstrikeMVisual",parent,log,paint.Create);
            var def=Object.Instantiate(green);
            GameObject unit=null, wreck=null;
            try
            {
                def.name=def.jsonKey=ModernKey;
                def.code="T9K41M";
                def.unitName="T9K41M Boltstrike-M";
                def.description="Boltstrike-M combines search radar and an infrared sight with sixteen vertical-launch RAM-45Ms. Each missile needs its target within 60° either side of the radar panel.";
                // Packed footprint and raised height. The C-75 uses the folded height.
                def.length=8.90f;
                def.width=3.83f;
                def.height=4.68f;
                def.value=green.value*1.1f;
                def.dontAutomaticallyAddToEncyclopedia=false;
                def.ShowInEncyclopedia=true;
                unit=def.unitPrefab=Object.Instantiate(green.unitPrefab,parent,false);
                unit.name=ModernKey;
                var ground=unit.GetComponent<GroundVehicle>();
                ground.definition=def;
                // Stock SpawnWreckage instantiates this prefab at the vehicle origin.
                // Preserve its collider, scorch mark, lifetime and local ash material.
                // Only the private M copy gets the new sprung-local collapsed mesh.
                var original=(GameObject)NativeAccess.Get(ground,"wreckage");
                wreck=Object.Instantiate(original,parent,false);
                wreck.name="T9K41M collapsed";
                var remnant=art.transform.Find("Collapsed").GetComponent<MeshFilter>().sharedMesh;
                var wreckBody=wreck.GetComponent<MeshFilter>();
                if(!wreckBody || !remnant || !wreck.GetComponent<MeshRenderer>() || !wreck.GetComponent<BoxCollider>())
                    throw new InvalidDataException("Boltstrike-M wreck root changed");
                wreckBody.sharedMesh=remnant;
                if(wreck.TryGetComponent<LODGroup>(out var damagedLOD))damagedLOD.RecalculateBounds();
                wreck.SetActive(true);
                NativeAccess.Set(ground,"wreckage",wreck);
                var turret=unit.GetComponentInChildren<Turret>(true);
                var head=turret.transform;
                var scanner=head.Find("scanner");
                if(!scanner || !head.GetComponent<MeshFilter>())throw new InvalidOperationException("Missing native turret or scanner");
                // Preserve the stock scan origin, rotator and radar callbacks. Only the
                // visible antenna moves to the new hinge, clear of the cell covers.
                var shell=art.transform.Find("Head");
                head.GetComponent<MeshFilter>().sharedMesh=shell.GetComponent<MeshFilter>().sharedMesh;
                head.GetComponent<MeshRenderer>().sharedMaterial=shell.GetComponent<MeshRenderer>().sharedMaterial;
                scanner.GetComponent<MeshFilter>().sharedMesh=null;
                scanner.GetComponent<MeshRenderer>().enabled=false;
                scanner.GetComponent<MeshRenderer>().forceRenderingOff=true;
                Transform Add(string name)
                {
                    var joint=Object.Instantiate(art.transform.Find(name),head,false);
                    joint.name=name;
                    foreach(var node in joint.GetComponentsInChildren<Transform>(true))
                        node.gameObject.layer=head.gameObject.layer;
                    return joint;
                }
                var fold=Add("Fold");
                var sweep=fold.Find("Sweep");
                var keyL=Add("KeyL");
                var keyR=Add("KeyR");
                var doorL=Add("DoorL");
                var doorR=Add("DoorR");
                if(!sweep || (keyL.localPosition-fold.localPosition).sqrMagnitude>.000001f ||
                   (keyR.localPosition-fold.localPosition).sqrMagnitude>.000001f)
                    throw new InvalidDataException("Boltstrike-M antenna or hinge origin missing");
                var tracker=Add("Tracker");
                var eye=Add("Aperture");
                // The right journal, window cluster and panel now share one physical axle.
                // This also keeps the native detector's origin on the articulated part.
                var offset=eye.localPosition-tracker.localPosition;
                if(Mathf.Abs(offset.y)+Mathf.Abs(offset.z)>.0001f || offset.x<=1.15f)
                    throw new InvalidDataException("Sight is off the panel axle");
                eye.SetParent(tracker,false);
                eye.localPosition=offset;
                eye.localRotation=Quaternion.identity;
                var parts=new [] {head,fold,sweep,keyL,keyR,doorL,doorR,tracker,eye}
                    .Select(t=>(Renderer)t.GetComponent<MeshRenderer>()).ToArray();
                SetDamageRenderers(head.GetComponent<UnitPart>(),parts);
                var group=unit.GetComponentInChildren<LODGroup>(true);
                if (group)
                {
                    var lods=group.GetLODs();
                    lods[0].renderers=lods[0].renderers.Where(r=>r && r.transform!=scanner)
                        .Concat(parts).Distinct().ToArray();
                    group.SetLODs(lods);
                    group.RecalculateBounds();
                }
                var radar=unit.GetComponentInChildren<Radar>(true);
                radar.RadarParameters.maxRange=35000f;
                var ir=unit.GetComponentsInChildren<TargetDetector>(true).Single(t=>!(t is Radar));
                NativeAccess.Set(ir,"scanner",eye);
                NativeAccess.Set(ir,"visualRange",OpticalSight.VisualLimit);
                NativeAccess.Set(ir,"maxSpeed",OpticalSight.SpeedLimit);
                NativeAccess.Set(ir,"magnification",3f);
                EmptyArray(ir,"rotators");
                foreach(var detector in new TargetDetector[]{radar,ir})
                {
                    NativeAccess.Set(detector,"checkInterval",detector==radar?2f:1.2f);
                    NativeAccess.Set(detector,"alertCheckInterval",detector==radar?1f:.7f);
                    // Keep the native sharing policy. Reporting a contact does not lend this radar to another launcher.
                }
                NativeAccess.Set(turret,"targetDetectors",new List<TargetDetector>{radar,ir});
                NativeAccess.Set(turret,"traverseRate",60f);
                NativeAccess.Set(turret,"newTargetSearchAfterFire",true);
                var rig=head.gameObject.AddComponent<ModernArray>();
                rig.Vehicle=ground;rig.Turret=turret;rig.Panel=tracker;
                rig.Search=radar;rig.Optical=ir;
                rig.Fold=fold;rig.Sweep=sweep;rig.KeyL=keyL;rig.KeyR=keyR;
                rig.DoorL=doorL;rig.DoorR=doorR;
                var launcher=unit.GetComponentInChildren<MissileLauncher>(true);
                // The well and both leaves moved with the shell. Carry the source
                // cell bank once on its parent, preserving the 16 child offsets.
                var bank=head.Find("missileLauncher");
                if(!bank)throw new InvalidDataException("Boltstrike-M cell bank missing");
                bank.localPosition+=Vector3.down*.335f;
                rig.Launcher=launcher;
                rig.CloseDoors(); // Includes the inactive catalogue and cargo template.
                MakeRound(launcher.missile,parent);
                launcher.missile=modernRound;
                NativeAccess.Set(launcher,"info",modernStore);
                NativeAccess.Set(launcher,"fireInterval",ModernCadence);
                var station=turret.GetWeaponStations().Single();
                station.WeaponInfo=modernStore;
                Plugin.ConfigureIdentities(unit,ModernKey);
                unit.SetActive(true);
                Object.DontDestroyOnLoad(def);
                Modern=def;
                log.LogInfo("T9K41M Boltstrike-M ready with independent RAM-45M store.");
            }
            catch
            {
                if(wreck)Object.Destroy(wreck);
                if(unit)Object.Destroy(unit);
                Object.Destroy(def);
                if(modernRound) {Object.Destroy(modernRound.unitPrefab);Object.Destroy(modernRound);}
                if(modernStore)Object.Destroy(modernStore);
                VisualLoader.DestroyFailedTemplate(roundTemplate);
                VisualLoader.DestroyFailedTemplate(art);
                throw;
            }
        }
        BoltstrikeCargo.Configure(Modern);
        Register(enc,modernRound);
        Register(enc,Modern);
        if(!enc.missiles.Contains(modernRound)) enc.missiles.Add(modernRound);
        if(!enc.vehicles.Contains(Modern))
        {
            enc.vehicles.Add(Modern);
            NativeAccess.Set(enc,"aircraftAndVehiclesCache",null);
        }
    }

    private static void MakeRound(MissileDefinition donor, Transform parent)
    {
        if (!donor || donor.jsonKey!="SAM_Radar1")throw new InvalidDataException("Unexpected RAM-45 source");
        var def=modernRound=Object.Instantiate(donor);
        def.name=def.jsonKey=UpgradedRound;
        def.unitName=def.code="RAM-45M";
        def.ShowInEncyclopedia=true;
        def.dontAutomaticallyAddToEncyclopedia=false;
        def.description="A vertical-launch missile for Boltstrike-M. Its radar panel must cover the target during guidance. Effective out to 17 km.";
        var clone=def.unitPrefab=Object.Instantiate(donor.unitPrefab,parent,false);
        clone.name=UpgradedRound;
        var round=clone.GetComponent<Missile>();
        round.definition=def;
        var info=modernStore=Object.Instantiate(round.GetWeaponInfo());
        info.name=UpgradedRound+"_info";
        info.weaponName=info.shortName=def.unitName;
        info.description=def.description;
        info.weaponPrefab=clone;
        info.targetRequirements.maxRange=17000f;
        // Aryx checks this after native scoring, even for direct threats.
        // Permit low-value contacts on this clone just as on RAM-57.
        info.targetRequirements.minValue=0f;
        info.fireInterval=ModernCadence;
        NativeAccess.Set(round,"info",info);
        // Change only the variant's serialized motor and curve. The native VLS ejection, SARH, fuse and FX remain active.
        var stages=(Array)NativeAccess.Get(round,"motors");
        if(stages.Length!=2)throw new InvalidDataException("RAM-45 stage count changed");
        var main=NativeAccess.CopyManaged(stages.GetValue(1));
        NativeAccess.Set(main,"thrust",(float)NativeAccess.Get(main,"thrust")*1.16f);
        stages.SetValue(main,1);
        var curve=(AnimationCurve)NativeAccess.CopyManaged(NativeAccess.Get(round,"dragCurve"));
        var keys=curve.keys;
        for(int i=0;i<keys.Length;i++)
        {
            const float factor=1.09f;
            keys[i].value*=factor;keys[i].inTangent*=factor;keys[i].outTangent*=factor;
        }
        curve.keys=keys;
        NativeAccess.Set(round,"dragCurve",curve);
        NativeAccess.Set(round,"gLimit",22f);
        NativeAccess.Set(round,"torque",round.GetTorque()*1.08f);
        info.maxSpeed=round.GetTopSpeed(0,10000);
        InstallModernSkin(round,def,parent);
        // Inner lip shared by the launch and flight meshes. The native first
        // stage is just ejection. Don't light a flame while the shell is stowed.
        var nozzle=new GameObject("RAM-45M aperture"){layer=clone.layer}.transform;
        nozzle.SetParent(round.transform,false);
        nozzle.localPosition=Vector3.back*1.259f;
        var jet=round.transform.Find("FireParticles");
        if(jet)Pala.Visual.MotorPresentation.Fit(round,nozzle,.053f,null,-1,1,jet.GetComponent<ParticleSystemRenderer>());
        // Leave the rack burst on its own clock. The stock looping billboards
        // make a separate chain of brightly lit balls behind the nozzle.
        var haze=round.transform.Find("smokeParticles")?.GetComponent<ParticleSystem>();
        if(haze){var emission=haze.emission;emission.enabled=false;}
        foreach(var writer in round.GetComponentsInChildren<TrailEmitter>(true))
            RoundPlumes.Trail(writer,0f,0f,5f,1024);
        Plugin.ConfigureIdentities(clone,UpgradedRound);
        clone.SetActive(true);
        Object.DontDestroyOnLoad(def);
        Object.DontDestroyOnLoad(info);
    }
}

// Deprioritize contacts already under fire locally. Keep native threat, LOS, eligibility,
// single-target follow-up and network bookkeeping in the original target selection.
[HarmonyPatch(typeof(Turret),"AssessTargetPriority")]
internal static class DistributeSalvo
{
    private static void Prefix(Unit ___attachedUnit,Unit targetCandidate,ref float priorityThreshold,out bool __state)
    {
        __state=___attachedUnit && Stormguard.Modern && ___attachedUnit.definition==Stormguard.Modern &&
            targetCandidate && ___attachedUnit.radar is Radar rdr && rdr && rdr.CheckIsTarget(targetCandidate);
        if(__state)priorityThreshold*=8f;
    }
    private static void Postfix(bool __state,ref float priorityThreshold)
    {
        if(__state)priorityThreshold*=.125f;
    }
}
