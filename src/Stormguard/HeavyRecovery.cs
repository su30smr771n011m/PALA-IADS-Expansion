namespace LocalStormguard;

// Local game state only. A single irreversible terminal latch follows the
// same final approach boundary as the existing RAM-97 animation.
internal sealed class HeavyRecovery
{
    internal const float Terminal=15000f;
    internal const float Patience=4f;
    internal bool Final {get;private set;}
    internal bool Established {get;private set;}
    internal bool Changed {get;private set;}
    internal bool Released {get;private set;}

    internal bool Observe(float range,float forward)
    {
        if(Released)return false;
        if(range<=Terminal)Final=true;
        // Initial ejection is almost vertical. Require an established
        // forward track before treating a crossing as an overshoot.
        if(Established && forward<=0f){Released=true;return false;}
        if(forward>.67f)Established=true;
        return true;
    }
    internal bool AcceptOriginal(float forward) =>
        !Released && (!Established || forward>=(Final?.8660254f:.67f));
    internal bool MayChange(float missing) =>
        Established && !Released && !Changed && !Final && missing>=Patience;
    internal bool AcceptOther(float missing,float range,float forward) =>
        MayChange(missing) && range>Terminal && forward>=.9781476f;
    internal void Change(){ Changed=true; }
    internal void GiveUp(){ Released=true; }
}
