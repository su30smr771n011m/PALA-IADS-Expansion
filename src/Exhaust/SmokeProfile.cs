using System;

namespace Pala.Visual;

// Renderer-only values in seconds and game metres. Keep these independent
// of gameplay motors so the presentation can be checked without Unity.
internal readonly struct SmokeProfile
{
    internal const float Drag=3.4f, Spacing=2.3f, Fill=60f, Segment=30f;
    internal const float Trace=.035f, FadeOut=.9f, TraceSeconds=6f, GroundLife=12f;
    internal const float PuffRise=.35f, TrailRise=.5f;
    internal readonly float Scale, Life, Boost, Sustain;
    internal SmokeProfile(float scale,float life,float boost,float sustain)
    { Scale=scale; Life=life; Boost=boost; Sustain=sustain; }

    internal static SmokeProfile For(float radius,bool separating) =>
        radius>.13f ? new SmokeProfile(1.4f,20f,2530f,2825f) :
        radius>.07f ? new SmokeProfile(1f,18f,2108f,2108f) :
        separating ? new SmokeProfile(.45f,5f,2450f,2450f) :
                     new SmokeProfile(.6f,6f,2630f,2630f);

    internal float Step => Spacing*Scale;
    internal float SpacingAt(float random) => Step*(.85f+.3f*random);
    internal static float Span(float distance,float elapsed) => distance+Fill*elapsed;
    internal float ExpectedCount(float speed) => (speed+Fill)*Lifetime(.5f)/Step;
    internal float Lifetime(float random) => (2.2f+3.6f*random)*Math.Max(.4f,Math.Min(1.2f,Life/18f));
    internal float Push(float speed,bool sustain) => Math.Max(40f,.1f*((sustain?Sustain:Boost)-speed));
    internal static float SurfaceLimit(float push,float freePath) => Math.Min(push,Math.Max(0f,freePath-.25f)*Drag);
    internal static bool Gap(float distance,float elapsed) =>
        !(elapsed>=0f && elapsed<=.35f && distance>=0f && distance<=60f+4000f*elapsed);
    internal static float Remaining(float age) => age>=2.8f ? 0f : (float)Math.Exp(-Drag*age);
    static float Clamp(float x) => x<=0f?0f:x>=1f?1f:x;
    static float Smooth(float x) { x=Clamp(x); return x*x*(3f-2f*x); }
    static float Between(float a,float b,float t) => a+(b-a)*Clamp(t);
    internal static float Envelope(bool lit,float elapsed,float initial,bool trail)
    {
        if(lit)return Between(initial,1f,Smooth(elapsed/(trail?TrailRise:PuffRise)));
        if(elapsed>=FadeOut+TraceSeconds)return 0f;
        return Between(initial,trail?Trace:0f,Smooth(elapsed/FadeOut));
    }
    internal static float Diameter(float t)
    {
        if(t<.03f)return Between(.6f,2f,t/.03f);
        if(t<.12f)return Between(2f,3.6f,(t-.03f)/.09f);
        if(t<.35f)return Between(3.6f,5.4f,(t-.12f)/.23f);
        if(t<1.2f)return Between(5.4f,7.6f,(t-.35f)/.85f);
        if(t<3f)return Between(7.6f,10f,(t-1.2f)/1.8f);
        return Between(10f,12.5f,(t-3f)/3.5f);
    }
    internal static float PuffAlpha(float f) => f<.025f ? Clamp(f/.004f) :
        f<.5f ? Between(1f,.62f,(f-.025f)/.475f) : .62f*(1f-Smooth((f-.5f)*2f));
    internal float Width(float t)
    {
        float w;
        if(t<.1f)w=Between(.04f,.16f,t/.1f);
        else if(t<.4f)w=Between(.16f,.25f,(t-.1f)/.3f);
        else if(t<1.5f)w=Between(.25f,.42f,(t-.4f)/1.1f);
        else if(Life<=6f)w=Between(.42f,1f,(t-1.5f)/(Life-1.5f));
        else if(t<6f)w=Between(.42f,.75f,(t-1.5f)/4.5f);
        else w=Between(.75f,1f,(t-6f)/(Life-6f));
        return 24f*Scale*w;
    }
    internal float TrailAlpha(float age)
    {
        float f=age/Life;
        return Clamp(age/.15f)*(1f-.3f*Clamp(f/.12f))*(float)Math.Pow(1f-Smooth((f-.12f)/.88f),1.2);
    }
}
