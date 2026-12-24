using System;

namespace LocalStormguard;

// RAM-68 steering in Nuclear Option. The clock still sets the departure
// limit. The post-drag path underneath it follows the current game track.
internal static class WardErArc
{
    // Seconds of target motion to lead by. Long crossing shots need most of it.
    internal const float MaxLead = 45f;
    internal const float AccelerationLimit = 50f * WardErPolicy.Gravity;
    internal static float SafeClimb(float climb,float elevation,float height) =>
        Math.Max(0f,Math.Min(80f-elevation,climb*Clamp((18000f-height)/4000f)));

    // The closing speed means little while the round is still accelerating.
    internal static float Seconds(float range, float closing, float age)
    {
        float expected = 800f - 400f * Clamp((age - 4f) / 10f);
        if (!(range > 0f) || float.IsInfinity(range)) return 0f;
        return range / (closing > expected ? closing : expected);
    }

    // Degrees above the lead direction.
    internal static float Climb(float seconds) => Math.Max(0f, Math.Min(38f, (seconds - 9f) * 1.55f));

    // A high round over a receding contact can have a large slant time
    // with almost no map distance left. Feeding that time straight back to
    // Climb made it hang over the contact until the 120 s game timeout.
    // Fit the roll-over to map distance on the 0.35.3 / Drag68 traces.
    // Course and speed only nudge the crest. A momentary bad closure or an
    // expiring clock cannot demand another full climb.
    internal static float Profile(float seconds, float ground, float outward, float speed, float age, float forecastHeight)
    {
        if (!(ground > 0f) || !(seconds > 0f) || !(age >= 0f)) return 0f;
        float powered = WardErPolicy.BoostSeconds + WardErPolicy.SustainSeconds;
        float settled = Smooth(Clamp((age - WardErPolicy.BoostSeconds) / (powered - WardErPolicy.BoostSeconds)));
        float pace = 1f + settled * (.16f * Clamp((speed - 600f) / 450f) - .10f);
        float course = .90f + .20f * Clamp(.5f + outward / 700f);
        // The low crossing and diving fixtures paid for an early descent
        // twice. Hold the centre of the arc a little longer over low ground
        // tracks, then remove the bias before the original final steering.
        float low = Smooth(Clamp((3200f - forecastHeight) / 2900f));
        float hold = low * Smooth(Clamp((ground-10500f)/12000f)) * Smooth(Clamp((outward+200f)/450f));
        float toGo = Clamp((ground * pace * course * (1f + .17f * hold) - 4500f) / 36000f);
        float remaining = Clamp((WardErPolicy.GuidanceLifeSeconds - age) / 45f);
        return Math.Min(Climb(seconds), 38f * Smooth(Math.Min(toGo,remaining)));
    }

    // Lateral acceleration in m/s2 that closes the angle over a share of the
    // remaining time. The caller keeps the 50 g structural limit.
    internal static float Turn(float speed, float radians, float seconds) =>
        speed * radians / Math.Max(.25f, Math.Min(3.2f, .18f * seconds));

    internal static float Shaping(float climb) => Smooth(Clamp(climb / 6f));

    // Large heading errors are turned out directly. Small ones belong to PN.
    internal static float Capture(float degrees) => Smooth(Clamp((degrees - 4f) / 8f));

    // Keep turn-over authority while leaving the rack. Hand the last few
    // seconds back to the 0.9.1 controller, including its course correction.
    internal static float TurnMix(float seconds,float age) =>
        1f-Smooth(Clamp((age-.45f)/.7f))*Smooth(Clamp((5f-seconds)/2f));

    static float Clamp(float v) => v > 0f ? Math.Min(1f, v) : 0f;
    static float Smooth(float v) => v * v * (3f - 2f * v);
}
