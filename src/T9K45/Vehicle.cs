using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;
using static LocalT9K45.Art;

namespace LocalT9K45;

internal sealed class Layout
{
    public int schemaVersion;
    public float[] yaw, rack, guns, fold, spin, radar, eo, whips;
    public float[][] muzzles, tubes, tubeCenters, ramLower, ramUpper;
    public float lockTravel;
    public string[] caps;
    public Dictionary<string, Group> groups;
    public sealed class Group { public string[] nodes; }
}

internal static class Vehicle
{
    internal const string Key = "local_t9k45";
    internal static VehicleDefinition Definition;
    internal static WeaponInfo Cannon;
    internal static GameObject Wreck;
    // Outer to inner, alternating sides. Each mesh includes both end covers.
    private static readonly int[] Order = {4,11,5,10,2,9,3,8,0,7,1,6};

    internal static Transform Child(Transform parent, string name, Vector3 local)
    {
        var p = new GameObject(name).transform;
        p.SetParent(parent, false);
        p.localPosition = local;
        return p;
    }

    private static void Box(Transform p, Vector3 center, Vector3 size)
    {
        var c = p.gameObject.AddComponent<BoxCollider>();
        c.center = center;
        c.size = size;
    }

    internal static void Build(Art art, VehicleDefinition hull, VehicleDefinition spaag, VehicleDefinition msv, Transform parent)
    {
        var data = JsonConvert.DeserializeObject<Layout>(File.ReadAllText(Path.Combine(Plugin.Assets, "T9K45","rig.json")));
        if (data.schemaVersion != 1 || data.groups.Count != 25 || data.whips?.Length!=3 || data.muzzles.Length != 2 ||
            data.tubeCenters.Length != 12 || data.caps.Length != 12) throw new InvalidDataException("T9K45 G rig changed.");
        var def = Object.Instantiate(hull);
        def.name = def.jsonKey = Key;
        def.code = "T9K45";
        // WeaponStation multiplies the weapon's score by its owner's role.
        // The stock Boltstrike has zero surface weight. Borrow only the
        // AeroSentry's secondary role, keeping our existing air priorities.
        def.roleIdentity = Engagement.VehicleRole(hull.roleIdentity, spaag.roleIdentity);
        def.unitName = "T9K45 Thunderclap";
        def.description = "Carries twelve RAM-57 missiles and twin 35 mm autocannons. The K-band radar guides up to eight missiles against four targets. Both weapons hold fire if a friendly crosses the firing line.";
        def.dontAutomaticallyAddToEncyclopedia = false;
        def.ShowInEncyclopedia = true;
        NativeAccess.Set(def, "disabled", false, typeof(UnitDefinition));
        NativeAccess.Set(def, "isEventContent", false, typeof(UnitDefinition));
        // Include the folded antenna and both outer rack edges in cargo packing.
        def.length = 8.70f;
        def.width = 3.83f;
        def.height = 4.45f;
        def.value = hull.value * 1.3f;
        var prefab = def.unitPrefab = Object.Instantiate(hull.unitPrefab, parent, false);
        prefab.name = Key;
        prefab.SetActive(true);
        var unit = prefab.GetComponent<GroundVehicle>();
        unit.definition = def;
        var turret = prefab.GetComponentInChildren<Turret>(true);
        var launcher = turret.GetComponentInChildren<MissileLauncher>(true);
        var radar = turret.GetComponent<Radar>();
        var optical = prefab.GetComponent<TargetDetector>();
        var part = turret.GetComponent<UnitPart>();
        var yaw = turret.transform;
        foreach (var lod in prefab.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
        foreach (var r in turret.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.enabled = false;
            r.forceRenderingOff = true;
            r.GetComponent<MeshFilter>().sharedMesh = null;
        }
        foreach (var c in turret.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        art.Hull(prefab.GetComponent<MeshRenderer>());
        yaw.localPosition = V(data.yaw);
        yaw.localRotation = Quaternion.identity;
        Box(yaw,new Vector3(0,.7f,0),new Vector3(2.35f,1.35f,4.36f));
        var shell = art.Load("T9K45");
        var meshes = shell.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r=>r.name);
        // Both new covers use the painted hatch area of this vehicle's own hull.
        // Share the resolved material, including its native gloss.
        meshes["Hatches__T45"].sharedMaterial = prefab.GetComponent<MeshRenderer>().sharedMaterial;
        Transform Joint(string group, Transform jointParent, Vector3 origin, Vector3 basePoint)
        {
            Transform p = Child(jointParent, group, origin-basePoint);
            foreach (var n in data.groups[group].nodes)
            {
                var mesh = meshes[n].transform;
                mesh.SetParent(p,false);
                mesh.localPosition -= origin;
            }
            return p;
        }

        var rig = prefab.AddComponent<T45Rig>();
        rig.Unit = unit;
        rig.Head = turret;
        rig.Search = radar;
        rig.Optical = optical;
        rig.Launcher = launcher;
        var y = V(data.yaw);
        Joint("Yaw",yaw,y,y);
        rig.Guns = Joint("Guns",yaw,V(data.guns),y);
        rig.Optic = Joint("EO",yaw,V(data.eo),y);
        rig.Rack = Joint("Rack",yaw,V(data.rack),y);
        rig.Fold = Joint("Fold",yaw,V(data.fold),y);
        rig.Whips = Joint("Whips",yaw,V(data.whips),y);
        rig.Spin = Joint("Spin",rig.Fold,V(data.spin),V(data.fold));
        rig.Travel = data.lockTravel;
        rig.Lock = new Transform[2];
        rig.Barrel = new Transform[2];
        rig.Rod = new Transform[2];
        rig.Top = new Vector3[2];
        for (int i=0;i<2;i++)
        {
            var side = i==0 ? "L" : "R";
            rig.Lock[i] = Joint("Lock"+side,yaw,y,y);
            rig.Barrel[i] = Joint("Barrel"+side,yaw,V(data.ramLower[i]),y);
            rig.Rod[i] = Joint("Rod"+side,yaw,V(data.ramUpper[i]),y);
            rig.Top[i] = V(data.ramUpper[i])-y;
            Box(rig.Rack,new Vector3(i==0 ? -1.562f : 1.562f,.53f,1.575f),new Vector3(.56f,.85f,4.04f));
        }

        Transform front = Child(yaw,"Tracking panel",V(data.radar)-y);
        Transform eo = Child(rig.Optic,"EOIR",new Vector3(.032f,.062f,.260f));
        ConfigureSensors(radar, optical, msv, front, eo);
        Gun gun = AddCannon(unit, spaag, rig.Guns, data);
        ConfigureLauncher(rig, data, meshes);
        var stations = new[] {
            new WeaponStation(unit,false,false,false,false) { Weapons = new List<Weapon>{gun}, WeaponInfo = Cannon },
            new WeaponStation(unit,false,false,false,false) { Weapons = new List<Weapon>{launcher}, WeaponInfo = Round.Info }
        };
        NativeAccess.Set(turret,"weaponStations",stations);
        NativeAccess.Set(turret,"elevationTransform",rig.Guns);
        NativeAccess.Set(turret,"minElevation",-10f);
        NativeAccess.Set(turret,"maxElevation",85f);
        var donorTurret = spaag.unitPrefab.GetComponentInChildren<Turret>(true);
        NativeAccess.Set(turret,"elevationRate",60f);
        NativeAccess.Set(turret,"traverseRate",60f);
        NativeAccess.Set(turret,"aimSolver",NativeAccess.CopyManaged(NativeAccess.Get(donorTurret,"aimSolver")));
        NativeAccess.Set(turret,"firesWithoutAiming",false);
        NativeAccess.Set(turret,"stowed",false);
        NativeAccess.Set(turret,"targetAssessmentInterval",.2f);
        NativeAccess.Set(turret,"newTargetSearchAfterFire",false);
        NativeAccess.Set(turret,"criticalParts",new []{part});
        NativeAccess.Set(turret,"targetDetectors",new List<TargetDetector>{radar,optical});
        NativeAccess.Set(part,"damageMaterial",new DamageMaterial {
            threshold = ((DamageMaterial)NativeAccess.Get(part,"damageMaterial"))?.threshold ?? 50f,
            indices = Array.Empty<byte>(), renderers = meshes.Values.Cast<Renderer>().ToList()
        });
        Wreck = art.Load(Path.Combine("T9K45","Wreck"));
        Wreck.name = "T9K45 collapsed";
        Box(Wreck.transform,new Vector3(0,-.46f,0),new Vector3(3.55f,1.86f,7.7f));
        NativeAccess.Set(unit,"wreckage",Wreck);
        foreach (var t in Wreck.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = prefab.layer;
        foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = prefab.layer;
        Plugin.ConfigureIdentities(prefab,Key);
        Object.DontDestroyOnLoad(def);
        Definition = def;
    }

    private static void ConfigureSensors(Radar radar, TargetDetector optical, VehicleDefinition msv, Transform front, Transform eo)
    {
        radar.RadarParameters = SensorProfile.Configure(msv.unitPrefab.GetComponentInChildren<Radar>(true).RadarParameters);
        NativeAccess.Set(radar, "scanner",front);
        NativeAccess.Set(radar, "radarCone",360f);
        NativeAccess.Set(optical,"scanner",eo);
        // Native visual limits still apply to missiles and ground units.
        NativeAccess.Set(optical,"visualRange",ThermalSight.VisualLimit);
        NativeAccess.Set(optical,"magnification",4f);
        NativeAccess.Set(optical,"maxSpeed",ThermalSight.SpeedLimit);
        foreach (var d in new [] { radar, optical })
        {
            NativeAccess.Set(d,"checkInterval",.85f);
            NativeAccess.Set(d,"alertCheckInterval",.45f);
            NativeAccess.Set(d,"shared",true);
            var rotators = (Array)NativeAccess.Get(d,"rotators");
            NativeAccess.Set(d,"rotators",Array.CreateInstance(rotators.GetType().GetElementType(),0));
        }
    }

    private static Gun AddCannon(GroundVehicle unit, VehicleDefinition aa, Transform mount, Layout data)
    {
        var donor = aa.unitPrefab.GetComponentInChildren<Gun>(true);
        var gun = Object.Instantiate(donor.gameObject,mount,false).GetComponent<Gun>();
        gun.name = "35mm Cannon";
        gun.transform.localPosition = Vector3.zero;
        gun.transform.localRotation = Quaternion.identity;
        gun.GetComponent<MeshRenderer>().enabled = false;
        gun.GetComponent<MeshRenderer>().forceRenderingOff = true;
        // Both AeroSentry muzzle rims end at the forward bound of its gun mesh.
        var gunMesh = gun.GetComponent<MeshFilter>();
        var donorTipZ = gunMesh.sharedMesh.bounds.max.z;
        gunMesh.sharedMesh = null;
        gun.AttachToUnit(unit);
        gun.velocityInherit = unit.GetComponent<Rigidbody>();
        var info = Cannon = Object.Instantiate(donor.info);
        Object.DontDestroyOnLoad(info);
        info.name = Key+"_35mm";
        info.weaponName = "35mm Cannon";
        info.shortName = "35mm";
        info.description = "Twin 35mm autocannons firing proximity-fused shells, effective against aircraft and lightly armored vehicles";
        // Stock Gun is attached directly. A non-missile weaponPrefab would
        // leave WeaponInfo.GetMaxSpeed() at -1 and break AimSolver.
        info.weaponPrefab = null;
        // Per-clone game balance relative to the AeroSentry. Gun.Awake caches its
        // interval and initial velocity. AimSolver reads the WeaponInfo speed.
        NativeAccess.Set(gun, "fireRate", (float)NativeAccess.Get(donor, "fireRate") * 1.10f);
        // Native FixedUpdate can quantise both guns to the same burst duration.
        // Shorten the magazine pause so the advantage persists across bursts.
        NativeAccess.Set(gun, "reloadTime", (float)NativeAccess.Get(donor, "reloadTime") * .85f);
        info.muzzleVelocity *= 1.05f;
        info.maxSpeed = info.muzzleVelocity;
        info.massPerRound *= 1.35f;
        info.pierceDamage *= 1.25f;
        info.blastDamage *= 1.25f;
        gun.info = info;
        var muzzles = (Transform[])NativeAccess.Get(gun,"muzzles");
        if (muzzles.Length != 2) throw new InvalidDataException("AeroSentry muzzle count changed");
        for (int i=0;i<2;i++)
        {
            var m = muzzles[i];
            var side = m.name.EndsWith("L") ? 0 : 1;
            m.localPosition = V(data.muzzles[side])-V(data.guns);
            // The stretched flash extends behind its center. Keep the donor's
            // axial lead while the shot and smoke originate at our muzzle.
            var flash = gun.transform.Find("muzzleFlash"+(side==0 ? "L":"R"));
            var lead = flash.localPosition.z - donorTipZ;
            flash.localPosition = m.localPosition + Vector3.forward * lead;
        }
        // The AeroSentry stores this on the hull, outside the cloned gun.
        // SetGlobalParticles.Start binds the two smoke emitters to Datum.origin
        // when each vehicle spawns. Leave the separate flash children local.
        var smoke = muzzles.Select(m=>m.GetComponent<ParticleSystem>()).ToList();
        if (smoke.Any(p=>!p)) throw new InvalidDataException("AeroSentry muzzle smoke changed");
        var followDatum = gun.gameObject.AddComponent<SetGlobalParticles>();
        NativeAccess.Set(followDatum,"systems",smoke);
        return gun;
    }

    private static void ConfigureLauncher(T45Rig rig, Layout data, Dictionary<string,MeshRenderer> meshes)
    {
        var l = rig.Launcher;
        l.AttachToUnit(rig.Unit);
        l.transform.SetParent(rig.Rack,false);
        l.transform.localPosition = Vector3.zero;
        l.transform.localRotation = Quaternion.identity;
        l.missile = Round.Definition;
        l.info = Round.Info;
        l.ammo = 12;
        NativeAccess.Set(l,"fireInterval",Round.Interval);
        NativeAccess.Set(l,"ejectionVelocity",Vector3.zero);
        foreach (var t in (Transform[])NativeAccess.Get(l,"launchTransforms")) Object.DestroyImmediate(t.gameObject);
        var cells = new Transform[12];
        rig.Caps = new GameObject[12];
        for (int i=0;i<Order.Length;i++)
        {
            int index = Order[i];
            cells[i] = Child(rig.Rack, "RAM-57 "+(index+1), V(data.tubeCenters[index])-V(data.rack));
            rig.Caps[i] = Child(rig.Rack,data.caps[index],Vector3.zero).gameObject;
            foreach (var n in data.groups[data.caps[index]].nodes)
            {
                var mesh = meshes[n].transform;
                mesh.SetParent(rig.Caps[i].transform,false);
                mesh.localPosition -= V(data.rack);
            }
        }
        NativeAccess.Set(l,"launchTransforms",cells);
    }
}
