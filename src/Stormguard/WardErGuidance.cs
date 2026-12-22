using System;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

internal sealed class WardErGuidance : MonoBehaviour
{
	internal enum TrackMode
	{
		Launch,
		Datalink,
		Radar,
		Memory,
		InertialSearch,
		Lost
	}

    // Unit.startPosition and startRotation are absent in Nuclear Option 0.35.1.
    private GlobalPosition launchOrigin035;
    private Quaternion launchRotation035;
    private Missile missile;

	private ARHSeeker seeker;

	private Unit target;

	private PersistentID designatedTarget;

	private GlobalPosition estimate;

	private readonly WardLink link=new WardLink();
	internal bool LinkLive {get;private set;}
	internal float LastDelivery {get;private set;}
	internal GlobalPosition LastPrediction {get;private set;}

	private GlobalPosition lastRadar;

	private Vector3 estimateVelocity;

	private Vector3 cueVelocity;

	private Vector3 radarVelocity;

	private Vector3 launchVelocity;


	private Vector3 filteredOmega;


	private Vector3 searchCourse;

	private float lastObservation;

	private float lastCueTime;

	private float lastRadarTime;

	private float nextCue;

	private float nextRadar;

	private float lockTime;

	private bool initialized;

	private bool haveEstimate;

	private bool haveCue;

	private bool haveRadar;

	private bool lofting;
	// A one-shot animation envelope for the transition out of the initial
	// climb. The seeker, game turn clamps and reserve motor are unchanged.
	private float arcStart, arcWeight, arcProgress;
	private static readonly AnimationCurve Crest = new AnimationCurve(
		new Keyframe(0f, 12f, -50f, -50f),
		new Keyframe(.10f, 6.2f, -34f, -34f),
		new Keyframe(.27f, 0f, -15f, -15f),
		new Keyframe(.47f, -4f, -22f, -22f),
		new Keyframe(.69f, -11f, -36f, -36f),
		new Keyframe(1f, -25f, -36f, -36f));

	private bool everLocked;

	private bool proxyBound;

	private bool preciseEstimate;

	private bool holdingCourse;
	private float maskedUntil;

	private float lastAssimilationTime;

	private Action<Unit.JamEventArgs> jamHandler;

	private Action<RadarChaff> chaffHandler;

	private static readonly Func<ARHSeeker, float> RadarReturn = AccessTools.MethodDelegate<Func<ARHSeeker, float>>(AccessTools.Method(typeof(ARHSeeker), "GetRadarReturn"));

	private static readonly AccessTools.FieldRef<ARHSeeker, float> Jam = AccessTools.FieldRefAccess<ARHSeeker, float>("jamAccumulation");

	private static readonly AccessTools.FieldRef<ARHSeeker, float> JamTolerance = AccessTools.FieldRefAccess<ARHSeeker, float>("jamTolerance");

	private static readonly AccessTools.FieldRef<ARHSeeker, bool> Jammed = AccessTools.FieldRefAccess<ARHSeeker, bool>("isJammed");

	private static readonly AccessTools.FieldRef<ARHSeeker, bool> Armed = AccessTools.FieldRefAccess<ARHSeeker, bool>("armed");

	private static readonly AccessTools.FieldRef<ARHSeeker, bool> Guiding = AccessTools.FieldRefAccess<ARHSeeker, bool>("guidance");

	private static readonly AccessTools.FieldRef<ARHSeeker, float> NativeRange = AccessTools.FieldRefAccess<ARHSeeker, float>("targetDist");

	private static readonly AccessTools.FieldRef<ARHSeeker, float> NativeReturn = AccessTools.FieldRefAccess<ARHSeeker, float>("returnStrength");

	private static readonly AccessTools.FieldRef<ARHSeeker, bool> Established = AccessTools.FieldRefAccess<ARHSeeker, bool>("radarLockEstablished");

	private static readonly AccessTools.FieldRef<ARHSeeker, float> ActivationRange = AccessTools.FieldRefAccess<ARHSeeker, float>("terminalRange");

	private static readonly AccessTools.FieldRef<ARHSeeker, GlobalPosition> NativePosition = AccessTools.FieldRefAccess<ARHSeeker, GlobalPosition>("knownPos");

