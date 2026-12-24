namespace LocalStormguard;

internal static class HeavyPolicy
{
    internal static bool ForwardReturn(bool established,bool final,bool interrupted,float forward) =>
        !established || (interrupted ? forward>0f : forward>=(final?.8660254f:.67f));
}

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
    internal bool TargetDead {get;private set;}
    // Interference and the channel's four-second reservation are independent.
    // Retain the wider forward gate until a genuinely new return reconnects.
    float interruptedAt=float.NegativeInfinity;
    internal bool Blocked {get;private set;}
    internal bool Interrupted => !float.IsNegativeInfinity(interruptedAt);
    internal bool ReceiverBlocked {get;private set;}
    internal void Interference(bool receiver,float now,bool panel=false)
    {
        bool blocked=receiver||panel;
        if(blocked==Blocked && receiver==ReceiverBlocked)return;
        ReceiverBlocked=receiver;
        Blocked=blocked;
        interruptedAt=now;
    }
    // No new report gets through a jammed receiver. If only the original
    // radar is jammed a fresh return from a routed replacement can get in.
    internal bool CanRead(float reportAt,bool handoff=false) =>
        reportAt>interruptedAt && (!Blocked || (handoff && !ReceiverBlocked));
    internal void Connected()
    {
        Blocked=ReceiverBlocked=false;
        interruptedAt=float.NegativeInfinity;
    }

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
        !Released && HeavyPolicy.ForwardReturn(Established,Final,Interrupted,forward);
    internal bool MayChange(float missing) =>
        Established && !Released && !Changed && !Final && (TargetDead || missing>=Patience);
    internal bool AcceptOther(float missing,float range,float forward) =>
        MayChange(missing) && range>Terminal && forward>=.9781476f;
    internal void TargetDied(){ TargetDead=true; }
    internal void Change(){ Changed=true; TargetDead=false; }
    internal void GiveUp(){ Released=true; }
}
