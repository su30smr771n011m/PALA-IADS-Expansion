using UnityEngine;

namespace LocalT9K45;

// Unity calls Seek only on the authoritative simulator. No onboard detection,
// chaff callbacks, target position reads, or guidance from faction datalink.
public sealed class CommandReceiver : MissileSeeker
{
    private CommandPost post;
    private CommandPost.Track slot;
    private Radar registered;
    internal const float BatterySeconds=60f;
    private readonly Passage passage=new Passage();
    private bool initialized, radarSent;
    internal string BurstReason { get; private set; }
    private float timeWithoutTrack;
    internal void Configure(Missile m)
    {
        missile=m;
        proximityFuse=true; // Evaluated by Passage, never enable the stock centre fuse.
        // StartMissile applies the initial target before Initialize runs.
        triggerMissileWarning=true;
    }
    public override string GetSeekerType() => "ACLOS";
    public override GlobalPosition GetEvasionPoint() =>
        registered ? registered.GetScanPoint().GlobalPosition() : missile.GlobalPosition();

    public override void Initialize(Unit target, GlobalPosition aimpoint)
    {
        if(initialized || !missile || !missile.LocalSim)return;
        initialized=true;
        passage.Reset();
        radarSent=false;
        BurstReason=null;
        timeWithoutTrack=0f;
        targetUnit=target;
        post=missile.owner ? missile.owner.GetComponent<T45Rig>()?.Commands : null;
        slot=post?.Reserve(target);
        missile.onDisableUnit+=Retire;
        missile.DeployFins();
        Guide();
    }
    // DisableTargetDetector raises this event just before Destroy. At the next
    // physics step Unity may already compare the old component equal to null.
    private void PanelDisabled(TargetDetector detector)
    {
        if(ReferenceEquals(registered,detector))Register(null);
    }
    private void Register(Radar sensor)
    {
        if(ReferenceEquals(registered,sensor))return;
        if(registered)
        {
            registered.onDisabled-=PanelDisabled;
            registered.RemoveGuidedMissile(missile);
        }
        registered=sensor;
        missile.radar=sensor;
        if(registered)
        {
            registered.AddGuidedMissile(missile);
            registered.onDisabled+=PanelDisabled;
        }
    }
    private void Retire(Unit unit)
    {
        if(!initialized)return;
        initialized=false;
        passage.Reset();
        if(missile)missile.onDisableUnit-=Retire;
        Register(null);
        post?.Free(slot);
        slot=null; post=null; targetUnit=null;
    }
    private void OnDestroy() { if(initialized)Retire(missile); }

    private void Guide()
    {
        // targetUnit retains the assignment even when SetTarget(null) hides
        // the live lock during a jam. Only losing the unit ends the flight.
        if(!targetUnit || targetUnit.disabled || !targetUnit.gameObject.activeInHierarchy ||
           (targetUnit.NetworkHQ && missile.NetworkHQ && targetUnit.NetworkHQ==missile.NetworkHQ))
        {
            BurstReason="invalid target";
            Register(null);
            missile.SetTarget(null);
            missile.NetworkseekerMode=Missile.SeekerMode.activeSearch;
            LocalStormguard.FlightEnd.Cancel(missile);
            return;
        }
        if(slot!=null && !post.Alive)
        {
            post.Free(slot);
            slot=null; post=null;
        }
        var channel=post==null ? CommandPost.Link.None : post.Command(slot,missile);
        bool supported=channel!=CommandPost.Link.None;
        Register(channel==CommandPost.Link.Panel ? post.Search : null);
        if(registered && missile.IsTangible() && !radarSent)
        {
            missile.RpcAssignRadar(missile.owner);
            radarSent=true;
        }
        // A remembered command still drives the aim point. It does not
        // advertise a current lock to the HQ database or count as radar support.
        bool live=channel==CommandPost.Link.Panel ||
                  (CommandPost.OpticalGuidance && channel==CommandPost.Link.Optical);
        missile.SetTarget(live ? targetUnit : null);
        var mode=live?Missile.SeekerMode.activeLock:Missile.SeekerMode.activeSearch;
        if(missile.seekerMode!=mode)missile.NetworkseekerMode=mode;
        timeWithoutTrack=live ? 0f : timeWithoutTrack+Time.fixedDeltaTime;
        if(supported)return;
        Vector3 coast=missile.rb.linearVelocity;
        if(coast.sqrMagnitude<1f)coast=missile.transform.forward;
        missile.SetAimpoint(missile.GlobalPosition()+coast.normalized*10000f,Vector3.zero);
    }

    public override void Seek()
    {
        if(!initialized || missile.disabled || !missile.LocalSim)return;
        float age=missile.timeSinceSpawn;
        if(age>Round.ArmDelay && !missile.IsArmed())missile.Arm();
        if(age>=1f && !missile.IsTangible())missile.SetTangible(true);
        Guide();
        if(missile.disabled)return;
        // Support loss never arms or expires a round. A disconnected
        // projectile still has its own timer, proximity and native impact.
        if(age>=BatterySeconds)BurstReason="battery";
        else if(passage.TryBurst(missile,targetUnit))BurstReason="passage";
        else return;
        missile.Detonate(missile.rb.linearVelocity,false,false);
    }
}
