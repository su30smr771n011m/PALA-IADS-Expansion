using System;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

internal sealed class WardMotor : MonoBehaviour
{
	public TrailEmitter[] StageTrails;

	public ParticleSystem[] StageSmoke;

	public float[] SmokeBaseSizes;

	public ParticleSystem MotorSmoke;

	public ParticleSystem DepartureSmoke;

	private bool departureStarted;

	private bool departureFinished;

    // Unit.startPosition and startRotation are absent in Nuclear Option 0.35.1.
    private GlobalPosition launchOrigin035;
    private Quaternion launchRotation035;
    private Missile missile;

	private WardErGuidance guidance;

	private Array motors;

	private float nextCheck;

	private float nextBroadcast;

	private float remoteElapsed = -1f;

	private float remoteReceivedAt;

	private float peakMainSpeed;

	private bool remoteApplied;

	private readonly WardErPolicy.ReserveGate reserve = new WardErPolicy.ReserveGate();

	private static readonly AccessTools.FieldRef<Missile, int> Stage = AccessTools.FieldRefAccess<Missile, int>("motorStage");

	private static readonly AccessTools.FieldRef<Missile, float> CurrentThrust = AccessTools.FieldRefAccess<Missile, float>("engineCurrentThrust");

	private static readonly AccessTools.FieldRef<Missile, float> Visibility = AccessTools.FieldRefAccess<Missile, float>("visibility");

	internal float TerminalIgnitionAge { get; private set; } = -1f;

	internal bool Queued => reserve.Queued;