	private static readonly AccessTools.FieldRef<ARHSeeker, Vector3> NativeVelocity = AccessTools.FieldRefAccess<ARHSeeker, Vector3>("knownVel");

	private static readonly AccessTools.FieldRef<Missile, float> AirDensity = AccessTools.FieldRefAccess<Missile, float>("airDensity");

	private static readonly AccessTools.FieldRef<MissileSeeker, Unit> NativeTarget = AccessTools.FieldRefAccess<MissileSeeker, Unit>("targetUnit");

	internal TrackMode Mode { get; private set; }

	internal bool Cleared { get; private set; }

	internal float RequestedG { get; private set; }

	internal float TrackAge => Time.timeSinceLevelLoad - lastObservation;

	internal bool Lofting => lofting;

	internal float Range { get; private set; }

	internal bool HasEstimate
	{
		get
		{
			if (initialized && haveEstimate)
			{
				return Mode != TrackMode.Lost;
			}
			return false;
		}
	}

	internal bool HasForwardEstimate
	{
		get
		{
			if (HasEstimate && !holdingCourse)
			{
				return Vector3.Dot(estimate - missile.GlobalPosition(), missile.rb.linearVelocity) > 0f;
			}
			return false;
		}
	}

	internal float TimeToTarget { get; private set; } = float.PositiveInfinity;

	internal float TvcAuthority { get; private set; }

	private void Awake()
	{
		missile = GetComponent<Missile>();
		seeker = GetComponent<ARHSeeker>();
	}

	internal void Initialize(Unit requested)
	{
		if (missile == null)
		{
			Awake();
		}
		target = requested;
		designatedTarget = ((requested != null) ? requested.persistentID : PersistentID.None);
		jamHandler = AccessTools.MethodDelegate<Action<Unit.JamEventArgs>>(AccessTools.Method(typeof(ARHSeeker), "ARHSeeker_OnJam"), seeker);
		chaffHandler = AccessTools.MethodDelegate<Action<RadarChaff>>(AccessTools.Method(typeof(ARHSeeker), "ARHSeeker_OnChaff"), seeker);
		launchOrigin035 = missile.GlobalPosition();
        launchRotation035 = missile.transform.rotation;
        launchVelocity = ((missile.owner != null && missile.owner.rb != null) ? missile.owner.rb.linearVelocity : Vector3.zero);
		link.Clear();
		LinkLive=false;
		LastDelivery=-1;
		estimateVelocity = (cueVelocity = (radarVelocity = (filteredOmega = Vector3.zero)));
		initialized = true;
		Cleared = (haveEstimate = (haveCue = (haveRadar = (everLocked = false))));
		lofting = true;
		arcWeight = arcStart = arcProgress = 0f;
		lockTime = 0f;
		nextCue = (nextRadar = 0f);
		lastObservation = (lastCueTime = (lastRadarTime = -1000f));
		lastAssimilationTime = -1000f;
		maskedUntil = -1000f;
		holdingCourse = (preciseEstimate = false);
		Mode = TrackMode.Launch;
		NativePosition(seeker)=launchOrigin035+missile.transform.forward*10000f;
		NativeVelocity(seeker)=Vector3.zero;
		missile.SetAimpoint(NativePosition(seeker),Vector3.zero);
		missile.SetProxyFuse(null, null);
		proxyBound = false;
		if (CanObserve(Time.timeSinceLevelLoad)) ReadDatalink(Time.timeSinceLevelLoad, initial: true);
	}

