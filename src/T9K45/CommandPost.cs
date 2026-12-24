using System.Collections.Generic;
using UnityEngine;

namespace LocalT9K45;

// One per spawned turret. Only the vehicle reads detector returns and creates
// game waypoints. The aircraft's HQ track alone cannot support a command.
internal sealed class CommandPost
{
    // 0.9.5 balance. Keep the previous optical command channel for later
    // experiments, without subscribing it or using it for a launch or update.
    // Gun selection and the native optical detector are independent.
    internal static readonly bool OpticalGuidance = false;
    internal const int Targets = 4;
    internal const int Pair = 2;
    private readonly T45Rig rig;
    private readonly Track[] tracks = new Track[Targets];
    private readonly Returns radar, optic, panel;
    private Track opticalTrack;
    private bool closed;

    internal enum Link { None, Panel, Optical, Memory }
    internal sealed class Track
    {
        internal Unit target;
        internal int count;
        internal Link link;
        internal Vector3 origin, point, velocity;
        internal float steady;
        internal double updated = -1, observed = -1;
        internal GlobalPosition lastFix;
        private readonly CommandPost post;
        private double disputed = -1;
        internal bool obscured { get; private set; }
        internal Track(CommandPost owner) => post=owner;
        private LocalStormguard.StockMeter meter;
        internal void Chaff(RadarChaff cloud)
        {
            if(!target || !post.Alive || link!=Link.Panel || obscured)return;
            LocalStormguard.Countermeasures.AddChaff(ref meter,post.Antenna.position,target,cloud,post.Search);
        }
        internal void Drain()
        {
            if(meter.Level<=0)return;
            bool blocked=meter.OverLimit;
            meter.Drain(Time.fixedDeltaTime);
            if(meter.OverLimit){
                if(!obscured)post.panel.Report(target,false);
                obscured=true;
            }else if(obscured && blocked){
                // Reports received while obscured, including this tick,
                // cannot re-establish the panel track.
                disputed=Time.fixedTimeAsDouble;
                post.panel.Report(target,false);
            }
        }
        internal void Confirm()
        {
            if(!meter.OverLimit && Time.fixedTimeAsDouble>disputed)obscured=false;
        }
        internal void Clear()
        {
            if(target)target.onAddRadarChaff-=Chaff;
            meter=default; steady=0f;
            target=null; link=Link.None; updated=observed=disputed=-1; obscured=false;
        }
    }

    // DetectorManager returns results asynchronously. Cover the gap between a
    // cleared detectedTargets buffer and completion of the next batch.
    private sealed class Returns
    {
        private readonly TargetDetector detector;
        private HashSet<Unit> current=new HashSet<Unit>(), previous=new HashSet<Unit>();
        internal Returns(TargetDetector sensor, bool native=true)
        {
            detector=sensor;
            sensor.onScan+=Advance;
            if(native)sensor.onDetectTarget+=Seen;
        }
        internal void Report(Unit u,bool accepted)
        {
            if(accepted)Seen(u);
            else { current.Remove(u); previous.Remove(u); }
        }
        private void Seen(Unit unit) { if(unit && detector.activated) current.Add(unit); }
        private void Advance()
        {
            var spare=previous; previous=current; current=spare;
            current.Clear();
        }
        internal bool Has(Unit u) => detector && detector.activated && detector.IsOperational() &&
            (current.Contains(u) || previous.Contains(u));
        internal void Release()
        {
            if(!detector)return;
            detector.onScan-=Advance;
            detector.onDetectTarget-=Seen;
        }
    }

    internal CommandPost(T45Rig rig)
    {
        this.rig=rig;
        radar=new Returns(rig.Search);
        panel=new Returns(rig.Search,false);
        if(OpticalGuidance)optic=new Returns(rig.Optical);
        rig.Search.onDetectTarget+=Fresh;
        for(int i=0;i<tracks.Length;i++) tracks[i]=new Track(this);
    }
    private void Fresh(Unit unit)
    {
        if(panel.Has(unit))
            foreach(var t in tracks)if(t.target==unit)t.Confirm();
    }
    internal void Close()
    {
        closed=true;
        if(rig.Search)rig.Search.onDetectTarget-=Fresh;
        foreach(var t in tracks)t.Clear();
        radar.Release(); optic?.Release(); panel.Release();
    }
    internal bool Alive => !closed && rig && rig.Unit && !rig.Unit.disabled && rig.Unit.LocalSim;
    internal Radar Search => rig.Search;
    internal bool HasAssignments
    {
        get
        {
            foreach(var t in tracks)if(t.count>0)return true;
            return false;
        }
    }
    private static bool Visible(Transform sensor, Transform obj, bool sector, bool panelFrame=false)
    {
        if(!sensor || !obj)return false;
        var offset=obj.position-sensor.position;
        if(sector)
        {
            // This panel sits on yaw, whereas the optical scanner rides gun pitch.
            // Preserve the panel's horizontal sector independently of the vertical scan.
            if(panelFrame)
            {
                Vector3 p=sensor.InverseTransformDirection(offset);
                float horizontal=Mathf.Sqrt(p.x*p.x+p.z*p.z);
                if(p.z < .5f*horizontal || p.y < -1.7320508f*horizontal)return false;
            }
            else if(Vector3.Dot(sensor.forward,offset.normalized)<.5f)return false;
        }
        return TargetCalc.LineOfSight(sensor,obj,10f);
    }

