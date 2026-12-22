using UnityEngine;

namespace LocalStormguard;

// Apply the original RAM-97 curve to the aimpoint returned by stock SARH.
internal sealed class HeavyLoft : MonoBehaviour
{
    private float startRange;
    private float lastAge;
    private bool finished;

    // These are offsets on the game's lead point, not missile altitude.
    // Keep the high departure and broad crest of the Ward ER, then ease
    // back to the unmodified native track. Only the RAM-97 prefab uses this.
    private const float End = 73f;
    private static readonly AnimationCurve LongArc = new AnimationCurve(
        new Keyframe(0f, 138000f, -1000f, -1000f),
        new Keyframe(12f, 119000f, -2700f, -2700f),
        new Keyframe(21f, 82300f, -6100f, -6100f),
        new Keyframe(29f, 42600f, -2600f, -2600f),
        new Keyframe(38f, 27000f, -1190f, -1190f),
        new Keyframe(49f, 14900f, -1000f, -1000f),
        new Keyframe(60f, 5400f, -715f, -715f),
        new Keyframe(End, 0f, 0f, 0f));

    private void OnEnable()
    {
        startRange = lastAge = 0;
        finished = false;
    }

    internal static float Height(float range, float age)
    {
        float near = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(15500, 43500, range));
        float beyond = Mathf.InverseLerp(45000, 150000, range);
        // Preserve the short and medium shots. Interpolate from the launch
        // range once, so an approaching target can't switch curves in flight.
        float middle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45000, 110000, Mathf.Min(range, 55000f)));
        float high = near * (Mathf.Lerp(12300f, 34500f, beyond) + 15600f * middle);
        float duration = Mathf.Lerp(21f, 57f, beyond);
        float local = high * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.20f, 1, age / duration)));
        float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(55000f, HeavyRound.MaxRange, range));
        if (blend <= 0f) return local;
        float clock = age * End / Mathf.Lerp(duration, End, beyond);
        return Mathf.Lerp(local, LongArc.Evaluate(clock) * (range / HeavyRound.MaxRange), blend);
    }

    internal float Offset(float age, float range)
    {
        if (age < lastAge) OnEnable();
        lastAge = age;
        if (age >= End) finished = true;
        if (finished || age <= HeavyRound.Ignition || !(range > 0f)) return 0;
        if (startRange == 0f) startRange = Mathf.Min(HeavyRound.MaxRange, range);
        float height = Height(startRange, age);
        if (height <= 0f || range <= HeavyRecovery.Terminal) { finished = true; return 0; }
        return height;
    }
}
