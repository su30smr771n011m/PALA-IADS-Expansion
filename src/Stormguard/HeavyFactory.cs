using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Object=UnityEngine.Object;

namespace LocalStormguard;

internal static partial class Stormguard
{
    internal const string FcrKey="local_t9k46", TelKey="local_t9k47";
    internal static MissileDefinition HeavyMissile;
    internal static VehicleDefinition Turntable,Quad;

    internal static void RegisterHeavy(Encyclopedia enc, Transform parent)
    {
        if(!Definition || !watch || !relay) return;
        if(!HeavyMissile || !Turntable || !Quad)
        {
            var msr=enc.vehicles.FirstOrDefault(x=>x && x.unitPrefab && x.jsonKey=="Truck2-R");
            var msl=enc.vehicles.FirstOrDefault(x=>x && x.unitPrefab && x.jsonKey=="Truck2-RSAM");
            if(!msr || !msl)return;
            if(!HeavyMissile) HeavyMissile=HeavyRound.Build(enc,parent);
            if(!Turntable) Turntable=HeavyClone(msr,parent,true);
            if(!Quad) Quad=HeavyClone(msl,parent,false);
            Plugin.Log.LogInfo("PALA heavy battery ready with Turntable, quad launcher and RAM-97.");
        }
        Register(enc,HeavyMissile);
        if(!enc.missiles.Contains(HeavyMissile))enc.missiles.Add(HeavyMissile);
        AddSupport(enc,Turntable);
        AddSupport(enc,Quad);
    }