    // Consume one native scan after the game checks horizon and terrain.
    // GetRadarReturn delivers the native ping once. Re-pinging a missile
    // here would double its onRadarPing events even with warnings off.
    internal bool Measure(IRadarReturn contact,float distance,float clutter)
    {
        if(!Alive || !(contact is Unit unit) || !unit)return false;
        var scanner=Search.GetScanPoint().position;
        var scan=SensorProfile.ForReturn(Search.RadarParameters,unit.RCS,false);
        bool detected=contact.GetRadarReturn(scanner,Search,rig.Unit,distance,clutter,scan,true)
            >=scan.minSignal && !Search.IsJammed();
        bool cued=false;
        if(detected)
        {
            var focused=SensorProfile.ForReturn(Search.RadarParameters,unit.RCS,true);
            var direction=FastMath.NormalizedDirection(scanner,unit.transform.position);
            cued=focused.GetSignalStrength(direction,distance,unit.rb,unit.RCS,clutter,
                                          contact.GetECMIntensity())>=focused.minSignal;
        }
        panel.Report(unit,cued);
        return detected;
    }
    internal bool PanelSeen(Unit u) => panel.Has(u);

    private Link Source(Unit target,bool sector)
    {
        if (!Alive || !rig.Ready || !target || target.disabled || !target.NetworkHQ ||
            rig.Unit.NetworkHQ==target.NetworkHQ) return Link.None;
        bool obscured=false;
        foreach(var t in tracks)if(t.target==target && t.obscured)obscured=true;
        // The previous scan bridges asynchronous jobs only. Once an
        // observation fails, a cached return cannot restore it. Require
        // another detector event before resuming or authorizing a launch.
        if (!rig.Radiating || rig.Search.IsJammed())
            panel.Report(target,false);
        else if(!obscured && radar.Has(target) && panel.Has(target))
        {
            if(Visible(rig.Search.GetScanPoint(),target.transform,sector,true))return Link.Panel;
            panel.Report(target,false);
        }
        if(OpticalGuidance && (opticalTrack==null || opticalTrack.target==target) && optic.Has(target))
        {
            if(ThermalSight.InRange(rig.Optical,target) &&
               Visible(rig.Optical.GetScanPoint(),target.transform,sector))return Link.Optical;
            optic.Report(target,false);
        }
        return Link.None;
    }

    // The turret may turn to acquire the first assignment. Subsequent assignments
    // must share its forward sector. Fire rechecks alignment after the slew.
    internal bool CanAssign(Unit u, bool firing, out int existing)
    {
        existing=0;
        // Shared by AI selection, the launcher and in-flight slot reservation.
        // A ground vehicle with a mixed modded role still gets guns only.
        if(!u || !u.definition || Engagement.Surface(u))
            return false;
        bool full=true, occupied=false;
        foreach(var t in tracks)
        {
            if(t.count==0){full=false;continue;}
            occupied=true;
            if(t.target==u)existing=t.count;
        }
        return existing<Pair && (!full || existing>0) && Source(u,firing||occupied)!=Link.None;
    }

    internal Track Reserve(Unit u)
    {
        if(!CanAssign(u,true,out int existing))return null;
        foreach(var t in tracks)
        {
            if(existing==0 ? t.count!=0 : t.target!=u)continue;
            if(t.count==0)
            {
                t.target=u;
                u.onAddRadarChaff+=t.Chaff;
            }
            t.count++;
            Update(t);
            return t;
        }
        return null;
    }
    internal void Free(Track t)
    {
        if(t==null || --t.count!=0)return;
        if(opticalTrack==t)opticalTrack=null;
        t.Clear();
    }

