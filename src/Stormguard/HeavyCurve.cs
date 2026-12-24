using System;

namespace LocalStormguard;

// Normalized against PALA's own 0.35.3 flights. All outputs are visual/game
// aim-marker offsets. The missile prefab supplies the motor and drag curves.
internal static class HeavyCurve
{
    private static float Smooth(float x)
    {
        x=Math.Max(0f,Math.Min(1f,x));
        return x*x*(3f-2f*x);
    }

    // The original one-second lead is used during ejection and on final.
    // Let the native helper use more of the reported motion across the map
    // instead of chasing the present track all the way through a long turn.
    internal static float Window(float ground,float speed,float age)
    {
        float open=Smooth((age-1.5f)/4f)*Smooth((ground-HeavyRecovery.Terminal)/26000f);
        return 1f+open*Math.Min(42f,.76f*ground/Math.Max(1250f,speed));
    }

    internal static float Lift(float ground,float travelled,float outward,float speed,
                               float height,float targetHeight)
    {
        if(!(ground>HeavyRecovery.Terminal) || travelled<0f)return 0f;
        float scale=ground+travelled;
        float progress=travelled/scale;
        float longShot=Smooth((scale-48000f)/98000f);
        float departure=Smooth((outward+300f)/600f);
        float top=Smooth((24500f-height)/5000f);
        float headroom=1f-.35f*Smooth((targetHeight-6000f)/12500f);
        float settle=Smooth((progress-.06f)/(.34f+.08f*departure));
        float carry=(.21f+.10f*departure)*Smooth((speed-300f)/600f);
        float ease=Smooth((ground-HeavyRecovery.Terminal)/23000f);
        return ground*(.63f+.17f*longShot)*(1f-settle*(1f-carry))*ease*top*headroom;
    }
}
