using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace LocalStormguard;

internal static partial class Stormguard
{
	internal sealed class Pose
	{
		public float[] position;

		public float[] rotation;
	}

	internal sealed class Tube
	{
		public int number;

		public float[] mouth;

		public float[] rear;
	}

	internal sealed class Group
	{
		public string[] nodes;
	}

	internal sealed class RigData
	{
		public int triangles;

		public int renderers;

		public string sourceSha256;

		public float[] turretOrigin;

		public string[] wheelGroups;

		public Dictionary<string, Pose>[] poses;

		public Tube[] tubes;

		public Dictionary<string, Group> groups;
	}

	private sealed class GroundPaint
	{
		private readonly string folder;

		private readonly Material donor;

		private readonly Material nativeTracks;
        private readonly Material nativeBody;

		internal GroundPaint(string folder, VehicleDefinition source)
		{
			this.folder = folder;
			Renderer renderer = (Renderer)NativeAccess.Get(source.unitPrefab.GetComponent<GroundVehicle>(), "tracks");
			if (renderer == null || renderer.sharedMaterial == null)
			{
				throw new InvalidOperationException("Native Boltstrike track material is missing.");
			}
			nativeTracks = renderer.sharedMaterial;
            nativeBody = source.unitPrefab.GetComponent<MeshRenderer>().sharedMaterial;
			donor = (from r in source.unitPrefab.GetComponentsInChildren<MeshRenderer>(includeInactive: true)
				select r.sharedMaterial).First((Material m) => m != null && m.shader.name == "Universal Render Pipeline/Lit");
		}

		internal Material Create(VisualLoader.MaterialRecord row, List<UnityEngine.Object> owned)
		{
			if (row.id == "Boltstrike_Green") return FamilyPaint(nativeBody, owned);
            if (row.id == "Stock_Tracks")
			{
				Material material = new Material(nativeTracks)
				{
					name = "Stormguard_Stock_Tracks"
				};
				owned.Add(material);
				UnityEngine.Object.DontDestroyOnLoad(material);
				return material;
			}
			Material material2 = new Material(donor)
			{
				name = "Stormguard_" + row.id
			};
			owned.Add(material2);
			material2.SetColor("_BaseColor", Color.white);
			material2.SetColor("_Color", Color.white);
			material2.SetTexture("_BaseMap", Texture(row.diffuse, linear: false, owned));
			material2.SetTexture("_MainTex", material2.GetTexture("_BaseMap"));
			material2.SetTexture("_BumpMap", Texture(row.normal, linear: true, owned));
			material2.SetTexture("_MetallicGlossMap", Texture(row.specular, linear: false, owned));
			material2.SetTexture("_OcclusionMap", Texture("textures/" + row.id + "_AO.png", linear: false, owned));
			material2.SetFloat("_BumpScale", 1f);
			material2.SetFloat("_Smoothness", 1f);
			material2.SetFloat("_OcclusionStrength", (row.id == "Ward_Canister") ? 0.5f : 1f);
			material2.EnableKeyword("_NORMALMAP");
			material2.EnableKeyword("_METALLICSPECGLOSSMAP");
			material2.EnableKeyword("_OCCLUSIONMAP");
			UnityEngine.Object.DontDestroyOnLoad(material2);
			return material2;
		}