	internal static void Configure(Missile missile, Transform exhaust)
	{
		Array array = (Array)NativeAccess.Get(missile, "motors");
		WardMotor wardMotor = missile.gameObject.AddComponent<WardMotor>();
		wardMotor.StageTrails = new TrailEmitter[3];
		wardMotor.StageSmoke = new ParticleSystem[3];
		wardMotor.SmokeBaseSizes = new float[3];
		Transform transform = new GameObject("Ward-ER effects").transform;
		transform.SetParent(missile.transform, worldPositionStays: false);
		Transform transform2 = (Transform)NativeAccess.Get(missile, "effectsTransform");
		if (transform2 != null && transform2 != missile.transform)
		{
			transform2.SetParent(transform, worldPositionStays: true);
		}
		NativeAccess.Set(missile, "effectsTransform", transform);
		wardMotor.MotorSmoke = WardNativeSmoke.Clone("smokeParticles", transform);
		wardMotor.MotorSmoke.transform.position = exhaust.position;
		ParticleSystem.MainModule main = wardMotor.MotorSmoke.main;
		main.loop = true;
		main.maxParticles = 360;
		main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.85f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 32f);
		ParticleSystem.EmissionModule emission = wardMotor.MotorSmoke.emission;
		// The distance ribbon now owns the fast plume. Keep only the
		// separate vent on the mount for the ground wash.
		emission.enabled = false;
		ParticleSystem.InheritVelocityModule inheritVelocity = wardMotor.MotorSmoke.inheritVelocity;
		inheritVelocity.curveMultiplier = 0.15f;
		wardMotor.DepartureSmoke = WardNativeSmoke.Clone("smokeParticles", transform);
		wardMotor.DepartureSmoke.transform.position = exhaust.position;
		ParticleSystem.MainModule main2 = wardMotor.DepartureSmoke.main;
		main2.loop = true;
		main2.maxParticles = 240;
		WardNativeSmoke.GroundWash(wardMotor.DepartureSmoke,28f,4.9f,3.1f,.21f);
		ParticleSystem.EmissionModule emission2 = wardMotor.DepartureSmoke.emission;
		emission2.rateOverTime = 96f;
		for (int i = 0; i < 3; i++)
		{
			object value = array.GetValue(i);
			ParticleSystem particleSystem = WardNativeSmoke.Clone("smokeParticles/smokeTrail", transform);
			particleSystem.transform.position = exhaust.position;
			TrailEmitter component = particleSystem.GetComponent<TrailEmitter>();
			ParticleSystemRenderer component2 = particleSystem.GetComponent<ParticleSystemRenderer>();
			if (component == null || !particleSystem.trails.enabled || particleSystem.trails.mode != ParticleSystemTrailMode.Ribbon || component2.sharedMaterials.Length < 2)
			{
				throw new InvalidOperationException("RAM-45 ribbon/material contract changed.");
			}
			component.enabled = false;
			component.rb = missile.GetComponent<Rigidbody>();
			NativeAccess.Set(component, "trailSystem", particleSystem);
			NativeAccess.Set(component, "emitTransform", exhaust);
			NativeAccess.Set(component, "emitDelay", 0f);
			NativeAccess.Set(component, "emitCounter", 1f);
			NativeAccess.Set(component, "segmentLength", 8f);
			NativeAccess.Set(component, "opacityVariation", 0.5f);
			ParticleSystem.MainModule main3 = particleSystem.main;
			// All three stages can write to the same ribbon. Allow 18 s
			// at 120 fixed updates/s, plus the stage hand-off frames.
			main3.maxParticles = 2304;
			NativeAccess.Set(component, "emitLifetime", (float)NativeAccess.Get(value, "burnTime") + 0.1f);
			RoundPlumes.Trail(component,0f,0f,5f,2304,heavy:true);
			if(i==0)particleSystem.GetComponent<RibbonClock>().launchRound=missile;
			NativeAccess.Set(value, "trailEmitters", new TrailEmitter[1] { component });
			NativeAccess.Set(value, "particleSystems", new ParticleSystem[2] { wardMotor.MotorSmoke, particleSystem });
			wardMotor.StageTrails[i] = component;
			wardMotor.StageSmoke[i] = particleSystem;
			wardMotor.SmokeBaseSizes[i] = particleSystem.main.startSizeMultiplier;
		}
	}

	private void Awake()
	{
		missile = GetComponent<Missile>();
		guidance = GetComponent<WardErGuidance>();
		motors = (Array)NativeAccess.Get(missile, "motors");
	}

	internal bool BeforeThrust()
	{
		// Remote objects also receive a first game motor frame before motion.
        if(!departureStarted && !departureFinished)
        {
            launchOrigin035 = missile.GlobalPosition();
        launchRotation035 = missile.transform.rotation;
        }
        if (!departureFinished && DepartureSmoke != null)
		{
			Vector3 vector = ((missile.owner != null && missile.owner.rb != null) ? missile.owner.rb.linearVelocity : Vector3.zero);
			if (Vector3.Dot(missile.GlobalPosition() - launchOrigin035 - vector * missile.timeSinceSpawn, launchRotation035 * Vector3.forward) > 7.95f || missile.timeSinceSpawn > 1f)
			{
				departureFinished = true;
				DepartureSmoke.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
			}
			else if (!departureStarted)
			{
				departureStarted = true;
				DepartureSmoke.Play(withChildren: false);
				DepartureSmoke.Emit(12);
			}
		}
		int num = Stage(missile);
		if (missile.LocalSim && num < 2)
		{
			peakMainSpeed = Mathf.Max(peakMainSpeed, missile.speed);
		}
		while (Stage(missile) < motors.Length && (float)NativeAccess.Get(motors.GetValue(Stage(missile)), "fuelMass") <= 0f)
		{
			StageTrails[Stage(missile)].StopTrail();
			Stage(missile)++;
		}
		int num2 = Stage(missile);
		if (missile.LocalSim && (Time.time >= nextCheck || (num2 == 2 && num < 2)))
		{
			nextCheck = Time.time + 0.2f;
			if (guidance != null)
			{
				reserve.Observe(guidance.HasEstimate, guidance.TimeToTarget);
				reserve.ObserveEnergy(num2 == 2, guidance.HasForwardEstimate, missile.speed, peakMainSpeed);
			}
		}
		if (num2 == 2)
		{
			if (!missile.LocalSim && remoteElapsed >= 0f && !remoteApplied)
			{
				remoteApplied = true;
				float num3 = Mathf.Clamp(remoteElapsed + Time.unscaledTime - remoteReceivedAt, 0f, WardErPolicy.TerminalSeconds);
				missile.rb.mass -= WardErPolicy.TerminalFuel * num3 / WardErPolicy.TerminalSeconds;
				NativeAccess.Set(motors.GetValue(2), "fuelMass", WardErPolicy.TerminalFuel * (1f - num3 / WardErPolicy.TerminalSeconds));
				NativeAccess.Set(motors.GetValue(2), "burnTime", Mathf.Max(0.001f, WardErPolicy.TerminalSeconds - num3));
				if (num3 >= WardErPolicy.TerminalSeconds)
				{
					num2 = (Stage(missile) = 3);
				}
				else
				{
					TerminalIgnitionAge = missile.timeSinceSpawn - num3;
				}
			}
			if (num2 == 2 && !reserve.CanIgnite(mainStagesComplete: true))
			{
				Coast();
				return false;
			}
			if (num2 == 2 && TerminalIgnitionAge < 0f)
			{
				TerminalIgnitionAge = missile.timeSinceSpawn;
			}
		}
		if (missile.LocalSim && TerminalIgnitionAge >= 0f && Time.unscaledTime >= nextBroadcast)
		{
			nextBroadcast = Time.unscaledTime + 0.2f;
			WardMotorNetwork.Send(missile, TerminalIgnitionAge);
		}
		if (num2 >= motors.Length)
		{
			Coast();
			return true;
		}
		if (num2 == num + 1)
		{
			StageSmoke[num2] = StageSmoke[num];
			SmokeBaseSizes[num2] = SmokeBaseSizes[num];
			ParticleSystem.MainModule main = StageSmoke[num2].main;
			main.startSizeMultiplier = SmokeBaseSizes[num2];
			NativeAccess.Set(StageTrails[num2], "trailSystem", StageSmoke[num2]);
			((ParticleSystem[])NativeAccess.Get(motors.GetValue(num2), "particleSystems"))[^1] = StageSmoke[num2];
		}
		return true;
	}

	private void Coast()
	{
		CurrentThrust(missile) = 0f;
		Visibility(missile) = missile.definition.visibleRange;
		if (MotorSmoke != null && MotorSmoke.isEmitting)
		{
			MotorSmoke.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
		}
	}

	internal bool ProtectPendingReserve()
	{
		if (!missile.LocalSim || guidance == null || Stage(missile) > 2 || (float)NativeAccess.Get(motors.GetValue(2), "fuelMass") <= 0f)
		{
			return false;
		}
		for (int i = 0; i < 2; i++)
		{
			if ((float)NativeAccess.Get(motors.GetValue(i), "fuelMass") > 0f)
			{
				return false;
			}
		}
		reserve.ObserveEnergy(mainStagesComplete: true, guidance.HasForwardEstimate, missile.speed, peakMainSpeed);
		return reserve.CanIgnite(mainStagesComplete: true);
	}

	internal void ReceiveIgnition(float elapsed)
	{
		if (!missile.LocalSim && !remoteApplied)
		{
			reserve.Observe(haveEstimate: true, 0f);
			remoteElapsed = Mathf.Max(0f, elapsed);
			remoteReceivedAt = Time.unscaledTime;
		}
	}

	private void OnDisable()
	{
		if (StageTrails != null)
		{
			TrailEmitter[] stageTrails = StageTrails;
			foreach (TrailEmitter trailEmitter in stageTrails)
			{
				if (trailEmitter != null)
				{
					trailEmitter.StopTrail();
				}
			}
		}
		if (MotorSmoke != null)
		{
			MotorSmoke.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
		}
		if (DepartureSmoke != null)
		{
			DepartureSmoke.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
		}
	}
}