	internal void Guide()
	{
		if (!initialized || missile == null || missile.disabled || !missile.LocalSim)
		{
			return;
		}
		float fixedDeltaTime = Time.fixedDeltaTime;
		float timeSinceLevelLoad = Time.timeSinceLevelLoad;
		float timeSinceSpawn = missile.timeSinceSpawn;
		if (timeSinceSpawn >= 120f || Mode == TrackMode.Lost)
		{
			Retire();
			return;
		}
		if ((object)target != null && (target == null || target.disabled ||
		    target.persistentID != designatedTarget ||
		    (missile.NetworkHQ && target.NetworkHQ == missile.NetworkHQ)))
		{
			ReleaseTarget();
		}
		if (!Cleared)
		{
			Vector3 lhs = missile.GlobalPosition() - launchOrigin035 - launchVelocity * timeSinceSpawn;
			Vector3 vector = launchRotation035 * Vector3.forward;
			Cleared = Vector3.Dot(lhs, vector) >= 4.95f;
			if (!Cleared)
			{
				missile.SetAimpoint(missile.GlobalPosition() + vector * 10000f, Vector3.zero);
				return;
			}
			Guiding(seeker) = true;
			missile.DeployFins();
		}
		if (!Armed(seeker) && timeSinceSpawn >= 0.7f)
		{
			Armed(seeker) = true;
			missile.Arm();
			missile.SetTangible(tangible: true);
		}
		if (Armed(seeker) && !proxyBound && target != null)
		{
			var part = target.GetRandomPart();
			missile.SetProxyFuse(part ? part : target.transform, target.rb);
			proxyBound = true;
		}
		Jam(seeker) = Mathf.Clamp01(Jam(seeker) - Mathf.Max(Jam(seeker), 0.2f) * Mathf.Max(JamTolerance(seeker), 0.1f) * fixedDeltaTime);
		Jammed(seeker) = Jam(seeker) > JamTolerance(seeker);
		if (haveEstimate)
		{
			estimate += estimateVelocity * fixedDeltaTime;
		}
		bool visible=CanObserve(timeSinceLevelLoad);
		if (visible) ReadDatalink(timeSinceLevelLoad, initial: false);
		Range = (haveEstimate ? (estimate - missile.GlobalPosition()).magnitude : float.MaxValue);
		NativeRange(seeker) = Range;
		if (visible && timeSinceLevelLoad >= nextRadar && target && target.persistentID==designatedTarget &&
		    (everLocked || !haveEstimate || Range <= ActivationRange(seeker) || timeSinceLevelLoad-lastObservation>2f))
		{
			nextRadar = timeSinceLevelLoad + 0.5f;
			// Bound the native cached signal by the actual aperture, even
			// if the INS estimate lags behind the observed motion.
			var delta=target.GlobalPosition()-missile.GlobalPosition();
			bool inside=delta.sqrMagnitude<=WardErPolicy.RadarRange*WardErPolicy.RadarRange &&
			    Vector3.Dot(delta.normalized,missile.transform.forward)>=.5f && !holdingCourse;
			float num = inside ? RadarReturn(seeker):0f;
			NativeReturn(seeker) = num;
			if (num > seeker.GetRadarParams().minSignal && !Jammed(seeker))
			{
				lockTime += 0.5f;
				if (lockTime >= 0.75f)
				{
					GlobalPosition globalPosition = target.GlobalPosition();
					Vector3 vector3 = ((target.rb != null) ? target.rb.linearVelocity : Vector3.zero);
					Vector3 normalized = (globalPosition - missile.GlobalPosition()).normalized;
					if (haveRadar)
					{
						float num2 = Mathf.Max(0.1f, timeSinceLevelLoad - lastRadarTime);
						if ((globalPosition - (lastRadar + radarVelocity * num2)).magnitude > 5000f + 300f * num2 || Mathf.Abs(Vector3.Dot(vector3 - radarVelocity, normalized)) > 300f)
						{
							lockTime = 0f;
							haveRadar = false;
						}
						else
						{
							radarVelocity = Vector3.Lerp(radarVelocity, vector3, 0.8f);
						}
					}
					else
					{
						radarVelocity = vector3;
					}
					if (lockTime >= 0.75f)
					{
						lastRadar = globalPosition;
						lastRadarTime = timeSinceLevelLoad;
						haveRadar = true;
						Accept(globalPosition, radarVelocity, timeSinceLevelLoad, precision: true);
						everLocked = true;
						Mode = TrackMode.Radar;
						Established(seeker) = true;
						missile.NetworkseekerMode = Missile.SeekerMode.activeLock;
						missile.SetTarget(target);
					}
				}
			}
			else
			{
				lockTime = 0f;
				haveRadar = false;
				Established(seeker) = false;
			}
			if (!haveRadar)
			{
				Established(seeker) = false;
				missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
			}
		}
		if (haveRadar && timeSinceLevelLoad - lastRadarTime <= 0.75f)
		{
			Mode = TrackMode.Radar;
		}
		else if (everLocked && timeSinceLevelLoad - lastRadarTime <= 1f)
		{
			Mode = TrackMode.Memory;
		}
		else if (LinkLive && haveCue && timeSinceLevelLoad - lastCueTime < 4f)
		{
			Mode = TrackMode.Datalink;
		}
		else
		{
			Mode = ((haveEstimate && timeSinceLevelLoad - lastObservation <= 1f) ? TrackMode.Memory : TrackMode.InertialSearch);
		}
		if (!haveRadar && (everLocked || Range <= ActivationRange(seeker) || !haveEstimate))
		{
			missile.NetworkseekerMode = Missile.SeekerMode.activeSearch;
		}
		if (!haveEstimate)
		{
			TimeToTarget = float.PositiveInfinity;
			RequestedG = 0f;
			missile.SetAimpoint(missile.GlobalPosition() + missile.transform.forward * 10000f, Vector3.zero);
			UpdateAuthority(fixedDeltaTime, timeSinceSpawn);
		}
		else
		{
			NativePosition(seeker) = estimate;
			NativeVelocity(seeker) = estimateVelocity;
			Steer(fixedDeltaTime, timeSinceSpawn);
			UpdateAuthority(fixedDeltaTime, timeSinceSpawn);
		}
	}

