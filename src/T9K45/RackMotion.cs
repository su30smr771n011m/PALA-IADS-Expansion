namespace LocalT9K45;

// Animation for the linked banks only. Traverse is already led by the
// stock turret. Follow the change in pitch without differentiating noisy
// single-frame samples. Never change an angle from a launch callback.
internal struct RackMotion
{
    private float quick, slow;
    internal float Desired { get; private set; }

    internal float Follow(float angle, float dt, bool newTrack)
    {
        if (newTrack) quick = slow = angle;
        else
        {
            quick += (angle - quick) * (dt / (.06f + dt));
            slow  += (angle - slow)  * (dt / (.30f + dt));
        }
        // The difference of two smoothed poses follows angular motion and
        // tends to zero when the track levels off. Keep the original stops.
        float offset = UnityEngine.Mathf.Clamp(1.5f * (quick - slow), -1.5f, 1.5f);
        Desired = UnityEngine.Mathf.Clamp(quick + 5f + offset, 0f, T45Rig.RackStop);
        return Desired;
    }
}
