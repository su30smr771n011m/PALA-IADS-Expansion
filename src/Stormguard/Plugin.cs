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

namespace LocalStormguard;

[BepInIncompatibility("com.vks.grounddefence")]
[BepInPlugin("local.stormguard.transport.provider", "PALA IADS Expansion", "0.9.7")]
public sealed class Plugin : BaseUnityPlugin
{
	public const string Id = "local.stormguard.transport.provider";

	public const string Version = "0.9.7";

	internal static ManualLogSource Log;

	private GameObject templates;

	private float nextRegistration;
    internal static Plugin Instance;

	private bool registrationFailed;

	internal static string AssetFolder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Assets");

	private void Awake()
	{
		Log = base.Logger;
        Instance = this;
		base.transform.root.gameObject.hideFlags = HideFlags.HideAndDontSave;
		UnityEngine.Object.DontDestroyOnLoad(base.transform.root.gameObject);
		WardMotorNetwork.Register(NetworkManagerNuclearOption.i);
		new Harmony("local.stormguard.transport.provider").PatchAll(typeof(Plugin).Assembly);
		base.Logger.LogInfo("Stormguard registration initialized.");
	}

	private void Update()
	{
		PackJoin.Tick();
        if (registrationFailed || Time.unscaledTime < nextRegistration)
		{
			return;
		}
		nextRegistration = Time.unscaledTime + 1f;
		RegisterPack();
    }

    internal void RegisterPack()
    {
        if (registrationFailed) return;
		Encyclopedia e = Encyclopedia.i;
		if (!(e != null) || e.IndexLookup == null || Encyclopedia.Lookup == null || !e.vehicles.Any((VehicleDefinition d) => d != null && d.jsonKey == "RadarSAM1" && d.unitPrefab != null) || !e.missiles.Any((MissileDefinition d) => d != null && d.jsonKey == "AAM2" && d.unitPrefab != null) || !e.missiles.Any((MissileDefinition d) => d != null && d.jsonKey == "SAM_Radar1" && d.unitPrefab != null))
		{
			return;
		}
		if (templates == null)
		{
			templates = new GameObject("Stormguard templates");
			templates.SetActive(value: false);
			UnityEngine.Object.DontDestroyOnLoad(templates);
		}
		try
        {
            Stormguard.EnsureRegistered(e, templates.transform, base.Logger);
            Stormguard.RegisterSupport(e, templates.transform);
            Stormguard.RegisterHeavy(e, templates.transform);
            PalaCatalog.Collect(e);
            PalaCatalog.Register(e);
        }
        catch(Exception ex)
        {
            registrationFailed = true;
            base.Logger.LogError("Stormguard registration failed. " + ex);
        }
    }

	internal static void ConfigureIdentities(GameObject prefab, string key)
	{
		HashSet<NetworkIdentity> own = new HashSet<NetworkIdentity>(prefab.GetComponentsInChildren<NetworkIdentity>(includeInactive: true));
		HashSet<int> hashSet = new HashSet<int>(from n in Resources.FindObjectsOfTypeAll<NetworkIdentity>()
			where n != null && !own.Contains(n)
			select n.PrefabHash);
		foreach (NetworkIdentity item in own)
		{
			List<string> list = new List<string>();
			Transform parent = item.transform;
			while (parent != prefab.transform)
			{
				list.Add(parent.name + "[" + parent.GetSiblingIndex() + "]");
				parent = parent.parent;
			}
			list.Reverse();
			uint num = 2166136261u;
			string text = "local.stormguard.transport.provider:" + key + ":" + string.Join("/", list);
			foreach (char c in text)
			{
				num ^= c;
				num *= 16777619;
			}
			if (num == 0 || !hashSet.Add((int)num))
			{
				throw new InvalidOperationException("VKS prefab identity collision: " + key);
			}
			item.ClearSceneId();
			item.PrefabHash = (int)num;
			NativeAccess.Set(item, "_hasSpawned", false);
			item.ClearNetworkBehaviourCache();
		}
	}
}
