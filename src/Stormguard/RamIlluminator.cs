using System.Collections.Generic;
using UnityEngine;

namespace LocalStormguard;

// One book of live channels per real radar. The two vehicle types retain
// their own deploy, damage, arc, sharing and native search behaviour.
internal abstract class RamIlluminator:MonoBehaviour
{
    public GroundVehicle Vehicle;
    public Radar Sensor;
    public Transform Face;
    internal abstract bool Ready {get;}
    internal virtual bool Auxiliary=>false;
    protected static readonly HashSet<RamIlluminator> radars=new();
    const float Fresh=1.10f;
    // Capture only the position and motion reported by a native return.
    // Store the scan time itself. Undoing a rounded expiry time can
    // turn a same-tick return into a return just after clearance.
    protected readonly List<(Unit target,float observed,GlobalPosition position,Vector3 velocity)> reports=new();
    protected readonly List<(Missile round,Unit target)> committed=new();

    protected void Register(){
        if(Sensor&&radars.Add(this))Sensor.onDetectTarget+=Seen;
    }
    protected void StopReports(){
        reports.Clear();
        committed.Clear();
    }
    protected void Remove(){
        radars.Remove(this);
        if(Sensor)Sensor.onDetectTarget-=Seen;
        StopReports();
    }

    protected static bool Hostile(Unit t,Unit owner) => owner && t is Aircraft && t && !t.disabled &&
        t.NetworkHQ && owner.NetworkHQ && t.NetworkHQ!=owner.NetworkHQ;

    void Seen(Unit t)
    {
        if(!Covers(t))return;
        for(int i=reports.Count-1;i>=0;i--)
            if(reports[i].target==t || reports[i].observed+Fresh<=Time.time)reports.RemoveAt(i);
        reports.Add((t,Time.time,t.GlobalPosition(),t.rb?t.rb.linearVelocity:Vector3.zero));
    }
    internal void MissedUnderEcm(Unit target)
    {
        // Discard the cached return only on the panel that actually missed.
        for(int i=reports.Count-1;i>=0;i--)
            if(reports[i].target==target)reports.RemoveAt(i);
        // A missed scan invalidates this return only. It adds no receiver
        // interference and cannot postpone channel release.
    }
    protected void Expire()
    {
        for(int i=reports.Count-1;i>=0;--i)
            if(reports[i].observed+Fresh<=Time.time || !Hostile(reports[i].target,Vehicle))reports.RemoveAt(i);
        for(int i=committed.Count-1;i>=0;--i)
            if(!committed[i].round || committed[i].round.disabled || !Hostile(committed[i].target,Vehicle) ||
               !committed[i].round.TryGetComponent<HeavySeeker>(out var guide) || !guide.Supporting)
                committed.RemoveAt(i);
    }


    internal bool Covers(Unit t)
    {
        if(!Ready || !Face || !Sensor || !Hostile(t,Vehicle) || Sensor.IsJammed() ||
           Sensor.GetAttachedUnit()!=Vehicle || Vehicle.radar!=Sensor)return false;
        var d=t.transform.position-Face.position;
        if(!Auxiliary)return Vector3.Angle(Face.forward,d)<=HeavyRig.Cone;
        // A large return may be detected past the nominal scanner scale.
        // The mast's illumination budget remains limited to the donor range.
        float limit=Sensor.RadarParameters.maxRange;
        return limit>0 && d.sqrMagnitude<=limit*limit;
    }

    internal bool Sample(Unit t,out GlobalPosition pos,out Vector3 velocity,out float when)
    {
        pos=default;velocity=default;when=0;
        if(!Covers(t))return false;
        foreach(var r in reports){
            if(r.target!=t || r.observed+Fresh<=Time.time)continue;
            if(!TargetCalc.LineOfSight(Face,t.transform,10f))return false;
            pos=r.position;velocity=r.velocity;when=r.observed;
            return true;
        }
        return false;
    }

    internal bool Claim(Missile round,Unit target)
    {
        Expire();
        int mine=-1;
        for(int i=0;i<committed.Count;i++){
            if(committed[i].round==round)mine=i;
            else if(committed[i].target==target)return false;
        }
        if(mine>=0)committed[mine]=(round,target);
        else if(committed.Count<Capacity)committed.Add((round,target));
        else return false;
        return true;
    }
    internal void Release(Missile round)
    {
        for(int i=committed.Count-1;i>=0;i--)
            if(committed[i].round==round)committed.RemoveAt(i);
    }
    internal Unit Alternative(Missile round,Unit old,HeavyRecovery gate,float missing)
    {
        if(!gate.MayChange(missing) || !Ready || !round.rb)return null;
        Vector3 course=round.rb.linearVelocity.normalized;
        var origin=round.GlobalPosition();
        Unit pick=null;
        float best=0;
        foreach(var r in reports)
        {
            if(r.target==old || r.observed+Fresh<=Time.time || !Covers(r.target))continue;
            var offset=r.position-origin;
            float forward=Vector3.Dot(course,offset.normalized);
            if(forward<=best || !gate.AcceptOther(missing,offset.magnitude,forward))continue;
            var track=Vehicle.NetworkHQ.GetTrackingData(r.target.persistentID);
            if(track==null || !track.Observed() || track.missileAttacks>0 ||
               !track.TryGetUnit(out var current) || current!=r.target ||
               !TargetCalc.LineOfSight(Face,current.transform,10f))continue;
            pick=current;best=forward;
        }
        return pick;
    }

    internal int Capacity
    {
        get {
            int slots=Auxiliary?2:4;
            try { return RelayCoordination.NearbyRelay(Vehicle)?slots+slots/2:slots; }
            catch(System.Exception){return slots;}
        }
    }

    internal bool Authorizes(Unit t)
    {
        if(!Covers(t))return false;
        Expire();
        if(committed.Count>=Capacity)return false;
        foreach(var pair in committed) if(pair.target==t)return false;
        foreach(var r in reports)
            if(r.target==t && TargetCalc.LineOfSight(Face,t.transform,10f))return true;
        return false;
    }


    internal static RamIlluminator Handoff(FactionHQ team,GlobalPosition launch,GlobalPosition original,
        RamIlluminator previous,Unit target)
    {
        if(!team || !target || target.disabled || !target.NetworkHQ || target.NetworkHQ==team)return null;
        RamIlluminator best=null;
        float distance=float.MaxValue;
        foreach(var item in radars){
            if(!item || item==previous || !item.Vehicle || item.Vehicle.NetworkHQ!=team || !item.Ready)continue;
            float d=(item.Vehicle.GlobalPosition()-launch).sqrMagnitude;
            if(d>300f*300f || !Prefer(item,d,best,distance))continue;
            if(!RelayCoordination.Routes(team,launch,original,item.Vehicle) || !item.Authorizes(target))continue;
            best=item;distance=d;
        }
        return best;
    }

    // Keep the faster dedicated tracker when both can provide an actual return.
    protected static bool Prefer(RamIlluminator item,float d,RamIlluminator best,float prior)=>
        !best || (item.Auxiliary!=best.Auxiliary ? !item.Auxiliary : d<prior ||
        (d==prior && item.Vehicle.GetInstanceID()<best.Vehicle.GetInstanceID()));
}
