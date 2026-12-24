using UnityEngine;

namespace LocalStormguard;

// RAM-97 keeps its launch radar unless a linked battery can supply
// a live replacement. Memory uses only the last measured game report.
internal sealed class HeavySeeker : MissileSeeker
{
    RamIlluminator source,original;
    FactionHQ team;
    GlobalPosition launch,origin;
    bool coordinated;
    HeavyLoft loft;
    Radar registered;
    HeavyRecovery recovery;
    StockMeter meter;
    GlobalPosition last;
    Vector3 motion;
    float sampleAt, nextCheck, missingSince;
    bool initialized,hasPoint,reported,linked;
    internal bool Supporting {get;private set;}
    internal Unit AssignedTarget => Supporting && targetUnit && !targetUnit.disabled ? targetUnit : null;
    internal string Phase {get;private set;}="Launch";

    public override string GetSeekerType()=>"SARH";
    public override GlobalPosition GetEvasionPoint()=>registered && registered.GetScanPoint() ?
        registered.GetScanPoint().GlobalPosition():missile.GlobalPosition();

    public override void Initialize(Unit target,GlobalPosition aimpoint)
    {
        if(initialized || !missile || !missile.LocalSim)return;
        initialized=true;
        loft=GetComponent<HeavyLoft>();
        recovery=new HeavyRecovery();
        source=original=HeavyRig.Bind(missile,target);
        if(original && missile.owner){
            team=missile.owner.NetworkHQ;
            launch=missile.owner.GlobalPosition();
            origin=original.Vehicle.GlobalPosition();
            coordinated=RelayCoordination.Routes(team,launch,origin,original.Vehicle);
        }
        Assign(target);
        missile.onDisableUnit+=Retire;
        missile.onJam+=Jammed;
        missile.DeployFins();
        missingSince=Time.time;
        if(!UpdateTrack(target,false))Remember();
        missile.SetAimpoint(missile.GlobalPosition()+transform.forward*10000f,Vector3.zero);
    }

    void Jammed(Unit.JamEventArgs e)
    {
        if(!initialized || !missile || !missile.LocalSim || !e.jammingUnit)return;
        if(Vector3.Angle(e.jammingUnit.GlobalPosition()-missile.GlobalPosition(),transform.forward)<=48f)
            meter.Jam(e.jamAmount);
    }
    void Chaff(RadarChaff chaff)
    {
        if(!linked || !source || !missile || missile.targetID.NotValid ||
           missile.seekerMode!=Missile.SeekerMode.activeLock)return;
        Countermeasures.AddChaff(ref meter,transform.position,targetUnit,chaff,source.Sensor);
    }
    // Keep one subscription through memory. Only an active lock counts chaff.
    void Assign(Unit target)
    {
        if(targetUnit)targetUnit.onAddRadarChaff-=Chaff;
        targetUnit=target;
        if(targetUnit)targetUnit.onAddRadarChaff+=Chaff;
    }
    void Unregister()
    {
        if(registered)registered.RemoveGuidedMissile(missile);
        registered=null;
        if(missile)missile.radar=null;
        linked=false;
    }
    void Release()
    {
        Unregister();
        if(source)source.Release(missile);
        Supporting=false;
    }
    void Retire(Unit unused)
    {
        if(!initialized)return;
        initialized=false;
        Release();
        Assign(null);
        if(missile){
            missile.onDisableUnit-=Retire;
            missile.onJam-=Jammed;
        }
    }
    void OnDestroy(){Retire(null);}

    bool UpdateTrack(Unit candidate,bool alternate)
    {
        if(!candidate || candidate.disabled || !team || recovery.Released)return false;
        if(source && source.Vehicle && source.Vehicle.NetworkHQ==team &&
           (source==original || RelayCoordination.Routes(team,launch,origin,source.Vehicle)) &&
           Read(source,candidate,alternate))return true;
        // Retargeting and transferring the same contact are separate actions.
        if(alternate || recovery.Released || !coordinated)return false;
        if(original && source!=original && Read(original,candidate,false))return true;
        var other=RamIlluminator.Handoff(team,launch,origin,source,candidate);
        return other && Read(other,candidate,false);
    }

