namespace LocalT9K45;

internal static class ClearancePolicy
{
    // OverlapCapsule includes touching surfaces. Use the float just below 5 m.
    internal const float QueryRadius = 4.9999995f;
    internal static float PathLength(float range) => range + 500f;
}