	private bool CanObserve(float now)
	{
		if (target && !target.disabled && target.persistentID==designatedTarget && !holdingCourse &&
			WardErPolicy.AboveFloor(target.radarAlt, (target.GlobalPosition()-launchOrigin035).magnitude))
			return true;
		// Coast on the previous estimate. Ignore queued fixes and require
		// a fresh observation after the same target comes back above cover.
		maskedUntil=now;
		if (LinkLive || haveCue) link.Clear();
		LinkLive=haveCue=false;
		if (haveRadar || lockTime>0f)
		{
			lockTime=0f;
			haveRadar=false;
			Established(seeker)=false;
			NativeReturn(seeker)=0f;
		}
		return false;
	}

	private void ReadDatalink(float now, bool initial)
	{
		FactionHQ networkHQ = missile.NetworkHQ;
		if (!networkHQ || designatedTarget.NotValid || !target || target.disabled ||
			target.persistentID!=designatedTarget || target.NetworkHQ==networkHQ)
		{
			LinkLive=false;link.Clear();return;
		}
		if(initial || now>=nextCue)
		{
			nextCue=now+.1f;
			LinkLive=WardLink.Connected(missile);
			if(!LinkLive){link.Clear();return;}
			if(networkHQ.trackingDatabase.TryGetValue(designatedTarget,out var value) &&
			   value!=null && value.Observed() && value.lastSpottedTime>maskedUntil &&
			   value.TryGetUnit(out var current) && current==target)
			{
				link.Queue(now,value.lastSpottedTime,value.lastKnownPosition);
			}
		}
		if(!LinkLive || !link.Receive(now,out var fix) || !WardErPolicy.FreshCue(now,fix.time,lastCueTime))return;
		lastCueTime=fix.time;
		haveCue=true;
		if((!haveRadar || now-lastRadarTime>.75f) && WardErPolicy.CanAssimilateCue(now, lastCueTime, lastObservation, everLocked, lastRadarTime))
		{
			cueVelocity=fix.moving?fix.velocity:estimateVelocity;
			LastDelivery=now;
			LastPrediction=fix.position+cueVelocity*(now-fix.time);
			Accept(LastPrediction,cueVelocity,lastCueTime,precision:false);
			Mode = TrackMode.Datalink;
			if (!everLocked)
			{
				missile.NetworkseekerMode = Missile.SeekerMode.passive;
			}
		}
	}

