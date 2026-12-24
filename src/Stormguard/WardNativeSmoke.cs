using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace LocalStormguard;

internal static class WardNativeSmoke
{
	internal static ParticleSystem Clone(string path, Transform parent)
	{
		Transform transform = Encyclopedia.i.missiles.First((MissileDefinition d) => d != null && d.jsonKey == "SAM_Radar1").unitPrefab.transform.Find(path);
		if (transform == null || transform.GetComponent<ParticleSystem>() == null)
		{
			throw new InvalidOperationException("RAM-45 smoke component missing: " + path);
		}
		GameObject gameObject = UnityEngine.Object.Instantiate(transform.gameObject, parent, worldPositionStays: false);
		gameObject.SetActive(value: false);
		for (int num = gameObject.transform.childCount - 1; num >= 0; num--)
		{
			UnityEngine.Object.DestroyImmediate(gameObject.transform.GetChild(num).gameObject);
		}
		SetGlobalParticles setGlobalParticles = gameObject.GetComponent<SetGlobalParticles>();
		if (setGlobalParticles == null)
		{
			setGlobalParticles = gameObject.AddComponent<SetGlobalParticles>();
		}
		NativeAccess.Set(setGlobalParticles, "systems", new List<ParticleSystem> { gameObject.GetComponent<ParticleSystem>() });
		gameObject.name = "Ward-ER RAM45 " + transform.name;
		gameObject.transform.localPosition = Vector3.zero;
		gameObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
		gameObject.transform.localScale = Vector3.one;
		TrailEmitter component = gameObject.GetComponent<TrailEmitter>();
		if (component != null)
		{
			component.enabled = false;
		}
		ParticleSystem component2 = gameObject.GetComponent<ParticleSystem>();
		component2.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
		ParticleSystem.MainModule main = component2.main;
		main.playOnAwake = false;
		main.startDelay = 0f;
		main.simulationSpace = ParticleSystemSimulationSpace.Custom;
		main.customSimulationSpace = Datum.origin;
		ParticleSystem.MinMaxCurve startSize = main.startSize;
		if (startSize.mode == ParticleSystemCurveMode.TwoConstants)
		{
			startSize = new ParticleSystem.MinMaxCurve(startSize.constantMin * 1.2f, startSize.constantMax * 1.2f);
		}
		else
		{
			startSize.curveMultiplier *= 1.2f;
		}
		main.startSize = startSize;
		ParticleSystem.EmissionModule emission = component2.emission;
		emission.rateOverTimeMultiplier *= 1.25f;
		if (path == "smokeParticles/smokeTrail")
		{
			AgeDrift(component2, 12f);
		}
		else if (path == "smokeParticles/smokeParticlesStart")
		{
			AgeDrift(component2, 0.8f);
		}
		ParticleSystemRenderer component3 = component2.GetComponent<ParticleSystemRenderer>();
		if (path == "smokeParticles/smokeParticlesStart") Pala.Visual.SmokeWake.Shade(component3);
		component3.enabled = true;
		component3.forceRenderingOff = false;
		component3.shadowCastingMode = ShadowCastingMode.Off;
		gameObject.SetActive(value: true);
		return component2;
	}

	private static void AgeDrift(ParticleSystem smoke, float strength)
	{
		ParticleSystem.NoiseModule noise = smoke.noise;
		noise.enabled = true;
		noise.separateAxes = false;
		noise.strength = new ParticleSystem.MinMaxCurve(strength, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.06f, 0f), new Keyframe(0.25f, 0.3f), new Keyframe(0.6f, 0.7f), new Keyframe(1f, 1f)));
		noise.frequency = 0.008f;
		noise.scrollSpeed = 0.06f;
		noise.damping = false;
		noise.octaveCount = 2;
		noise.octaveMultiplier = 0.3f;
		noise.octaveScale = 3f;
		noise.quality = ParticleSystemNoiseQuality.Low;
		noise.positionAmount = 1f;
		noise.rotationAmount = 0f;
		noise.sizeAmount = 0f;
		noise.remapEnabled = false;
	}

	// The rack and the round used to throw two fast, independently bouncing
	// cones. Keep their overlapping clouds local while giving them time to fade.
	internal static void GroundWash(ParticleSystem smoke, float velocity, float size, float seconds, float alpha)
	{
		var main=smoke.main;
		main.startSpeed=new ParticleSystem.MinMaxCurve(.58f*velocity,velocity);
		main.startSize=new ParticleSystem.MinMaxCurve(.67f*size,size);
		main.startLifetime=new ParticleSystem.MinMaxCurve(.72f*seconds,seconds);
		main.startColor=new Color(.93f,.94f,.955f,alpha);
		var shape=smoke.shape;
		shape.enabled=true;
		shape.shapeType=ParticleSystemShapeType.Cone;
		shape.angle=16f;
		shape.radius=.2f;
		var inherit=smoke.inheritVelocity;
		inherit.enabled=false;
		var curve=smoke.velocityOverLifetime;
		curve.enabled=true;
		curve.speedModifier=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
			new Keyframe(0,1f,-7,-7),new Keyframe(.13f,.23f,-2,-2),
			new Keyframe(.36f,.05f,-.12f,-.12f),new Keyframe(1f,.018f)));
		var growth=smoke.sizeOverLifetime;
		growth.enabled=true;
		growth.separateAxes=false;
		growth.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
			new Keyframe(0,.39f),new Keyframe(.28f,1),new Keyframe(1,1.65f)));
		var opacity=smoke.colorOverLifetime;
		var g=new Gradient();
		g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
			new[]{new GradientAlphaKey(.32f,0),new GradientAlphaKey(1,.06f),
			new GradientAlphaKey(.42f,.33f),new GradientAlphaKey(.08f,.72f),new GradientAlphaKey(0,1)});
		opacity.enabled=true;
		opacity.color=g;
		GroundCollision(smoke);
		var hit=smoke.collision;
		hit.bounce=0;
		hit.dampen=.76f;
	}

	internal static void GroundCollision(ParticleSystem smoke)
	{
		ParticleSystem.CollisionModule collision = smoke.collision;
		collision.enabled = true;
		collision.type = ParticleSystemCollisionType.World;
		collision.mode = ParticleSystemCollisionMode.Collision3D;
		collision.quality = ParticleSystemCollisionQuality.Medium;
		collision.collidesWith = PhysicsLayers.StaticsMask;
		collision.enableDynamicColliders = false;
		collision.sendCollisionMessages = false;
		collision.bounce = 0.15f;
		collision.dampen = 0.3f;
		collision.lifetimeLoss = 0.05f;
		collision.radiusScale = 0.2f;
		collision.voxelSize = 0.5f;
		collision.minKillSpeed = 0f;
		collision.maxKillSpeed = 10000f;
	}
}
