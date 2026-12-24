namespace LocalStormguard;

internal static class StormguardRangeSelection
{
	internal static bool InRange(StormguardRig rig, Unit target)
	{
		if (rig == null || rig.Vehicle == null || target == null || !WardErPolicy.AboveFloor(target.radarAlt) || rig.Vehicle.NetworkHQ == null || !rig.Vehicle.NetworkHQ.TryGetKnownPosition(target, out var knownPosition))
		{
			return false;
		}
		return (knownPosition - rig.Vehicle.GlobalPosition()).sqrMagnitude <= 2.5E+09f;
	}
}
