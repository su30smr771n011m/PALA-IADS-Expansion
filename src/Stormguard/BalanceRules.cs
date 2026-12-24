using System;

namespace LocalStormguard;

// Nuclear Option 0.35.3 uses scale / distance * RCS^0.25 before clutter and ECM.
// The search bound and a single return's sensitivity are intentionally distinct.
internal static class BalanceRules
{
    internal const float Stormguard = 42500f, Turntable = 115000f;
    internal const float WatchLimit = 240000f, ScanSeconds = 4f, Clutter = 2.5f;
    internal const float StormInterval = 4f;
    internal const float Drag57 = 2f, Drag68 = 1.75f, Drag97 = 1.5f;

    internal static float StormScale(float size) =>
        size > 0f && size < 1f ? Stormguard * (float)Math.Pow(size, -.07) : Stormguard;

    internal static float WatchScale(float size) => size > 0f && !float.IsInfinity(size)
        ? (float)(60000.0 * Math.Pow(size / .1, .12) * Math.Pow(size, -.25)) : 0f;

    internal static bool InPanel(float right, float forward) =>
        forward >= 0f && Math.Abs(right) <= 1.73205081f * forward;

    // Keep the launcher's reservation until the next scan is due. Only an
    // actual update waiting in the one-second pipe extends that window.
    internal static bool WatchReservation(float age,bool queued) =>
        age>=0f && age<ScanSeconds+.15f+(queued?1f:0f);

    internal static bool Full(bool aircraft, int assigned) => aircraft && assigned >= 2;
}