    private void Update(Track t)
    {
        if (t.updated==Time.fixedTimeAsDouble)return;
        t.updated=Time.fixedTimeAsDouble;
        // Multiple rounds can share this track. Only advance once per tick.
        t.Drain();
        t.link=Source(t.target,true);
        if(t.link==Link.Optical)opticalTrack=t;
        else if(opticalTrack==t)opticalTrack=null;
        if(t.link==Link.None)
        {
            if(t.observed<0)return;
            // Store the observation in map coordinates. The floating origin
            // can shift between any two physics ticks, including during a jam.
            t.link=Link.Memory;
            t.origin=Antenna.position;
            t.point=(t.lastFix+t.velocity*(float)(t.updated-t.observed)).ToLocalPosition();
            return;
        }
        Transform sensor=(t.link==Link.Panel ? rig.Search : rig.Optical).GetScanPoint();
        t.origin=sensor.position;
        var offset=t.target.transform.position-t.origin;
        // Slow, shared dispersion on the game's track. Never perturb the
        // global Unity random stream or draw independent jitter on each dart.
        float phase=(t.target.GetInstanceID() & 1023) + Time.fixedTime*.55f;
        var drift=sensor.right*Mathf.Sin(phase)+sensor.up*Mathf.Sin(phase*1.37f);
        t.point=t.target.transform.position + drift*(.00048f*offset.magnitude);
        var observed=t.target.rb ? t.target.rb.linearVelocity : Vector3.zero;
        // A rapidly changing report makes a long sideways projection swing
        // back and forth. Reduce only the extra prediction on that channel.
        t.steady=t.observed<0 ? 1f : CommandCurve.Confidence(t.steady,
            (observed-t.velocity).magnitude,(float)(t.updated-t.observed));
        t.velocity=observed;
        t.observed=t.updated;
        t.lastFix=t.point.ToGlobalPosition();
    }

    private Transform Antenna => rig.Search ? rig.Search.GetScanPoint() : rig.transform;

    internal Link Command(Track t, Missile m)
    {
        if(!Alive || t==null || !t.target || t.target.disabled || !t.target.NetworkHQ ||
           t.target.NetworkHQ==rig.Unit.NetworkHQ)return Link.None;
        Update(t);
        if(t.link==Link.None)return Link.None;
        // The observation can be occluded while the uplink is still clear,
        // and vice versa. The panel's target sector is not an uplink gate.
        var antenna=Antenna;
        if(!antenna || !TargetCalc.LineOfSight(antenna,m.transform,0f))return Link.None;
        // Advance the game's aim marker along the launcher's current sightline.
        // The stock Missile controller still flies the model, including its
        // turn limits, collision checks, fin deployment and separated stage.
        Vector3 line=t.point-t.origin;
        float length=line.magnitude;
        if(length<.01f)return Link.None;
        var axis=line/length;
        float along=Vector3.Dot(m.transform.position-t.origin,axis);
        float lateral=t.velocity.x*axis.z-t.velocity.z*axis.x;
        float weight=t.target is Aircraft ? CommandCurve.Weight(lateral,t.steady) : 0f;
        bool shape=weight>0f && length>10000f;
        float seconds=shape ? CommandCurve.Preview(length,weight) : .75f;
        float preview=Mathf.Max(400f,m.speed*seconds);
        float marker=Mathf.Clamp01((along+preview)/length);
        var waypoint=Vector3.Lerp(t.origin,t.point,marker).ToGlobalPosition();
        // Keep the observation shared, the path per round. Shape the moving
        // marker only on longer aircraft flights. The gun, incoming weapons
        // and short shots keep their original direct response.
        if(shape)
        {
            float outward=Vector3.Dot(t.velocity,axis);
            CommandCurve.Shape(length,line.y,marker,outward,weight,out float rise,out float advance);
            var across=t.velocity-axis*outward;
            waypoint+=new Vector3(across.x*advance,rise,across.z*advance);
        }
        // The stock steering controller lags a sliding waypoint on a crossing
        // run. Fade in the game's built-in lead on that waypoint as the round
        // closes. Both inputs are the vehicle's same imperfect observation.
        var blend=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.45f,.75f,marker));
        if(blend>0f)
            waypoint+=TargetCalc.GetLeadVector(waypoint,m.GlobalPosition(),t.velocity*marker,
                                                m.rb.linearVelocity,Mathf.Max(1f,seconds+.25f))*blend;
        m.SetAimpoint(waypoint,t.velocity);
        return t.link;
    }
}
