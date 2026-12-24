using System;

namespace LocalStormguard;

// Same order of operations as SARHSeeker in 0.35.3. Events add raw
// contributions. Clamp only after the drain on the next seeker tick.
public struct StockMeter
{
    public float Level { get; private set; }
    public static float Tolerance { get; internal set; }
    public bool OverLimit => Level>Tolerance;
    public void Jam(float amount) => Level+=amount/Math.Max(Tolerance,.1f);
    public void Chaff(float distance,float range,float alignment)
    {
        if(range<=0)return;
        float coefficient=Clamp01(1f-distance/range);
        float side=Clamp01(1f-Math.Abs(alignment));
        Level+=coefficient*side/(1f+Tolerance);
    }
    public void Drain(float dt) =>
        Level=Clamp01(Level-Math.Max(Level,.2f)*Math.Max(Tolerance,.1f)*dt);
    static float Clamp01(float f) => Math.Min(1f,Math.Max(0f,f));
}
