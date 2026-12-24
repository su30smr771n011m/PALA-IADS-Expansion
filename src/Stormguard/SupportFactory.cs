using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using FitKind = LocalStormguard.SupportArt.Kind;

namespace LocalStormguard;

internal static partial class Stormguard
{
    internal const string WatchKey="local_t9k43", RelayKey="local_t9k44";
    internal const string LookoutKey="local_t9k48", StaticKey="local_t9k49";
    private static VehicleDefinition watch, relay, lookout, staticEW;
    internal static VehicleDefinition Lookout => lookout;
    internal static VehicleDefinition Static => staticEW;
    internal static VehicleDefinition Watch => watch;
    internal static VehicleDefinition Relay => relay;

    internal static void RegisterSupport(Encyclopedia enc, Transform parent)
    {
        if (!Definition) return;
        SupportArtDeck.Prepare(Definition.unitPrefab.transform);
        if (!watch || !relay || !lookout || !staticEW)
        {
            var msr=enc.vehicles.FirstOrDefault(v=>v && v.jsonKey=="Truck2-R" && v.unitPrefab);
            var msc=enc.vehicles.FirstOrDefault(v=>v && v.jsonKey=="Truck2-FC" && v.unitPrefab);
            if (!msr || !msc) return;
            if (!watch) watch=SupportClone(enc,msr,parent,FitKind.Watchtower);
            if (!relay) relay=SupportClone(enc,msc,parent,FitKind.Relay);
            if (!lookout) lookout=SupportClone(enc,msr,parent,FitKind.Lookout);
            if (!staticEW) staticEW=SupportClone(enc,msc,parent,FitKind.Static);
            Plugin.Log.LogInfo("PALA Watchtower, Relay, Lookout and Static ready.");
        }
        AddSupport(enc,watch);
        AddSupport(enc,relay);
        AddSupport(enc,lookout);
        AddSupport(enc,staticEW);
        SupportCargo.Configure(watch);
        SupportCargo.Configure(relay);
        SupportCargo.Configure(lookout);
        SupportCargo.Configure(staticEW);
    }

    static void AddSupport(Encyclopedia enc,VehicleDefinition d)
    {
        Register(enc,d);
        if (enc.vehicles.Contains(d)) return;
        enc.vehicles.Add(d);
        NativeAccess.Set(enc,"aircraftAndVehiclesCache",null);
    }