	private void Accept(GlobalPosition observation, Vector3 velocity, float now, bool precision)
	{
		float timeSinceLevelLoad = Time.timeSinceLevelLoad;
		if (!precision && haveEstimate && now <= lastObservation)
		{
			return;
		}
		if (!haveEstimate)
		{
			estimate = observation;
			estimateVelocity = velocity;
			filteredOmega = Vector3.zero;
		}
		else
		{
			Vector3 vector = observation - estimate;
			float num = Mathf.Max(0.1f, timeSinceLevelLoad - lastAssimilationTime);
			float num2 = ((!precision && everLocked) ? 0.2f : 0.8f);
			estimate += vector * num2;
			estimateVelocity = Vector3.Lerp(estimateVelocity, velocity, num2);
			if (precision && preciseEstimate)
			{
				estimateVelocity += vector * (0.05f / num);
			}
			if (precision != preciseEstimate)
			{
				filteredOmega = Vector3.zero;
			}
		}
		preciseEstimate = precision;
		lastObservation = now;
		lastAssimilationTime = timeSinceLevelLoad;
		haveEstimate = true;
	}

	private void Steer(float dt, float age)
	{
		Vector3 vector = estimate - missile.GlobalPosition();
		float magnitude = vector.magnitude;
		float num = Mathf.Max(missile.speed, 1f);
		Vector3 vector2 = ((missile.rb.linearVelocity.sqrMagnitude > 25f) ? missile.rb.linearVelocity.normalized : missile.transform.forward);
		if (WardErPolicy.HoldTerminalCourse(!lofting && everLocked, Vector3.Dot(vector, vector2)))
		{
			if (!holdingCourse)
			{
				searchCourse = vector2;
			}
			holdingCourse = true;
			RequestedG = 0f;
			TimeToTarget = float.PositiveInfinity;
			filteredOmega = Vector3.zero;
			missile.SetAimpoint(missile.GlobalPosition() + searchCourse * 10000f, estimateVelocity);
			return;
		}
		holdingCourse = false;
		if (magnitude < 0.01f)
		{
			RequestedG = 0f;
			TimeToTarget = float.PositiveInfinity;
			return;
		}
		Vector3 rhs = vector / magnitude;
		Vector3 vector3 = estimateVelocity - missile.rb.linearVelocity;
		Vector3 b = Vector3.Cross(vector, vector3) / Mathf.Max(magnitude * magnitude, 1f);
		filteredOmega = Vector3.Lerp(filteredOmega, b, 1f - Mathf.Exp((0f - dt) / 0.08f));
		float num2 = 0f - Vector3.Dot(vector3, rhs);
		float num3 = Mathf.Max(1f, num2);
		float num4 = magnitude / num3;
		TimeToTarget = WardErPolicy.TimeToTarget(magnitude, num2, Vector3.Dot(vector, missile.rb.linearVelocity) > 0f);
		float num5 = WardErPolicy.PnGain(num4);
		float num6 = Mathf.InverseLerp(0.3f, 0.31f, age);
		Vector3 vector4 = 6f * num5 * num6 * Vector3.Cross(filteredOmega, -vector3);
		float num7 = Mathf.Asin(Mathf.Clamp(rhs.y, -1f, 1f)) * 57.29578f;
		if (lofting && (num7 < -5f || filteredOmega.magnitude * 57.29578f > 1.35f || num4 < 6f || missile.GlobalPosition().y > 18000f))
		{
			lofting = false;
			if (num7 < -4f && num4 > 15f && Mode != TrackMode.InertialSearch)
			{
				arcStart = magnitude;
				arcWeight = Mathf.InverseLerp(25000f, 48000f, arcStart);
			}
		}
		if (lofting)
		{
			float num8 = Mathf.Asin(Mathf.Clamp(vector2.y, -1f, 1f)) * 57.29578f;
			float num9 = Mathf.Max(40f, num7);
			Vector3 normalized = Vector3.ProjectOnPlane(Vector3.up, vector2).normalized;
			vector4 = Vector3.ProjectOnPlane(vector4, normalized) + normalized * ((num9 - num8) * 4f + 9.81f);
		}
		Vector3 normalized2 = (vector + estimateVelocity * Mathf.Min(num4, 10f)).normalized;
		if (lofting)
		{
			float num10 = WardErPolicy.HeadingError(vector2.x, vector2.z, normalized2.x, normalized2.z);
			Vector3 normalized3 = Vector3.Cross(Vector3.up, vector2).normalized;
			vector4 += normalized3 * (Mathf.Sign(num10) * WardErPolicy.CourseCaptureAcceleration(num10));
		}
		else
		{
			float errorDegrees = Vector3.Angle(vector2, normalized2);
			vector4 += Vector3.ProjectOnPlane(normalized2, vector2).normalized * WardErPolicy.CourseCaptureAcceleration(errorDegrees);
		}
		vector4 = Vector3.ProjectOnPlane(vector4, vector2);
		if (arcWeight > 0f)
		{
			// Progress may advance only once. A missing cue, a receding
			// estimate or the end of the animation hands control back.
			arcProgress = Mathf.Max(arcProgress, 1f - magnitude / arcStart);
			if (num2 <= 0f || num4 < 5f || arcProgress >= .87f || Mode == TrackMode.InertialSearch)
				arcWeight = 0f;
			else
			{
				float mix = arcWeight * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.87f,.66f,arcProgress));
				float pitch = Mathf.Asin(Mathf.Clamp(vector2.y, -1f, 1f)) * Mathf.Rad2Deg;
				Vector3 up = Vector3.ProjectOnPlane(Vector3.up, vector2).normalized;
				float visual = (Crest.Evaluate(arcProgress) - pitch) * 15f + 9.81f;
				vector4 += up * (visual - Vector3.Dot(vector4, up)) * mix;
			}
		}
		vector4 = Vector3.ClampMagnitude(vector4, 490.50003f);
		RequestedG = vector4.magnitude / 9.81f;
		Vector3 normalized4 = (vector2 * num + vector4 * 0.45f).normalized;
		missile.SetAimpoint(missile.GlobalPosition() + normalized4 * Mathf.Max(magnitude, 100f), estimateVelocity);
	}

	private void UpdateAuthority(float dt, float age)
	{
		float num = Mathf.Abs(missile.GetLiftCoeff(MathF.PI / 30f));
		float availableFinG = 0.5f * AirDensity(missile) * missile.speed * missile.speed * missile.GetFinArea() * num / Mathf.Max(1f, missile.rb.mass * 9.81f);
		float num2 = WardErPolicy.TvcAuthority(age, missile.speed, RequestedG, availableFinG, TimeToTarget, missile.EngineOn());
		TvcAuthority = (missile.EngineOn() ? Mathf.MoveTowards(TvcAuthority, num2, dt * 2f) : 0f);
		missile.SetTorque(Mathf.Lerp(0.9f, 3f, TvcAuthority), 1f);
	}

	internal void SlowChecks()
	{
		if (initialized && !(missile == null) && !missile.disabled && missile.LocalSim && WardErPolicy.ShouldRetire(missile.timeSinceSpawn, missile.speed, missile.EngineOn()) && (!(missile.timeSinceSpawn < 120f) || !missile.TryGetComponent<WardMotor>(out var component) || !component.ProtectPendingReserve()))
		{
			Retire();
			missile.Detonate(missile.rb.linearVelocity, hitArmor: false, hitTerrain: false);
		}
	}

	private void ReleaseTarget()
	{
		if ((object)target != null && chaffHandler != null)
		{
			target.onAddRadarChaff -= chaffHandler;
		}
		target = null;
		NativeTarget(seeker) = null;
		haveRadar = false;
		lockTime = 0f;
		Established(seeker) = false;
		missile.SetProxyFuse(null, null);
		proxyBound = false;
		missile.SetTarget(null);
	}

	private void OnDisable()
	{
		Cleanup();
	}

	private void OnDestroy()
	{
		Cleanup();
	}

	private void Cleanup()
	{
		if (missile != null && jamHandler != null)
		{
			missile.onJam -= jamHandler;
		}
		if ((object)target != null && chaffHandler != null)
		{
			target.onAddRadarChaff -= chaffHandler;
		}
		target = null;
		initialized = false;
	}

	private void Retire()
	{
		Mode = TrackMode.Lost;
		TimeToTarget = float.PositiveInfinity;
		ReleaseTarget();
	}
}
