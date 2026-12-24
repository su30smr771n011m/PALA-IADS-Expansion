using System;

namespace LocalStormguard;

internal static class WardErPolicy
{
	internal const float Floor = 10f;
	internal const float FullRange = 50000f;
	internal static bool AboveFloor(float agl) => agl >= Floor;
	internal static float LinkError(float agl, bool warningOnly) =>
		warningOnly ? 500f : 150f * Clamp((100f - agl) / (100f - Floor));

	// Ejection and a first fix off the tail are not terminal crossings.
	internal static bool Passed(bool clear, ref bool established, float forward)
	{
		if (!clear) return false;
		if (established && forward <= 0f) return true;
		if (forward > .5f) established = true;
		return false;
	}

	internal sealed class ReserveGate
	{
		internal bool Queued { get; private set; }

		internal void Observe(bool haveEstimate, float seconds)
		{
			Queued |= QualifiesForReserve(haveEstimate, seconds);
		}

		internal void ObserveEnergy(bool mainStagesComplete, bool forwardEstimate, float speed, float peakMainSpeed)
		{
			Queued |= NeedsEnergy(mainStagesComplete, forwardEstimate, speed, peakMainSpeed);
		}

		internal bool CanIgnite(bool mainStagesComplete)
		{
			if (mainStagesComplete)
			{
				return Queued;
			}
			return false;
		}
	}

	internal const float Mass = 420f;

	internal const float Gravity = 9.81f;

	internal const float MaximumRange = 50000f;

	internal const float ActiveSeekerRange = 15000f;

	internal const float RadarRange = 15000f;

	internal const float NativeProportionalLimit = 1f;

	internal const float MaximumTurnRate = 80f;

	internal const float TubeClearanceTravel = 4.95f;

	internal const float ReenergizeSpeedFraction = 0.75f;

	internal const float SelfDestructSpeed = 60f;

	internal const float MinimumReenergizeSpeed = 300f;

	// Original RAM-68 settings, before the release balance pass.
	// Retained here verbatim for comparison and restoration.
	// internal const float BoostSeconds = 3f;
	// internal const float SustainSeconds = 12f;
	// internal const float TerminalSeconds = 4f;
	// internal const float ReserveFraction = 0.1f;
	// internal const float FuelFraction = 0.7f;
	// internal const float Fuel = 294f;
	// internal const float DryMass = 126f;
	// internal const float TotalImpulse = 620090.1f;
	// internal const float TerminalFuel = 29.4f;
	// internal const float BoostFuel = 159.80792f;
	// internal const float SustainFuel = 104.79208f;
	// internal const float BoostThrust = 112352.97f;
	// internal const float SustainThrust = 18418.52f;
	// internal const float TerminalThrust = 15502.253f;

	internal const float MotorCheckSeconds = 0.2f;
	internal const float SeekerMemorySeconds = 1f;
	internal const float GuidanceLifeSeconds = 120f;
	internal const float OriginalBoostThrust = 125666.1f;
	internal const float OriginalSustainThrust = 20601f;

	// First 50% pass, kept here for comparison.
	// BoostSeconds = 3f; BoostFuel = 159.80792f;
	// TerminalFuel = (Fuel - BoostFuel) / 5f;
	// Release balance. Move the third second of boost into the 12 s sustain.
	// The final pulse keeps the same allocation as the first 50% pass.
	private const float FullBoostFuel = 159.80792f;
	private const float FullBoostSeconds = 3f;
	internal const float BoostSeconds = 2f;
	internal const float SustainSeconds = 12f;
	internal const float TerminalSeconds = 4f;
	internal const float FuelFraction = 0.5f;
	internal const float Fuel = Mass * FuelFraction;
	internal const float DryMass = Mass - Fuel;
	internal const float BoostFuel = FullBoostFuel * (BoostSeconds / FullBoostSeconds);
	internal const float BoostThrust = 112352.97f;
	internal const float TerminalFuel = (Fuel - FullBoostFuel) / 5f;
	internal const float SustainFuel = Fuel - BoostFuel - TerminalFuel;
	internal const float ReserveFraction = TerminalFuel / Fuel;
	private const float ImpulsePerFuel = BoostThrust * FullBoostSeconds / FullBoostFuel;
	internal const float SustainThrust = SustainFuel * ImpulsePerFuel / SustainSeconds;
	internal const float TerminalThrust = TerminalFuel * ImpulsePerFuel / TerminalSeconds;
	internal const float TotalImpulse = BoostThrust * BoostSeconds
		+ SustainThrust * SustainSeconds + TerminalThrust * TerminalSeconds;

