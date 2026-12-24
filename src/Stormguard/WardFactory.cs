using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LocalStormguard;

internal static class WardFactory
{
	// The 45 kg R9 and 70 kg ARAD-116 have the same stock air burst.
	// Warhead.Detonate spawns it at authored size. The other slots,
	// including armour and surface impacts, remain on our own copy.
	internal static void LargeAirburst(Missile round)
	{
		var stock = Encyclopedia.i.missiles.FirstOrDefault(d => d && d.jsonKey == "SAM_Radar2");
		if (!stock || !stock.unitPrefab) return;
		var donor = stock.unitPrefab.GetComponent<Missile>();
		if (!donor) return;
		var source = NativeAccess.Get(donor, "warhead");
		var local = NativeAccess.Get(round, "warhead");
		if (source == null || local == null || ReferenceEquals(source, local)) return;
		var burst = NativeAccess.Get(source, "airEffect") as GameObject;
		if (burst) NativeAccess.Set(local, "airEffect", burst);
	}

	internal static void Build(Transform parent, out MissileDefinition definition, out WeaponInfo info)
	{
		MissileDefinition missileDefinition = Encyclopedia.i.missiles.First((MissileDefinition d) => d != null && d.jsonKey == "AAM2");
		Missile component = missileDefinition.unitPrefab.GetComponent<Missile>();
		definition = UnityEngine.Object.Instantiate(missileDefinition);
		definition.name = (definition.jsonKey = "vks_ward_er");
		definition.unitName = (definition.code = "RAM-68");
		definition.description = "RAM-68 follows delayed reports until its own radar locks. Below 10 m it predicts the last track. It can reacquire only its original target and self-destructs after passing the predicted position.";
		definition.bogeyName = "Missile";
		definition.dontAutomaticallyAddToEncyclopedia = false;
		definition.IsObstacle = false;
		definition.mass = 420f;
		definition.radarSize = 0.2f;
		NativeAccess.Set(definition, "cachedMass", null, typeof(MissileDefinition));
		NativeAccess.Set(definition, "disabled", false, typeof(UnitDefinition));
		NativeAccess.Set(definition, "isEventContent", false, typeof(UnitDefinition));
		definition.value = 1.5f;
		definition.width = (definition.height = 0.3502082f);
		definition.length = 4.8f;
		definition.roleIdentity = new RoleIdentity
		{
			antiAir = 1f,
			antiMissile = 1f
		};
		definition.typeIdentity = new TypeIdentity(0f, 0f, 1f, 0f, 0f);
		GameObject gameObject = UnityEngine.Object.Instantiate(missileDefinition.unitPrefab, parent, worldPositionStays: false);
		gameObject.name = "vks_ward_er";
		gameObject.transform.localPosition = Vector3.zero;
		gameObject.transform.localRotation = Quaternion.identity;
		gameObject.transform.localScale = Vector3.one;
		gameObject.SetActive(value: true);
		definition.unitPrefab = gameObject;
		Missile component2 = gameObject.GetComponent<Missile>();
		component2.definition = definition;
		component2.boosterIsAttached = false;
		info = UnityEngine.Object.Instantiate(component.GetWeaponInfo());
		info.name = "vks_ward_er_info";
		info.weaponName = (info.shortName = "RAM-68");
		info.description = definition.description;
		info.weaponPrefab = gameObject;
		info.massPerRound = 420f;
		info.costPerRound = 1.5f;
		info.maxSpeed = 1389f;
		info.fireInterval = BalanceRules.StormInterval;
		info.muzzleVelocity = 0f;
		info.missile = true;
		info.gun = (info.bomb = (info.nuclear = (info.energy = (info.hideInDisplay = false))));
		info.overHorizon = false;
		info.effectiveness = definition.roleIdentity;
		info.pK = 0.95f;
		info.blastDamage = 45f;
		info.pierceDamage = 120f;
		info.targetRequirements = new TargetRequirements
		{
			minRange = 926f,
			maxRange = WardErPolicy.FullRange,
			minAltitude = WardErPolicy.Floor,
			maxAltitude = 18288f,
			maxSpeed = 6173.333f,
			minAlignment = -1f
		};
		NativeAccess.Set(component2, "info", info);
		NativeAccess.Set(component2, "mass", 420f);
		NativeAccess.Set(component2, "torque", 3f);
		NativeAccess.Set(component2, "maxTurnRate", 80f);
		NativeAccess.Set(component2, "gLimit", 50f);
		NativeAccess.Set(component2, "foldingFins", new Missile.FoldingFin[0]);
		string[] array = new string[3] { "armorProperties", "warhead", "PIDFactors" };
		foreach (string name in array)
		{
			NativeAccess.Set(component2, name, NativeAccess.CopyManaged(NativeAccess.Get(component2, name)));
		}
		NativeAccess.Set(NativeAccess.Get(component2, "warhead"), "Armed", false);
		NativeAccess.Set(component2, "blastYield", 45f);
		LargeAirburst(component2);
		NativeAccess.Set(component2, "pierceDamage", 120f);
		NativeAccess.Set(component2, "impactFuse", true);
		NativeAccess.Set(component2, "impactFuseDelay", 0f);
		ConfigureMotors(component2, component);
		info.maxSpeed = component2.GetTopSpeed(0f, 10000f);
		ARHSeeker component3 = gameObject.GetComponent<ARHSeeker>();
		NativeAccess.Set(component3, "missile", component2, typeof(MissileSeeker));
		NativeAccess.Set(component3, "loftAmount", 0f);
		NativeAccess.Set(component3, "guidanceDelay", 0.3f);
		NativeAccess.Set(component3, "armDelay", 0.7f);
		NativeAccess.Set(component3, "maxTrackingAngle", 60f);
		NativeAccess.Set(component3, "maxDatalinkAngle", 180f);
		NativeAccess.Set(component3, "minReacquireRange", 300f);
		NativeAccess.Set(component3, "homeOnJam", false);
		NativeAccess.Set(component3, "terminalRange", WardErPolicy.ActiveSeekerRange);
		NativeAccess.Set(component3, "datalinkPositionalError", 0f);
		NativeAccess.Set(component3, "jamTolerance", 0.6f);
		NativeAccess.Set(component3, "selfDestructAtSpeed", 60f);
		RadarParams radarParams = (RadarParams)NativeAccess.CopyManaged(NativeAccess.Get(component3, "radarParameters"));
		radarParams.maxRange = WardErPolicy.RadarRange;
		NativeAccess.Set(component3, "radarParameters", radarParams);
		component3.proximityFuse = true;
		component3.triggerMissileWarning = true;
		LODGroup[] componentsInChildren = gameObject.GetComponentsInChildren<LODGroup>(includeInactive: true);
		for (int num = 0; num < componentsInChildren.Length; num++)
		{
			UnityEngine.Object.DestroyImmediate(componentsInChildren[num]);
		}
		Renderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer obj in componentsInChildren2)
		{
			obj.enabled = false;
			obj.forceRenderingOff = true;
		}
		ParticleSystem[] componentsInChildren3 = gameObject.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		foreach (ParticleSystem obj2 in componentsInChildren3)
		{
			obj2.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = obj2.main;
			main.playOnAwake = false;
		}
		TrailEmitter[] componentsInChildren4 = gameObject.GetComponentsInChildren<TrailEmitter>(includeInactive: true);
		for (int num = 0; num < componentsInChildren4.Length; num++)
		{
			componentsInChildren4[num].enabled = false;
		}
		VLSBooster[] componentsInChildren5 = gameObject.GetComponentsInChildren<VLSBooster>(includeInactive: true);
		for (int num = 0; num < componentsInChildren5.Length; num++)
		{
			UnityEngine.Object.DestroyImmediate(componentsInChildren5[num]);
		}
		Collider[] componentsInChildren6 = gameObject.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int num = 0; num < componentsInChildren6.Length; num++)
		{
			UnityEngine.Object.DestroyImmediate(componentsInChildren6[num]);
		}
		CapsuleCollider capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.direction = 2;
		capsuleCollider.radius = 0.1751041f;
		capsuleCollider.height = 4.8f;
		Rigidbody component4 = gameObject.GetComponent<Rigidbody>();
		component4.mass = 420f;
		component4.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		string folder = Path.Combine(Plugin.AssetFolder, "WardER");
		Material nativePaint = component.GetComponentsInChildren<MeshRenderer>(includeInactive: true).SelectMany((MeshRenderer r) => r.sharedMaterials).First((Material m) => m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit" && m.HasProperty("_BaseMap") && (m.name.StartsWith("Missiles", StringComparison.Ordinal) || m.name.StartsWith("Weapons", StringComparison.Ordinal)));
		GameObject gameObject2 = VisualLoader.LoadFromFolder(folder, "WardER", parent, Plugin.Log, (VisualLoader.MaterialRecord row, List<UnityEngine.Object> owned) => Paint(folder, row, owned, nativePaint));
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		WardErPresentation wardErPresentation = gameObject.AddComponent<WardErPresentation>();
		wardErPresentation.Folded = gameObject2.transform.Find("rsl_mrsam_launch").gameObject;
		wardErPresentation.Extended = gameObject2.transform.Find("rsl_mrsam_flight").gameObject;
		wardErPresentation.Extended.SetActive(value: false);
		gameObject.AddComponent<WardErGuidance>();
		WardErPresentation.Fit(wardErPresentation, component2);
		WardMotor.Configure(component2, wardErPresentation.Nozzle);
		Transform[] componentsInChildren7 = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int num = 0; num < componentsInChildren7.Length; num++)
		{
			componentsInChildren7[num].gameObject.layer = gameObject.layer;
		}
		Plugin.ConfigureIdentities(gameObject, "vks_ward_er");
		UnityEngine.Object.DontDestroyOnLoad(definition);
		UnityEngine.Object.DontDestroyOnLoad(info);
	}

	private static void ConfigureMotors(Missile missile, Missile native)
	{
		Array array = (Array)NativeAccess.Get(missile, "motors");
		Array array2 = Array.CreateInstance(array.GetType().GetElementType(), 3);
		AnimationCurve value = RoundDrag.Scale(CreateDragCurve(native, out var area), BalanceRules.Drag68);
		NativeAccess.Set(missile, "finArea", area);
		NativeAccess.Set(missile, "dragCurve", value);
		for (int i = 0; i < 3; i++)
		{
			object obj = NativeAccess.CopyManaged(array.GetValue(Mathf.Min(i, array.Length - 1)));
			NativeAccess.Set(obj, "thrust", i switch
			{
				0 => WardErPolicy.BoostThrust, 
				2 => WardErPolicy.TerminalThrust, 
				_ => WardErPolicy.SustainThrust, 
			});
			NativeAccess.Set(obj, "burnTime", i switch
			{
				0 => WardErPolicy.BoostSeconds, 
				2 => WardErPolicy.TerminalSeconds, 
				_ => WardErPolicy.SustainSeconds, 
			});
			NativeAccess.Set(obj, "fuelMass", i switch
			{
				0 => WardErPolicy.BoostFuel, 
				2 => WardErPolicy.TerminalFuel, 
				_ => WardErPolicy.SustainFuel, 
			});
			NativeAccess.Set(obj, "topSpeed", 299792450f);
			NativeAccess.Set(obj, "delayTimer", 0f);
			NativeAccess.Set(obj, "activated", false);
			NativeAccess.Set(obj, "burnRate", 0f);
			NativeAccess.Set(obj, "thrustVectoring", 0f);
			NativeAccess.Set(obj, "particleSystems", new ParticleSystem[0]);
			NativeAccess.Set(obj, "lights", new Light[0]);
			array2.SetValue(obj, i);
		}
		NativeAccess.Set(missile, "motors", array2);
	}

	internal static AnimationCurve CreateDragCurve(Missile native, out float area)
	{
		area = Mathf.Max(0.005f, 420f * (float)NativeAccess.Get(native, "finArea") / (float)NativeAccess.Get(native, "mass"));
		float b = native.GetDragCoef(0.01f) * 0.5f * 1.225f * area * 1389f * 1389f * (1f + (float)NativeAccess.Get(native, "supersonicDrag"));
		float num = Mathf.Min(1f, 15450.75f / Mathf.Max(1f, b));
		AnimationCurve animationCurve = (AnimationCurve)NativeAccess.Get(native, "dragCurve");
		Keyframe[] keys = animationCurve.keys;
		for (int i = 0; i < keys.Length; i++)
		{
			keys[i].value *= num;
			keys[i].inTangent *= num;
			keys[i].outTangent *= num;
		}
		return new AnimationCurve(keys)
		{
			preWrapMode = animationCurve.preWrapMode,
			postWrapMode = animationCurve.postWrapMode
		};
	}

	internal static Material Paint(string folder, VisualLoader.MaterialRecord row, List<UnityEngine.Object> owned, Material donor)
	{
		Material material = new Material(donor)
		{
			name = "WardER paint"
		};
		owned.Add(material);
		Texture2D value = Texture(folder, row.diffuse, linear: false, owned);
		Texture2D value2 = Texture(folder, row.normal, linear: true, owned);
		Texture2D value3 = Texture(folder, row.specular, linear: true, owned);
		material.SetColor("_BaseColor", Color.white);
		material.SetColor("_Color", Color.white);
		material.SetTexture("_BaseMap", value);
		material.SetTexture("_MainTex", value);
		material.SetTexture("_BumpMap", value2);
		material.SetTexture("_MetallicGlossMap", value3);
		material.SetTexture("_OcclusionMap", value3);
		material.SetFloat("_BumpScale", 1f);
		material.SetFloat("_Metallic", 0f);
		material.SetFloat("_Smoothness", 1f);
		material.SetFloat("_GlossMapScale", 1f);
		material.SetFloat("_OcclusionStrength", 1f);
		string[] array = new string[5] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" };
		foreach (string name in array)
		{
			material.SetTextureScale(name, Vector2.one);
			material.SetTextureOffset(name, Vector2.zero);
		}
		material.EnableKeyword("_NORMALMAP");
		material.EnableKeyword("_METALLICSPECGLOSSMAP");
		UnityEngine.Object.DontDestroyOnLoad(material);
		return material;
	}

	internal static Texture2D Texture(string folder, string file, bool linear, List<UnityEngine.Object> owned)
	{
		Texture2D texture2D = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear)
		{
			name = Path.GetFileNameWithoutExtension(file),
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Trilinear,
			anisoLevel = 4
		};
		owned.Add(texture2D);
		if (!texture2D.LoadImage(File.ReadAllBytes(Path.Combine(folder, file)), markNonReadable: false))
		{
			throw new InvalidDataException(file);
		}
		texture2D.Compress(highQuality: true);
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: true);
		UnityEngine.Object.DontDestroyOnLoad(texture2D);
		return texture2D;
	}
}
