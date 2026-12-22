using System;

namespace LocalStormguard;

// Balance curve in Nuclear Option intensity units. Reference aspect is broadside.
// Kept independent of Unity so threshold, continuity and weather can be reproduced.
internal static class ThermalResponse
{
    internal const float SearchRadius = 17000f;

    internal static float Reach(float heat, float dryLimit)
    {
        if (!(heat > 0f) || !(dryLimit > 0f)) return 0f;
        float dry = Math.Min(heat,dryLimit);
        float reach = dry <= 2.5f ? 3200f * dry :
                      dry <= 4f ? 8000f + (dry - 2.5f) * (1000f/1.5f) :
                                 9000f + (dry - 4f) * (1000f/1.8f);
        // Only excess from a nozzle with a known dry limit receives the
        // burner boost. Multiple dry engines cannot impersonate an afterburner.
        return reach + (heat - dry) * 5000f;
    }

    internal static float Range(float heatReach, float visual, float aspect, float weather,
                                float cloudBase, float observerY, float aircraftY)
    {
        float ir = heatReach * (1f + .14f * aspect);
        // At close range the same head can still see an unpowered airframe.
        float range = Math.Min(SearchRadius, Math.Max(ir, Math.Min(7000f, visual * 2f)));
        if (!(weather > .5f)) return range;
        // Synchronized mission conditions, independent of camera and cloud
        // rendering preferences. Approximate a layer, not individual clouds.
        float low = Math.Min(observerY, aircraftY);
        float high = Math.Max(observerY, aircraftY);
        float crossing = Math.Max(0f, Math.Min(1f, (high - cloudBase) / 200f)) *
                         Math.Max(0f, Math.Min(1f, (cloudBase + 200f - low) / 200f));
        return range * (1f - .65f * crossing * Math.Min(1f, (weather - .5f) * 2f));
    }
}