    static GroundVehicle FitExtendedHull(VehicleDefinition d,GroundVehicle unit,bool relayDeck,out float offset)
    {
        var prefab=unit.gameObject;
        var carrier=Definition.unitPrefab.GetComponent<GroundVehicle>();
        foreach(string field in new[]{"topSpeedOnroad","topSpeedOffroad","acceleration","suspensionTravel","springRate","dampingRate","frictionCoef","wheelRadius"})
            NativeAccess.Set(unit,field,NativeAccess.Get(carrier,field));
        offset=(float)NativeAccess.Get(unit,"suspensionTravel")-d.mass*9.81f/(float)NativeAccess.Get(unit,"springRate");
        d.spawnOffset=Vector3.up*(offset+.005f);
        foreach(var lod in prefab.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
        foreach(var r in prefab.GetComponentsInChildren<MeshRenderer>(true)) { r.enabled=false; r.forceRenderingOff=true; }
        foreach(var c in prefab.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        var root=prefab.transform;
        var runningGear=new List<Renderer>();
        var wheels=new List<GameObject>();
        float deltaGround=carrier.transform.Find("Hull").localPosition.y+offset;
        foreach(Transform donorNode in carrier.transform)
        {
            string label=donorNode.name;
            if(label!="Hull" && label!="Tracks" && !label.StartsWith("Wheel_",StringComparison.Ordinal)) continue;
            Transform part=Object.Instantiate(donorNode,root,false);
            part.name=label;
            part.localPosition-=Vector3.up*deltaGround;
            if(label=="Hull")
            {
                var oldRing=part.Find("Hull__TELAR_Native");
                if (oldRing) Object.DestroyImmediate(oldRing.gameObject);
            }
            if(label=="Tracks") NativeAccess.Set(unit,"tracks",part.GetComponentInChildren<Renderer>(true));
            if(label.StartsWith("Wheel_",StringComparison.Ordinal)) wheels.Add(part.gameObject);
            runningGear.AddRange(part.GetComponentsInChildren<Renderer>(true));
        }
        if (wheels.Count!=18 || runningGear.Count!=20) throw new InvalidOperationException("Unexpected Stormguard chassis hierarchy");
        if (relayDeck) SupportArtDeck.Apply(root,relay:true);
        NativeAccess.Set(unit,"wheels",wheels.ToArray());
        var hull=prefab.GetComponent<UnitPart>();
        hull.mass=32000f;
        NativeAccess.Set(hull,"armorProperties",NativeAccess.CopyManaged(NativeAccess.Get(carrier.GetComponent<UnitPart>(),"armorProperties")));
        SetDamageRenderers(hull,runningGear);
        AddBox(prefab,new Vector3(0,1.23f-offset,0),new Vector3(3.65f,1.8f,9.65f));
        var eye=unit.GetComponent<TargetDetector>();
        if (eye)
        {
            var scanPoint=root.Find("scanner");
            if (!scanPoint) { scanPoint=new GameObject("scanner").transform; scanPoint.SetParent(root,false); }
            NativeAccess.Set(eye,"scanner",scanPoint);
            scanPoint.localPosition=new Vector3(0,2.13f-offset,3.28f);
        }

        return carrier;
    }

    static VehicleDefinition SupportClone(Encyclopedia enc,VehicleDefinition source, Transform parent, FitKind kind)
    {
        // Keep the donor's HQ registration, target detector, AI class, network
        // behaviour order and damage callbacks. Clone under an inactive root.
        var d=Object.Instantiate(source);
        bool scan=kind==FitKind.Watchtower||kind==FitKind.Lookout;
        d.jsonKey=d.name=scan?WatchKey:RelayKey;
        d.code=scan?"T9K43":"T9K44";
        d.unitName=scan?"T9K43 Watchtower":"T9K44 Relay";
        d.description=scan
          ?"Watchtower reports contacts every four seconds. It can cue a Stormguard launch with reduced accuracy. It cannot illuminate targets. Terrain and ground clutter limit detection."
          :"Shares missile assignments between nearby PALA launchers and lets Turntable and Lookout pass a target between them.";
        d.length=Definition.length;
        d.width=scan?4.375f:Definition.width;
        d.height=scan?4.079f:4.432f; // The travel envelope, including the side guards.
        d.mass=scan?46000f:42000f;
        d.value=scan?28f:7.5f;
        if(kind==FitKind.Lookout){
            d.jsonKey=d.name=LookoutKey;
            d.code="T9K48";
            d.unitName="T9K48 Lookout";
            d.description="Four fixed arrays on a telescopic mast search for low flying aircraft and cruise missiles. Supports two RAM-97 tracks out to 50 km, or three with a nearby Relay.";
            d.height=3.207f;
            d.value=16f;
        }else if(kind==FitKind.Static){
            d.jsonKey=d.name=StaticKey;
            d.code="T9K49";
            d.unitName="T9K49 Static";
            d.description="A tracked electronic warfare vehicle used to disrupt airborne radars and protect nearby units from radar guided missiles.";
            d.height=4.048f;
            d.width=Mathf.Max(3.823f,Definition.width);
            d.value=21f;
        }
        d.armorTier=Definition.armorTier;
        d.damageTolerance=Definition.damageTolerance;
        d.CanSlingLoad=false;
        d.ShowInEncyclopedia=true;
        d.dontAutomaticallyAddToEncyclopedia=false;
        NativeAccess.Set(d,"disabled",false,typeof(UnitDefinition));
        var prefab=d.unitPrefab=Object.Instantiate(source.unitPrefab,parent,false);
        GameObject wreck=null;
        try
        {
            prefab.name=d.jsonKey;
            prefab.SetActive(true);
            var unit=prefab.GetComponent<GroundVehicle>();
            unit.definition=d;
            var root=prefab.transform;
            var carrier=FitExtendedHull(d,unit,!scan,out float offset);
            var rig=prefab.AddComponent<SupportVehicle>();
            rig.Vehicle=unit;

            var paint=carrier.transform.Find("Hull/Hull__Boltstrike_Green").GetComponent<MeshRenderer>().sharedMaterial;
            rig.Art=SupportArt.Attach(root,kind,paint,offset);
            var upper=rig.Art.GetComponentsInChildren<Renderer>(true);
            var fc=prefab.GetComponentInChildren<FireControl>(true);
            var sensor=prefab.GetComponentInChildren<Radar>(true);
            if (kind==FitKind.Lookout)
                ConfigureLookout(rig,sensor,upper,offset);
            else if (scan)
            {
                if (!sensor || !(bool)NativeAccess.Get(sensor,"shared")) throw new InvalidOperationException("Shared radar unavailable");
                var upfit=root.Find("upfit");
                upfit.SetLocalPositionAndRotation(new Vector3(0,2.36f-offset,0),Quaternion.identity);
                var mount=upfit.GetComponent<UnitPart>();
                mount.mass=8000;
                AddBox(upfit.gameObject,new Vector3(0,0,.3f),new Vector3(2.94f,.70f,4.35f));
                var hinge=upfit.Find("radarHinge");
                hinge.SetLocalPositionAndRotation(new Vector3(0,-2.36f,1.16f),Quaternion.identity);
                var panel=sensor.GetComponent<UnitPart>();
                panel.mass=6000;
                rig.Scanner=sensor;
                rig.Panel=panel.gameObject.AddComponent<BoxCollider>();
                SetDamageRenderers(panel,upper.Where(r=>r.transform.IsChildOf(rig.Art.Rotor)));
                SetDamageRenderers(mount,upper.Where(r=>!r.transform.IsChildOf(rig.Art.Rotor)));
                // shared registers a guidance provider with FactionHQ. Turning it
                // off preserves both the search and the normal faction contact.
                NativeAccess.Set(sensor,"shared",false);
                NativeAccess.Set(sensor,"checkInterval",BalanceRules.ScanSeconds);
                NativeAccess.Set(sensor,"alertCheckInterval",BalanceRules.ScanSeconds);
                var rp=sensor.RadarParameters;
                // RadarCheck submits jobs out to twice this value. The actual
                // per-target return is computed by SearchReturns below that cap.
                rp.maxRange=BalanceRules.WatchLimit*.5f;
                rp.minSignal=.5f;
                rp.clutterFactor*=BalanceRules.Clutter;
                sensor.RadarParameters=rp;
                sensor.GetScanPoint().localPosition=Vector3.zero;
                EmptyArray(sensor,"rotators");
                sensor.activated=false;
            }
            else
            {
                if (!fc || NativeAccess.Get(fc,"targetAcquisitionMode").ToString()!="searchForRadar")
                    throw new InvalidOperationException("MSV command vehicle changed");
                var cabin=fc.GetComponent<UnitPart>();
                cabin.mass=10000;
                rig.Housing=cabin;
                cabin.transform.SetLocalPositionAndRotation(new Vector3(0,3.122f-offset,-.469f),Quaternion.identity);
                rig.Cabin=cabin.gameObject.AddComponent<BoxCollider>();
                SetDamageRenderers(cabin,upper);
                if(kind==FitKind.Static){
                    // Retain the donor's cabin damage part. No controller or
                    // second radar may register on behalf of the jammer.
                    Object.DestroyImmediate(fc);
                    rig.Static=true;
                    cabin.transform.SetLocalPositionAndRotation(Vector3.down*offset,Quaternion.identity);
                    rig.Cabin.center=new Vector3(0,2.71f,-.4655f);
                    rig.Cabin.size=new Vector3(3.066f,1.26f,5.121f);
                    rig.Panel=cabin.gameObject.AddComponent<BoxCollider>();
                    rig.Shaft=cabin.gameObject.AddComponent<BoxCollider>();
                    rig.Antenna=new GameObject("Antenna").transform;
                    rig.Antenna.SetParent(cabin.transform,false);
                    StaticEW.Attach(enc,rig,rig.Antenna,cabin);
                }
            }
            // Unity initializes the BoxCollider from the MSV mesh bounds.
            // Watchtower and Lookout position the head transform at our actual
            // panel center. Carrying the donor's local offset displaces the hitbox.
            if (scan) rig.Panel.center=Vector3.zero;

            // Drive the full animated rig from the same deployment sequence
            // the MSV uses on server, clients, and encyclopedia previews.
            rig.Stroke=new GameObject("Deployment").transform;
            rig.Stroke.SetParent(root,false);
            var moving=(Array)NativeAccess.Get(unit,"deployableParts");
            var partType=moving.GetType().GetElementType();
            var sequence=Array.CreateInstance(partType,1);
            var drive=Activator.CreateInstance(partType,true);
            NativeAccess.Set(drive,"transform",rig.Stroke);
            NativeAccess.Set(drive,"positionDeployed",Vector3.up);
            NativeAccess.Set(drive,"deployRate",kind==FitKind.Relay?1f/5f:1f/8f);
            NativeAccess.Set(drive,"radar",sensor);
            sequence.SetValue(drive,0);
            NativeAccess.Set(unit,"deployableParts",sequence);
            rig.Refresh(0,0);
            wreck=SupportWreck(carrier,parent,scan,offset,prefab.layer,kind:kind);
            wreck.name=d.code+" collapsed";
            NativeAccess.Set(unit,"wreckage",wreck);
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=prefab.layer;
            Plugin.ConfigureIdentities(prefab,d.jsonKey);
            Object.DontDestroyOnLoad(d);
            return d;
        }
        catch
        {
            if (wreck) Object.Destroy(wreck);
            Object.Destroy(prefab);
            Object.Destroy(d);
            throw;
        }
    }

    static GameObject SupportWreck(GroundVehicle carrier,Transform parent,bool scan,float offset,int layer,bool heavy=false, FitKind kind=FitKind.Relay)
    {
        var origin=(GameObject)NativeAccess.Get(carrier,"wreckage");
        var ash=origin.GetComponentInChildren<MeshFilter>(true);
        var src=ash.sharedMesh;
        var ids=src.triangles;
        if(ids.Length!=1714*3) throw new InvalidOperationException("Recheck Stormguard collapsed chassis ranges");
        // Authored wreck has two triangle runs for the hull and running gear.
        // Exclude both sides of the old launcher and its collapsed mounting.
        var mesh=Object.Instantiate(src);
        mesh.name="Collapsed carrier";
        mesh.triangles=ids.Take(552*3).Concat(ids.Skip(884*3).Take(464*3)).ToArray();
        mesh.RecalculateBounds();
        var wreck=new GameObject(heavy ? (scan?"T9K46 collapsed":"T9K47 collapsed") : scan?"T9K43 collapsed":"T9K44 collapsed");
        wreck.transform.SetParent(parent,false);
        var body=new GameObject("Carrier");
        body.transform.SetParent(wreck.transform,false);
        body.transform.localPosition=Vector3.down*offset;
        body.AddComponent<MeshFilter>().sharedMesh=mesh;
        var mat=ash.GetComponent<MeshRenderer>().sharedMaterial;
        body.AddComponent<MeshRenderer>().sharedMaterial=mat;
        AddBox(wreck,new Vector3(0,1.23f-offset,0),new Vector3(3.65f,1.8f,9.65f));
        if(heavy) HeavyArt.AttachWreck(wreck.transform,scan,mat,offset);
        else SupportArt.AttachWreck(wreck.transform,kind,mat,offset);
        foreach(var t in wreck.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=layer;
        return wreck;
    }
}

