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

[BepInDependency("local.stormguard.transport.provider", "0.9.1")]
[BepInPlugin(Id, "PALA IADS Thunderclap", Version)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "local.t9k45";
    public const string Version = "0.9.1";
    internal static ManualLogSource Log;
    internal static string Assets => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Assets");
    private GameObject templates;
    private float next;

    private void Awake()
    {
        Log = Logger;
        DontDestroyOnLoad(transform.root.gameObject);
        new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
    }


    private void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        var enc = Encyclopedia.i;
        if (!enc || enc.IndexLookup == null || Encyclopedia.Lookup == null || enc.vehicles == null || enc.missiles == null) return;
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
            Register(enc, Round.Definition);
            Register(enc, Vehicle.Definition);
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
            enabled = false;
            Log.LogError("T9K45 registration failed. " + ex);
        }
    }

    private static void Register(Encyclopedia enc, UnitDefinition def)
    {
        if (Encyclopedia.Lookup.TryGetValue(def.jsonKey, out var existing) && existing != def)
            throw new InvalidOperationException("Duplicate definition " + def.jsonKey);
        Encyclopedia.Lookup[def.jsonKey] = def;
        var index = enc.IndexLookup.IndexOf(def);
        if (index < 0)
        {
            index = enc.IndexLookup.Count;
            enc.IndexLookup.Add(def);
        }
        ((INetworkDefinition)def).LookupIndex = index;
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