	internal static float TimeToTarget(float distance, float closingSpeed, bool forward)
	{
		if (!forward || !(distance >= 0f) || !(closingSpeed > 1f) || float.IsInfinity(distance))
		{
			return float.PositiveInfinity;
		}
		return distance / closingSpeed;
	}

	internal static bool QualifiesForReserve(bool haveEstimate, float timeToTarget)
	{
		if (haveEstimate && timeToTarget >= 0f)
		{
			return timeToTarget <= TerminalSeconds;
		}
		return false;
	}

	internal static bool FreshCue(float now, float observedAt, float previousObservation)
	{
		if (observedAt > previousObservation && observedAt <= now)
		{
			return now - observedAt < 4f;
		}
		return false;
	}

	internal static bool ShouldRetire(float age, float speed, bool burning)
	{
		if (!(age >= 120f))
		{
			if (age > 2f && !burning)
			{
				return speed < 60f;
			}
			return false;
		}
		return true;
	}

	internal static bool CanAssimilateCue(float now, float cueTime, float previousObservation, bool everLocked, float lastRadarTime)
	{
		if (cueTime > previousObservation && now - cueTime < 4f)
		{
			if (everLocked)
			{
				return now - lastRadarTime > 1f;
			}
			return true;
		}
		return false;
	}

	internal static bool NeedsEnergy(bool mainStagesComplete, bool forwardEstimate, float speed, float peakMainSpeed)
	{
		if ((mainStagesComplete & forwardEstimate) && speed >= 0f)
		{
			return speed < Math.Max(300f, peakMainSpeed * 0.75f);
		}
		return false;
	}

	internal static float PnGain(float seconds)
	{
		if (seconds <= 10f)
		{
			return 1f;
		}
		if (seconds <= 25f)
		{
			return 1f - 0.2f * (seconds - 10f) / 15f;
		}
		return 0.8f - 0.3f * Clamp((seconds - 25f) / 25f);
	}

	internal static float HeadingError(float forwardX, float forwardZ, float targetX, float targetZ)
	{
		if (forwardX * forwardX + forwardZ * forwardZ < 1E-06f || targetX * targetX + targetZ * targetZ < 1E-06f)
		{
			return 0f;
		}
		return (float)(Math.Atan2(forwardZ * targetX - forwardX * targetZ, forwardX * targetX + forwardZ * targetZ) * 180.0 / Math.PI);
	}

	internal static float CourseCaptureAcceleration(float errorDegrees)
	{
		float num = Math.Abs(errorDegrees);
		if (!(num > 12f))
		{
			return 0f;
		}
		return Math.Min(245.25002f, num * 3f);
	}

	internal static float TvcAuthority(float age, float speed, float requestedG, float availableFinG, float timeToTarget, bool burning)
	{
		if (!burning)
		{
			return 0f;
		}
		float val = Clamp((3f - age) / 2f) * Clamp((300f - speed) / 250f);
		float num = Smooth(Clamp((12f - timeToTarget) / 8f));
		float num2 = Clamp((requestedG - 2f) / 18f);
		float num3 = Clamp((requestedG - availableFinG) / Math.Max(1f, requestedG));
		return Clamp(Math.Max(val, num * num2 * (0.25f + 0.75f * num3)));
	}

	internal static float Clamp(float value)
	{
		return Math.Max(0f, Math.Min(1f, value));
	}

	private static float Smooth(float value)
	{
		return value * value * (3f - 2f * value);
	}
}