    bool Read(RamIlluminator next,Unit candidate,bool alternate)
    {
        if(!next || !next.Vehicle || next.Vehicle.NetworkHQ!=team || recovery.Released ||
           !next.Sample(candidate,out var pos,out var vel,out float stamp) ||
           !recovery.CanRead(stamp,next!=source && coordinated))return false;
        var offset=pos+vel*Mathf.Max(0,Time.time-stamp)-missile.GlobalPosition();
        float forward=Vector3.Dot(missile.rb.linearVelocity.normalized,offset.normalized);
        if(alternate){
            if(!recovery.AcceptOther(Time.time-missingSince,offset.magnitude,forward))return false;
        }else if((!linked || next!=source) && hasPoint && !recovery.AcceptOriginal(forward)){
            // A return behind us can never revive the old engagement.
            if(recovery.Established && forward<=0)recovery.GiveUp();
            return false;
        }
        if(!linked || next!=source){
            // Reserve first. A failed transfer cannot steal a slot or
            // unregister the previous radar while it still has a return.
            if((alternate || (hasPoint && !Supporting)) &&
               RelayCoordination.Full(missile.owner,candidate,missile))return false;
            if(!next.Claim(missile,candidate))return false;
            if(next!=source){
                Unregister();
                if(source)source.Release(missile);
                source=next;
            }
            reported=false;
            if(alternate){
                recovery.Change();
                Assign(candidate);
            }
            recovery.Connected();
            registered=source.Sensor;
            registered.AddGuidedMissile(missile);
            missile.radar=registered;
            missile.SetTarget(targetUnit);
            var part=targetUnit.GetRandomPart();
            missile.SetProxyFuse(part?part:targetUnit.transform,targetUnit.rb);
            missile.NetworkseekerMode=Missile.SeekerMode.activeLock;
            Supporting=linked=true;
            Phase="Track";
        }
        last=pos;motion=vel;sampleAt=stamp;hasPoint=true;
        return true;
    }
    void Remember()
    {
        if(linked || Phase=="Launch"){
            missingSince=Time.time;
            Unregister();
            missile.SetTarget(null);
            missile.SetProxyFuse(null,null);
            missile.NetworkseekerMode=Missile.SeekerMode.activeSearch;
            Phase="Memory";
        }
        float gap=Time.time-missingSince;
        if(Supporting && source && source!=original &&
           !RelayCoordination.Routes(team,launch,origin,source.Vehicle))Release();
        if(recovery.Released || (!recovery.TargetDead && gap<HeavyRecovery.Patience))return;
        // A remembered position costs no channel after the short reservation.
        // Rejoining the same track still requires an available channel.
        if(Supporting)Release();
        if(source && recovery.MayChange(gap)){
            Unit other=source.Alternative(missile,targetUnit,recovery,gap);
            if(other && recovery.Blocked){
                // A working panel may allocate one new contact during a long
                // outage. Assignment does not grant a lock, copy a report or
                // clear the meter. Still coast until a fresh return is usable.
                if(!RelayCoordination.Full(missile.owner,other,missile)){
                    recovery.Change();
                    Assign(other);
                    return;
                }
            }else if(other && UpdateTrack(other,true))return;
        }
        if(recovery.TargetDead)recovery.GiveUp();
    }

    public override void Seek()
    {
        if(!initialized || !missile || !missile.LocalSim || missile.disabled)return;
        meter.Drain(Time.deltaTime);
        bool panelBlocked=source && source.Sensor && source.Sensor.IsJammed();
        bool blocked=meter.OverLimit || panelBlocked;
        if(blocked!=recovery.Blocked || meter.OverLimit!=recovery.ReceiverBlocked){
            recovery.Interference(meter.OverLimit,Time.time,panelBlocked);
            nextCheck=Time.time;
        }
        float age=missile.timeSinceSpawn;
        if(age>1.5f && !missile.IsArmed())missile.Arm();
        if(age>2f && !missile.IsTangible())missile.SetTangible(true);
        if(!reported && missile.IsTangible() && linked && source && source.Vehicle){
            missile.RpcAssignRadar(source.Vehicle);
            reported=true;
        }
        // The ejected round is still occupying a channel. Keep the
        // sensor report current during the unpowered part of launch.
        if(!targetUnit || targetUnit.disabled || !targetUnit.isActiveAndEnabled){
            // A confirmed kill has no recoverable track. Try the one allowed
            // reassignment immediately, even inside the normal loss grace.
            recovery.TargetDied();
            Remember();
        }else if(Time.time>=nextCheck || (!blocked && recovery.Interrupted)){
            nextCheck=Time.time+.1f;
            if(meter.OverLimit || (panelBlocked && !coordinated) || !UpdateTrack(targetUnit,false))
                Remember();
        }
        if(age<=HeavyRound.Ignition && !recovery.Released)return;
        var point=last+motion*Mathf.Max(0,Time.time-sampleAt);
        var offset=point-missile.GlobalPosition();
        var velocity=missile.rb.linearVelocity;
        if(hasPoint && age>1.5f && velocity.sqrMagnitude>1 && offset.sqrMagnitude>2500f)
            recovery.Observe(offset.magnitude,Vector3.Dot(velocity.normalized,offset.normalized));
        bool slow=missile.IsArmed() && !missile.EngineOn() && missile.speed<200f;
        if(recovery.Released || slow){
            Phase=slow?"Slow":"Abandoned";
            Release();
            missile.SetTarget(null);
            FlightEnd.Cancel(missile);
            return;
        }
        if(!hasPoint)return;
        if(loft)loft.Advance(age,missile.GlobalPosition(),offset,motion,missile.speed);
        if(missile.IsArmed())point+=TargetCalc.GetLeadVector(point,missile.GlobalPosition(),motion,velocity,
                                                          loft ? loft.LeadLimit : 1f);
        if(loft)point.y+=loft.Offset;
        missile.SetAimpoint(point,motion);
    }
}
