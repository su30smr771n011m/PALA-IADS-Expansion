using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LocalT9K45;

[BepInDependency("local.stormguard.transport.provider", "0.9.7")]
[BepInPlugin(Id, "PALA IADS Thunderclap", Version)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "local.t9k45";
    public const string Version = "0.9.7";
    internal static ManualLogSource Log;
    internal static string Assets => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Assets");
    private GameObject templates;
    private bool failed;

    private void Awake()
    {
        Log = Logger;
        DontDestroyOnLoad(transform.root.gameObject);
        new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
        LocalStormguard.PalaCatalog.CollectThunderclap+=Collect;
    }


    private void OnDestroy() => LocalStormguard.PalaCatalog.CollectThunderclap-=Collect;

    private void Collect(Encyclopedia enc)
    {
        if(failed)return;
        if (Vehicle.Definition && Encyclopedia.Lookup.TryGetValue(Vehicle.Key, out var v) && v == Vehicle.Definition &&
            Encyclopedia.Lookup.TryGetValue(Round.Key, out var m) && m == Round.Definition &&
            enc.vehicles.Contains(Vehicle.Definition) && enc.missiles.Contains(Round.Definition)) return;
        try
        {
            if (!Vehicle.Definition)
            {
                VehicleDefinition Donor(string key) => enc.vehicles.FirstOrDefault(d => d && d.jsonKey == key && d.unitPrefab);
                if (!Donor("vks_t9k41_boltstrike_green")) return;
                var hull = Donor("RadarSAM1");
                var aa = Donor("SPAAG1");
                var radar = Donor("Truck2-R");
                if (!hull || !aa || !radar || !enc.missiles.Any(d => d && d.jsonKey == "SAM_Radar1" && d.unitPrefab)) return;
                if (Encyclopedia.Lookup.ContainsKey(Vehicle.Key) || Encyclopedia.Lookup.ContainsKey(Round.Key))
                    throw new InvalidOperationException("T9K45 definition conflict.");
                templates = new GameObject("T9K45 templates");
                templates.SetActive(false);
                DontDestroyOnLoad(templates);
                var art = new Art(hull, templates.transform);
                Round.Build(enc, templates.transform, art.Load("RAM57"));
                Vehicle.Build(art, hull, aa, radar, templates.transform);
            }
            LocalStormguard.PalaCatalog.Stage(Round.Definition);
            LocalStormguard.PalaCatalog.Stage(Vehicle.Definition);
            Cargo.Configure();
            if (!enc.missiles.Contains(Round.Definition)) enc.missiles.Add(Round.Definition);
            if (!enc.vehicles.Contains(Vehicle.Definition))
            {
                enc.vehicles.Add(Vehicle.Definition);
                NativeAccess.Set(enc, "aircraftAndVehiclesCache", null);
            }
            Log.LogInfo("Registered "+Vehicle.Definition.unitName+" with "+Vehicle.Cannon.weaponName+" and twelve RAM-57 rounds.");
        }
        catch(Exception ex)
        {
            failed = true;
            Log.LogError("T9K45 registration failed. " + ex);
        }
    }

    internal static void ConfigureIdentities(GameObject prefab, string key)
    {
        var own = prefab.GetComponentsInChildren<NetworkIdentity>(true);
        var seen = new HashSet<int>(Resources.FindObjectsOfTypeAll<NetworkIdentity>()
            .Where(n => n && !own.Contains(n)).Select(n => n.PrefabHash));
        foreach (var item in own)
        {
            var path = new Stack<string>();
            for (var p = item.transform; p != prefab.transform; p = p.parent)
                path.Push(p.name + "[" + p.GetSiblingIndex() + "]");
            uint hash = 2166136261u;
            foreach (var ch in Id + ":" + key + ":" + string.Join("/", path))
                hash = unchecked((hash ^ ch) * 16777619);
            if (hash == 0 || !seen.Add((int)hash)) throw new InvalidOperationException("Duplicate prefab " + key);
            item.ClearSceneId();
            item.PrefabHash = (int)hash;
            NativeAccess.Set(item, "_hasSpawned", false);
            item.ClearNetworkBehaviourCache();
        }
    }
}