    static Transform Fixture(Transform parent,string name,Vector3 p)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false); t.localPosition=p;
        return t;
    }

    static VehicleDefinition HeavyClone(VehicleDefinition donor,Transform parent,bool fcr)
    {
        var d=Object.Instantiate(donor);
        d.jsonKey=d.name=fcr?FcrKey:TelKey;
        d.code=fcr?"T9K46":"T9K47";
        d.unitName=fcr?"T9K46 Turntable":"T9K47 Quad Launcher";
        d.description=fcr
          ?"Detects a 1 m² target at about 230 km and guides RAM-97 missiles. Supports four simultaneous tracks, or six with a deployed Relay within 300 m."
          :"This tracked launcher carries four RAM-97 missiles. A Turntable or Lookout within 300 m must illuminate the target. A common Relay can transfer guidance between radars.";
        d.length=Definition.length;
        d.height=fcr?4.087f:5.232f;
        d.width=4.375f;
        d.mass=fcr?48000f:52000f;
        d.value=fcr?22f:14f;
        d.armorTier=Definition.armorTier; d.damageTolerance=Definition.damageTolerance;
        d.CanSlingLoad=false;
        d.ShowInEncyclopedia=true;
        d.dontAutomaticallyAddToEncyclopedia=false;
        NativeAccess.Set(d,"disabled",false,typeof(UnitDefinition));
        var prefab=d.unitPrefab=Object.Instantiate(donor.unitPrefab,parent,false);
        GameObject wreck=null;
        try
        {
            prefab.name=d.jsonKey;
            prefab.SetActive(true);
            var root=prefab.transform;
            var unit=prefab.GetComponent<GroundVehicle>();
            unit.definition=d;
            var carrier=FitExtendedHull(d,unit,false,out var offset);
            // Keep the pair on station. Retain mission waypoints and explicit orders.
            NativeAccess.Set(unit,"navigateToObjectives",false);
            var paint=carrier.transform.Find("Hull/Hull__Boltstrike_Green").GetComponent<MeshRenderer>().sharedMaterial;
            var rig=prefab.AddComponent<HeavyRig>();
            rig.Vehicle=unit;
            rig.Art=HeavyArt.Attach(root,fcr,paint,offset);
            var upper=rig.Art.GetComponentsInChildren<Renderer>(true);
            if(fcr)
            {
                var sensor=rig.Sensor=prefab.GetComponentInChildren<Radar>(true);
                var upfit=root.Find("upfit");
                upfit.SetLocalPositionAndRotation(new Vector3(0,2.36f-offset,0),Quaternion.identity);
                var mount=upfit.GetComponent<UnitPart>();
                mount.mass=10000;
                AddBox(upfit.gameObject,new Vector3(0,.59f,-.12f),new Vector3(3.16f,1.51f,5.5f));
                var panel=rig.Payload=sensor.GetComponent<UnitPart>();
                panel.mass=6000;
                SetDamageRenderers(panel,upper.Where(r=>r.transform.IsChildOf(rig.Art.Rotor)));
                SetDamageRenderers(mount,upper.Where(r=>!r.transform.IsChildOf(rig.Art.Rotor)));
                rig.Face=Fixture(root,"T9K46 scan origin",Vector3.zero);
                NativeAccess.Set(sensor,"scanner",rig.Face);
                // A tracking set shouldn't replace the MSV search radar on a stock launcher.
                NativeAccess.Set(sensor,"shared",false);
                NativeAccess.Set(sensor,"radarCone",HeavyRig.Cone);
                NativeAccess.Set(sensor,"checkInterval",.75f);
                NativeAccess.Set(sensor,"alertCheckInterval",.5f);
                var rp=sensor.RadarParameters;
                rp.maxRange=BalanceRules.Turntable;
                rp.minSignal=.5f;
                sensor.RadarParameters=rp;
                EmptyArray(sensor,"rotators");
                sensor.activated=false;
            }
            else
            {
                var head=rig.Head=prefab.GetComponentInChildren<Turret>(true);
                var loader=rig.Loader=prefab.GetComponentInChildren<MissileLauncher>(true);
                var part=rig.Payload=prefab.GetComponentsInChildren<UnitPart>(true).Single(x=>x.transform!=root);
                part.mass=20000f;
                SetDamageRenderers(part,upper);
                // Keep the stock station, crew checks, reload and server-owned launch.
                loader.missile=HeavyMissile;
                loader.info=HeavyMissile.unitPrefab.GetComponent<Missile>().GetWeaponInfo();
                loader.ammo=4;
                loader.AttachToUnit(unit);
                NativeAccess.Set(loader,"fireInterval",4f);
                NativeAccess.Set(loader,"ejectionVelocity",Vector3.forward*30f);
                var cells=new Transform[4];
                for(int i=0;i<cells.Length;++i)
                {
                    cells[i]=Fixture(root,"RAM-97 cell "+(i+1),rig.Art.Muzzle(i)-Vector3.up*RoundPlumes.Lip);
                    cells[i].localRotation=Quaternion.Euler(-90,0,0);
                }
                NativeAccess.Set(loader,"launchTransforms",cells);
                RoundPlumes.Tube(loader,root);
                NativeAccess.Set(head,"targetAcquisitionMode",Enum.Parse(AccessTools.Field(typeof(Turret),"targetAcquisitionMode").FieldType,"datalink"));
                NativeAccess.Set(head,"targetAssessmentInterval",.5f);
                NativeAccess.Set(head,"newTargetSearchAfterFire",true);
                NativeAccess.Set(head,"firesWithoutAiming",true);
                NativeAccess.Set(head,"criticalParts",new[]{part});
                NativeAccess.Set(head,"stowed",true);
                EmptyArray(head,"firingCones");
                NativeAccess.Set(head,"elevationTransform",Fixture(root,"T9K47 sight",Vector3.up*(3f-offset)));
                NativeAccess.Set(head,"weaponStations",new[]{new WeaponStation(unit,false,false,false,false){
                    Weapons=new List<Weapon>{loader},WeaponInfo=loader.info}});
            }
            // Let native hits and UnitPart initialization find the moving box directly.
            rig.Shape=rig.Payload.gameObject.AddComponent<BoxCollider>();
            rig.Stroke=Fixture(root,"Deployment",Vector3.zero);
            var elem=((Array)NativeAccess.Get(unit,"deployableParts")).GetType().GetElementType();
            var sequence=Array.CreateInstance(elem,1);
            var drive=Activator.CreateInstance(elem,true);
            NativeAccess.Set(drive,"transform",rig.Stroke);
            NativeAccess.Set(drive,"positionDeployed",Vector3.up);
            NativeAccess.Set(drive,"deployRate",fcr?1f/8f:1f/10f);
            NativeAccess.Set(drive,"radar",rig.Sensor);
            NativeAccess.Set(drive,"turret",rig.Head);
            sequence.SetValue(drive,0);
            NativeAccess.Set(unit,"deployableParts",sequence);
            rig.Draw(0,0);
            wreck=SupportWreck(carrier,parent,fcr,offset,prefab.layer,true);
            NativeAccess.Set(unit,"wreckage",wreck);
            foreach(var tr in root.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=prefab.layer;
            Plugin.ConfigureIdentities(prefab,d.jsonKey);
            Object.DontDestroyOnLoad(d);
            return d;
        }
        catch
        {
            if(wreck)Object.Destroy(wreck);
            Object.Destroy(prefab); Object.Destroy(d);
            throw;
        }
    }
}
