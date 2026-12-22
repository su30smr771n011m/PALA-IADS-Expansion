using System.Collections.Generic;
using UnityEngine;

namespace LocalStormguard;

// RAM-97 keeps its launch radar unless a linked battery can supply
// a live replacement. Memory uses only the last measured game report.
internal sealed class HeavySeeker : MissileSeeker
{
    // A second radar must not turn one contact into two launches, or
    // consume the very channel needed to pick up a shot during an outage.
    static readonly HashSet<HeavySeeker> active=new();
    internal static bool Reserved(Unit owner,Unit target,Missile except=null){
        foreach(var guide in active){
            if(!guide || !guide.Supporting || guide.targetUnit!=target)continue;
            var shot=guide.missile;
            if(!shot || shot==except || shot.disabled || !shot.owner)continue;
            if(shot.owner==owner || RelayCoordination.Shared(owner,shot.owner))return true;
        }
        return false;
    }

    RamIlluminator source,original;
    FactionHQ team;
    GlobalPosition launch,origin;
    bool coordinated;
    HeavyLoft loft;
    Radar registered;
    HeavyRecovery recovery;
    GlobalPosition last;
    Vector3 motion;
    float sampleAt, nextCheck, missingSince, interrupted;
    bool initialized,hasPoint,reported,linked;
    internal bool Supporting {get;private set;}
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
        targetUnit=target;
        missile.onDisableUnit+=Retire;
        missile.onJam+=Jammed;
        missile.DeployFins();
        missingSince=Time.time;
        if(!UpdateTrack(target,false))Remember();
        missile.SetAimpoint(missile.GlobalPosition()+transform.forward*10000f,Vector3.zero);
    }

    void Jammed(Unit.JamEventArgs e)
    {
        if(e.jammingUnit && Vector3.Angle(e.jammingUnit.transform.position-transform.position,transform.forward)<=48f)
            Interrupt();
    }
    void Chaff(RadarChaff chaff)
    {
        if(chaff && targetUnit && linked)Interrupt();
    }
    void Interrupt()
    {
        // Require a new observation after interference. Never re-use a
        // pre-dropout report or treat a Watchtower cue as a lock.
        interrupted=Time.time;
        if(linked)Remember();
    }
    void Unregister()
    {
        if(registered)registered.RemoveGuidedMissile(missile);
        registered=null;
        if(missile)missile.radar=null;
        if(targetUnit)targetUnit.onAddRadarChaff-=Chaff;
        linked=false;
    }
    void Release()
    {
        Unregister();
        if(source)source.Release(missile);
        active.Remove(this);
        Supporting=false;
    }
    void Retire(Unit unused)
    {
        if(!initialized)return;
        initialized=false;
        Release();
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
           (interrupted>0 && stamp<=interrupted))return false;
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
            if(Reserved(missile.owner,candidate,missile) || !next.Claim(missile,candidate))return false;
            if(next!=source){
                Unregister();
                if(source)source.Release(missile);
                source=next;
            }
            reported=false;
            if(alternate)recovery.Change();
            targetUnit=candidate;
            registered=source.Sensor;
            registered.AddGuidedMissile(missile);
            missile.radar=registered;
            targetUnit.onAddRadarChaff+=Chaff;
            missile.SetTarget(targetUnit);
            var part=targetUnit.GetRandomPart();
            missile.SetProxyFuse(part?part:targetUnit.transform,targetUnit.rb);
            missile.NetworkseekerMode=Missile.SeekerMode.activeLock;
            Supporting=linked=true;
            active.Add(this);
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
        if(gap<HeavyRecovery.Patience || recovery.Released)return;
        // A remembered position costs no channel after the short reservation.
        // Rejoining the same track still requires an available channel.
        if(Supporting)Release();
        if(source && recovery.MayChange(gap)){
            Unit other=source.Alternative(missile,targetUnit,recovery,gap);
            if(other && UpdateTrack(other,true))return;
        }
        if(!targetUnit || targetUnit.disabled)
            recovery.GiveUp();
    }

    public override void Seek()
    {
        if(!initialized || !missile || missile.disabled)return;
        float age=missile.timeSinceSpawn;
        if(age>1.5f && !missile.IsArmed())missile.Arm();
        if(age>2f && !missile.IsTangible())missile.SetTangible(true);
        if(!reported && missile.IsTangible() && linked && source && source.Vehicle){
            missile.RpcAssignRadar(source.Vehicle);
            reported=true;
        }
        // The ejected round is still occupying a channel. Keep the
        // sensor report current during the unpowered part of launch.
        if(Time.time>=nextCheck){
            nextCheck=Time.time+.1f;
            if(!UpdateTrack(targetUnit,false))Remember();
        }
        if(age<=HeavyRound.Ignition)return;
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
            if(missile.IsArmed())missile.Detonate(velocity,false,false);
            return;
        }
        if(!hasPoint)return;
        if(missile.IsArmed())point+=TargetCalc.GetLeadVector(point,missile.GlobalPosition(),motion,velocity,1f);
        if(loft)point.y+=loft.Offset(age,offset.magnitude);
        missile.SetAimpoint(point,motion);
    }
}