		private Texture2D Texture(string path, bool linear, List<UnityEngine.Object> owned)
		{
			Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear)
			{
				name = "Stormguard_" + Path.GetFileNameWithoutExtension(path),
				filterMode = FilterMode.Trilinear,
				anisoLevel = 4
			};
			owned.Add(texture2D);
			if (!texture2D.LoadImage(File.ReadAllBytes(Path.Combine(folder, path)), markNonReadable: false))
			{
				throw new InvalidDataException(path);
			}
			texture2D.Compress(highQuality: false);
			texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
			UnityEngine.Object.DontDestroyOnLoad(texture2D);
			return texture2D;
		}
	}

	internal const string Key = "vks_t9k42_stormguard";

	internal const string MissileKey = "vks_ward_er";

	internal static VehicleDefinition Definition;

	internal static MissileDefinition Ward;

	internal static WeaponInfo WeaponInfo;

	internal static RigData Rig;

	internal const float LaunchInterval = 2f;

	private static GameObject visual;

	internal static void EnsureRegistered(Encyclopedia encyclopedia, Transform parent, ManualLogSource log)
	{
		string text = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Assets", "Stormguard");
		if (!Directory.Exists(text))
		{
			return;
		}
		if (Definition == null)
		{
			Rig = JsonConvert.DeserializeObject<RigData>(File.ReadAllText(Path.Combine(text, "rig.json")));
			if (Rig == null || Rig.tubes.Length != 8 || Rig.poses.Length != 11 || Rig.wheelGroups.Length != 18)
			{
				throw new InvalidDataException("Stormguard rig does not match the approved eight-round vehicle.");
			}
			VehicleDefinition vehicleDefinition = encyclopedia.vehicles.FirstOrDefault((VehicleDefinition v) => v != null && v.jsonKey == "RadarSAM1");
			if (vehicleDefinition == null)
			{
				throw new InvalidOperationException("Stormguard requires the native Boltstrike vehicle.");
			}
			try
			{
				BuildWard(parent);
				GroundPaint groundPaint = new GroundPaint(text, vehicleDefinition);
				visual = VisualLoader.LoadFromFolder(text, "StormguardVisual", parent, log, groundPaint.Create, vehicleDefinition.unitPrefab);
				Definition = BuildVehicle(vehicleDefinition, parent);
			}
			catch
			{
				if (Definition != null)
				{
					UnityEngine.Object.Destroy(Definition.unitPrefab);
					UnityEngine.Object.Destroy(Definition);
					Definition = null;
				}
				if (Ward != null)
				{
					UnityEngine.Object.Destroy(Ward.unitPrefab);
					UnityEngine.Object.Destroy(Ward);
					Ward = null;
				}
				if (WeaponInfo != null)
				{
					UnityEngine.Object.Destroy(WeaponInfo);
					WeaponInfo = null;
				}
				VisualLoader.DestroyFailedTemplate(visual);
				visual = null;
				throw;
			}
			log.LogInfo("Standalone Stormguard and RAM-68 ready.");
		}
		Register(encyclopedia, Ward);
		Register(encyclopedia, Definition);
		EnsureGreen(encyclopedia, parent, log);
		if (!encyclopedia.missiles.Contains(Ward))
		{
			encyclopedia.missiles.Add(Ward);
		}
		if (!encyclopedia.vehicles.Contains(Definition))
		{
			encyclopedia.vehicles.Add(Definition);
			NativeAccess.Set(encyclopedia, "aircraftAndVehiclesCache", null);
		}
	    if (!modernFailed)
        {
            try { EnsureModern(encyclopedia, parent, log); }
            catch(Exception ex)
            {
                modernFailed = true;
                log.LogError("Boltstrike-M registration failed. " + ex);
            }
        }
    }

    private static bool modernFailed;

    private static void Register(Encyclopedia encyclopedia, UnitDefinition definition) =>
        PalaCatalog.Stage(definition);

	private static void BuildWard(Transform parent)
	{
		WardFactory.Build(parent, out Ward, out WeaponInfo);
	}

	private static void Remove<T>(GameObject prefab) where T : Component
	{
		T component = prefab.GetComponent<T>();
		if (component != null)
		{
			UnityEngine.Object.DestroyImmediate(component);
		}
	}

	private static VehicleDefinition BuildVehicle(VehicleDefinition donor, Transform parent)
	{
		VehicleDefinition vehicleDefinition = UnityEngine.Object.Instantiate(donor);
		vehicleDefinition.name = (vehicleDefinition.jsonKey = "vks_t9k42_stormguard");
		vehicleDefinition.unitName = "T9K42 Stormguard";
		vehicleDefinition.code = "T9K42";
		vehicleDefinition.description = "Detects a 1 m² target at about 85 km and stealth aircraft at much shorter ranges. Can fire one of its 8 RAM-68 missiles every 4 seconds.";
		vehicleDefinition.length = 10.0608f;
		vehicleDefinition.width = 3.8228f;
		vehicleDefinition.height = 5.15f;
		vehicleDefinition.mass = 46000f;
		vehicleDefinition.value = donor.value * 1.2f;
		vehicleDefinition.dontAutomaticallyAddToEncyclopedia = false;
		vehicleDefinition.ShowInEncyclopedia = true;
		NativeAccess.Set(vehicleDefinition, "disabled", false, typeof(UnitDefinition));
		NativeAccess.Set(vehicleDefinition, "isEventContent", false, typeof(UnitDefinition));
		GameObject prefab = UnityEngine.Object.Instantiate(donor.unitPrefab, parent, worldPositionStays: false);
		vehicleDefinition.unitPrefab = prefab;
		prefab.name = "vks_t9k42_stormguard";
        // Spawner.SpawnVehicle relies on Awake on an active clone.
        // Our parked template stays inert beneath the inactive plugin parent.
        prefab.SetActive(true);
		try
		{
			GroundVehicle component = prefab.GetComponent<GroundVehicle>();
			component.definition = vehicleDefinition;
			float a = (float)NativeAccess.Get(component, "springRate");
			float num = (float)NativeAccess.Get(component, "suspensionTravel");
			float num2 = Mathf.Max(0f, num - vehicleDefinition.mass * 9.81f / Mathf.Max(a, 1f));
			Turret turret = prefab.GetComponentInChildren<Turret>(includeInactive: true);
			MissileLauncher componentInChildren = prefab.GetComponentInChildren<MissileLauncher>(includeInactive: true);
			Radar componentInChildren2 = prefab.GetComponentInChildren<Radar>(includeInactive: true);
			UnitPart component2 = prefab.GetComponent<UnitPart>();
			UnitPart component3 = turret.GetComponent<UnitPart>();
			LODGroup[] componentsInChildren = prefab.GetComponentsInChildren<LODGroup>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren[i]);
			}
			Renderer[] componentsInChildren2 = prefab.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren2)
			{
				if (!(renderer is ParticleSystemRenderer) && !(renderer is TrailRenderer))
				{
					renderer.enabled = false;
					renderer.forceRenderingOff = true;
				}
			}
			Collider[] componentsInChildren3 = prefab.GetComponentsInChildren<Collider>(includeInactive: true);
			for (int i = 0; i < componentsInChildren3.Length; i++)
			{
				UnityEngine.Object.DestroyImmediate(componentsInChildren3[i]);
			}
			turret.transform.localPosition = V(Rig.turretOrigin) + Vector3.down * (num2 + 0.06f);
			turret.transform.localRotation = Quaternion.identity;
			GameObject gameObject = UnityEngine.Object.Instantiate(visual, prefab.transform, worldPositionStays: false);
			gameObject.name = "StormguardVisual";
			Dictionary<string, Transform> dictionary = gameObject.GetComponentsInChildren<MeshRenderer>(includeInactive: true).ToDictionary((MeshRenderer r) => r.name, (MeshRenderer r) => r.transform);
			Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
			foreach (KeyValuePair<string, Group> group in Rig.groups)
			{
				Transform transform = new GameObject(group.Key).transform;
				transform.SetParent((group.Key == "Hull" || group.Key == "Tracks" || group.Key.StartsWith("Wheel_", StringComparison.Ordinal)) ? prefab.transform : turret.transform, worldPositionStays: false);
				Transform transform2 = dictionary[group.Value.nodes[0]];
				transform.localPosition = transform2.localPosition;
				transform.localRotation = transform2.localRotation;
				if (transform.parent == prefab.transform)
				{
					transform.localPosition += Vector3.down * num2;
				}
				string[] nodes = group.Value.nodes;
				foreach (string key in nodes)
				{
					Transform transform3 = dictionary[key];
					transform3.SetParent(transform, worldPositionStays: false);
					transform3.localPosition = Vector3.zero;
					transform3.localRotation = Quaternion.identity;
                    ChassisRecipe.PlaceFallback(transform3);
				}
				groups.Add(group.Key, transform);
			}
			Transform transform4 = groups["Launcher"];
			foreach (KeyValuePair<string, Transform> item in groups)
			{
				if (item.Key.StartsWith("Cap_", StringComparison.Ordinal))
				{
					item.Value.SetParent(transform4, worldPositionStays: false);
					item.Value.localPosition = Vector3.zero;
					item.Value.localRotation = Quaternion.identity;
				}
			}
			Transform transform5 = new GameObject("Launch clearance ray").transform;
			transform5.SetParent(transform4, worldPositionStays: false);
			transform5.localPosition = new Vector3(0f, 1.4f, 5.4f);
			componentInChildren.transform.SetParent(transform4, worldPositionStays: false);
			componentInChildren.transform.localPosition = Vector3.zero;
			componentInChildren.transform.localRotation = Quaternion.identity;
			componentInChildren.missile = Ward;
			NativeAccess.Set(componentInChildren, "info", WeaponInfo);
			NativeAccess.Set(componentInChildren, "ammo", 8);
			NativeAccess.Set(componentInChildren, "fireInterval", BalanceRules.StormInterval);
			NativeAccess.Set(componentInChildren, "reloadTime", 30f);
			NativeAccess.Set(componentInChildren, "ejectionVelocity", Vector3.zero);
			NativeAccess.Set(componentInChildren, "launchParticles", null);
			Transform[] array = new Transform[8];
			Tube[] tubes = Rig.tubes;
			foreach (Tube tube in tubes)
			{
				Transform transform6 = new GameObject("Ward-ER tube " + tube.number).transform;
				transform6.SetParent(transform4, worldPositionStays: false);
				transform6.localPosition = V(tube.mouth) - Vector3.forward * 2.5f;
				array[tube.number - 1] = transform6;
			}
			NativeAccess.Set(componentInChildren, "launchTransforms", array);
			NativeAccess.Set(turret, "elevationTransform", transform5);
			NativeAccess.Set(turret, "minElevation", 45f);
			NativeAccess.Set(turret, "maxElevation", 45f);
			NativeAccess.Set(turret, "targetAssessmentInterval", 0.5f);
			NativeAccess.Set(turret, "newTargetSearchAfterFire", true);
			NativeAccess.Set(turret, "firesWithoutAiming", false);
			FieldInfo fieldInfo = AccessTools.Field(typeof(Turret), "targetAcquisitionMode");
			fieldInfo.SetValue(turret, Enum.ToObject(fieldInfo.FieldType, 3));
			NativeAccess.Set(turret, "stowed", false);
			NativeAccess.Set(turret, "criticalParts", new UnitPart[1] { component3 });
			Transform transform7 = new GameObject("AESA scan origin").transform;
			transform7.SetParent(turret.transform, worldPositionStays: false);
			transform7.localPosition = new Vector3(0f, 4.1f, 3.36f);
			transform7.localRotation = Quaternion.Euler(-45f, 0f, 0f);
			NativeAccess.Set(componentInChildren2, "scanner", transform7);
			NativeAccess.Set(componentInChildren2, "radarCone", 65f);
			NativeAccess.Set(componentInChildren2, "checkInterval", 0.75f);
			NativeAccess.Set(componentInChildren2, "alertCheckInterval", 0.5f);
			NativeAccess.Set(componentInChildren2, "visualRange", 8000f);
			NativeAccess.Set(componentInChildren2, "magnification", 4f);
			NativeAccess.Set(componentInChildren2, "shared", true);
			EmptyArray(componentInChildren2, "rotators");
			Transform transform8 = new GameObject("EOIR scan origin").transform;
			transform8.SetParent(groups["EOIR"], worldPositionStays: false);
			TargetDetector[] componentsInChildren4 = prefab.GetComponentsInChildren<TargetDetector>(includeInactive: true);
			foreach (TargetDetector targetDetector in componentsInChildren4)
			{
				if (targetDetector != componentInChildren2)
				{
					NativeAccess.Set(targetDetector, "scanner", transform8);
					NativeAccess.Set(targetDetector, "visualRange", 8000f);
					NativeAccess.Set(targetDetector, "magnification", 4f);
					NativeAccess.Set(targetDetector, "maxSpeed", 2000f);
					NativeAccess.Set(targetDetector, "shared", true);
					EmptyArray(targetDetector, "rotators");
				}
			}
			componentInChildren2.RadarParameters = (RadarParams)NativeAccess.CopyManaged(componentInChildren2.RadarParameters);
			componentInChildren2.RadarParameters.maxRange = BalanceRules.Stormguard;
			componentInChildren2.RadarParameters.minSignal = .5f;
			component2.mass = 36000f;
			component3.mass = 8000f;
			SetDamageRenderers(component2, groups.Where((KeyValuePair<string, Transform> p) => p.Value.parent == prefab.transform).SelectMany((KeyValuePair<string, Transform> p) => p.Value.GetComponentsInChildren<Renderer>(includeInactive: true)));
			SetDamageRenderers(component3, groups.Where((KeyValuePair<string, Transform> p) => p.Value.parent == turret.transform && p.Key != "Launcher").SelectMany((KeyValuePair<string, Transform> p) => p.Value.GetComponentsInChildren<Renderer>(includeInactive: true)));
			AddBox(component2.gameObject, new Vector3(0f, 1.23f - num2, 0f), new Vector3(3.65f, 1.8f, 9.65f));
			AddBox(component3.gameObject, new Vector3(0f, 2.78f, -0.2f), new Vector3(3.53f, 0.85f, 7.12f));
			AddBox(component3.gameObject, new Vector3(0f, 4.02f, 2.8f), new Vector3(3.25f, 1.7f, 1.35f));
			UnitPart unitPart = transform4.gameObject.AddComponent<UnitPart>();
			unitPart.parentUnit = component;
			unitPart.mass = 2000f;
			NativeAccess.Set(unitPart, "armorProperties", NativeAccess.CopyManaged(NativeAccess.Get(component3, "armorProperties")));
			NativeAccess.Set(unitPart, "damageMaterial", new DamageMaterial
			{
				threshold = 50f,
				indices = new byte[0],
				renderers = transform4.GetComponentsInChildren<Renderer>(includeInactive: true).ToList()
			});
			AddBox(transform4.gameObject, new Vector3(0f, 0.65f, 2.63f), new Vector3(2.85f, 1.4f, 5.3f));
			NativeAccess.Set(turret, "criticalParts", new UnitPart[2] { component3, unitPart });
			EmptyArray(component, "wheels");
			NativeAccess.Set(component, "tracks", null);
			EmptyArray(component, "deployableParts");
			StormguardRig stormguardRig = prefab.AddComponent<StormguardRig>();
			stormguardRig.Vehicle = component;
			stormguardRig.Turret = turret;
			stormguardRig.Scanner = componentInChildren2;
			stormguardRig.Launcher = componentInChildren;
			stormguardRig.Pack = transform4;
			stormguardRig.Mount = component3;
			stormguardRig.Rack = unitPart;
			stormguardRig.Hydraulics = new Transform[4]
			{
				groups["HydBarrel_L"],
				groups["HydBarrel_R"],
				groups["HydRod_L"],
				groups["HydRod_R"]
			};
			stormguardRig.Caps = (from num3 in Enumerable.Range(1, 8)
				select groups["Cap_" + num3.ToString("00")].gameObject).ToArray();
			stormguardRig.Tracks = groups["Tracks"].GetComponentInChildren<Renderer>();
			stormguardRig.ArtRenderers = dictionary.Values.Select((Transform t) => t.GetComponent<Renderer>()).ToArray();
			stormguardRig.ApplyPose(0f);
			stormguardRig.Turret.gameObject.AddComponent<StormguardTurretHold>().Rig = stormguardRig;
			NativeAccess.Set(component, "wreckage", BuildWreck(donor, parent, num2, prefab.layer));
			Transform[] componentsInChildren5 = prefab.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren5.Length; i++)
			{
				componentsInChildren5[i].gameObject.layer = prefab.layer;
			}
			Plugin.ConfigureIdentities(prefab, "vks_t9k42_stormguard");
			UnityEngine.Object.DontDestroyOnLoad(vehicleDefinition);
			return vehicleDefinition;
		}
		catch
		{
			UnityEngine.Object.Destroy(prefab);
			UnityEngine.Object.Destroy(vehicleDefinition);
			throw;
		}
	}

	private static void SetDamageRenderers(UnitPart part, IEnumerable<Renderer> renderers)
	{
		DamageMaterial damageMaterial = (DamageMaterial)NativeAccess.Get(part, "damageMaterial");
		DamageMaterial value = new DamageMaterial
		{
			threshold = (damageMaterial?.threshold ?? 50f),
			indices = new byte[0],
			renderers = renderers.Distinct().ToList()
		};
		NativeAccess.Set(part, "damageMaterial", value);
	}

	private static void AddBox(GameObject root, Vector3 center, Vector3 size)
	{
		BoxCollider boxCollider = root.AddComponent<BoxCollider>();
		boxCollider.center = center;
		boxCollider.size = size;
	}

	private static void EmptyArray(object owner, string name)
	{
		FieldInfo fieldInfo = AccessTools.Field(owner.GetType(), name);
		fieldInfo.SetValue(owner, Array.CreateInstance(fieldInfo.FieldType.GetElementType(), 0));
	}

	internal static Vector3 V(float[] a)
	{
		return new Vector3(a[0], a[1], a[2]);
	}
}
