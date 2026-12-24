using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace LocalStormguard;

// Authoritative game contacts only. The radar and TEL keep separate ownership.
// The 46 never takes the role of a shared radar in the MSV lookup.
internal sealed class HeavyRig:RamIlluminator
{
    public HeavyArt Art;
    public Transform Stroke;
    public Turret Head;
    public UnitPart Payload;
    public MissileLauncher Loader;
    public BoxCollider Shape;
    internal const float Cone=55f;
    internal float Phase { get; private set; }
    internal override bool Ready => isActiveAndEnabled && Vehicle && Vehicle.enabled && !Vehicle.disabled &&
        Vehicle.NetworknetworkStationary && Phase>=1 && Payload && Payload.hitPoints>0 &&
        !Payload.IsDetached() && (Face ? Sensor && Sensor.activated && Sensor.IsOperational() : Head && Loader);
    internal static readonly HashSet<SupportVehicle> Watchtowers=new();
    int previousAmmo=-1;
    float yaw,desired,nextLook;
    internal TurntableNetwork Display;
    IdleSearch search;
    bool looking;
    internal bool Searching => !looking && Ready && Face;
    bool live;

    void Awake()
    {
        if(Sensor)
        {
            Register();
            Sensor.activated=false;
            search=new IdleSearch(Vehicle,Sensor,heavy:this);
        }
        Vehicle.onInitialize+=Activate;
        Vehicle.onDisableUnit+=Silence;
    }
    void Activate()
    {
        live=true;
        if(Sensor)
        {
            Display=new TurntableNetwork();
            Sensor.activated=false;
        }
        Draw(0,0);
    }
    void Silence(Unit u)
    {
        live=false;
        Display=null;
        if(Sensor)Sensor.activated=false;
        StopReports();
        enabled=false;
    }
    void OnDestroy()
    {
        Display=null;
        Remove();
        search?.Remove();
        if(!Vehicle)return;
        Vehicle.onInitialize-=Activate;
        Vehicle.onDisableUnit-=Silence;
    }

    // A Watchtower observation can point the face. It never substitutes for
    // the 46's own successful radar check or extends the launcher gate.
    void Look()
    {
        nextLook=Time.time+.25f;
        Expire();
        // Give shots already in flight priority over cues, including
        // nearer ones. Hold the last bearing during a short dropout.
        if(committed.Count!=0)
        {
            looking=true;
            float low=180f,high=-180f;
            foreach(var pair in committed)
            {
                var t=pair.target;
                var track=Vehicle.NetworkHQ.GetTrackingData(t.persistentID);
                if(track==null || !track.Observed() || !track.TryGetUnit(out var actual) || actual!=t ||
                   !Vehicle.NetworkHQ.TryGetKnownPosition(t,out var point))continue;
                var d=transform.InverseTransformDirection(point.ToLocalPosition()-Face.position);
                float delta=Mathf.DeltaAngle(yaw,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg);
                low=Mathf.Min(low,delta);high=Mathf.Max(high,delta);
            }
            if(low<=high){desired=yaw+(low+high)*.5f;return;}
        }
        float best=float.PositiveInfinity;
        Unit pick=null;
        void Candidate(Unit t)
        {
            if(!Hostile(t,Vehicle) || !Vehicle.NetworkHQ.TryGetKnownPosition(t,out var known))return;
            var offset=known.ToLocalPosition()-Face.position;
            float d=offset.magnitude;
            if(d<HeavyRound.MinRange-500f || d>HeavyRound.MaxRange+2000f || d>=best)return;
            best=d; pick=t;
        }
        foreach(var obs in reports) Candidate(obs.target);
        if(!pick)
        {
            foreach(var w in Watchtowers)
            {
                if(!w || !w.isActiveAndEnabled || !w.Vehicle || w.Vehicle.disabled ||
                   w.Vehicle.NetworkHQ!=Vehicle.NetworkHQ || !w.Scanner || !w.Scanner.activated ||
                   w.Scanner.detectedTargets==null || !w.Scanner.IsOperational() || w.Scanner.IsJammed())continue;
                if(!RelayCoordination.CanCue(Vehicle,w.Vehicle))continue;
                foreach(var t in w.Scanner.detectedTargets)
                {
                    if(!Hostile(t,Vehicle))continue;
                    var track=Vehicle.NetworkHQ.GetTrackingData(t.persistentID);
                    if(track!=null && track.Observed() && track.TryGetUnit(out var current) && current==t)Candidate(t);
                }
            }
        }
        looking=false;
        if(pick && Vehicle.NetworkHQ.TryGetKnownPosition(pick,out var cue))
        {
            looking=true;
            var dir=transform.InverseTransformDirection(cue.ToLocalPosition()-transform.position);
            desired=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
        }
        // Idle azimuth is advanced continuously in LateUpdate. A new native
        // contact always takes precedence on the next Look.
    }

    internal void Draw(float fraction,float angle)
    {
        if(!Art || !Art.Rotor)return;
        Phase=fraction; yaw=angle;
        previousAmmo=Loader ? Loader.ammo : 0;
        Art.Pose(fraction,angle,previousAmmo);
        if(Shape)
        {
            Art.Bounds(out var center,out var orientation,out var size);
            Shape.transform.SetPositionAndRotation(transform.TransformPoint(center),transform.rotation*orientation);
            Shape.size=size;
        }
        if(Face)
        {
            Face.localPosition=Art.Center;
            Face.localRotation=Quaternion.Euler(-19,angle,0);
        }
    }
    void LateUpdate()
    {
        if(!Vehicle || Vehicle.disabled || !Art || !Stroke)return;
        bool preview=GameManager.gameState==GameState.Encyclopedia;
        float p=preview?1f:Mathf.Clamp01(Stroke.localPosition.y);
        float a=0f;
        if(Sensor)
        {
            bool operate=live && Face && !preview && Vehicle.enabled && Vehicle.NetworkHQ && Vehicle.NetworknetworkStationary &&
                p>=1f && Sensor.IsOperational() && Payload && !Payload.IsDetached() && Payload.hitPoints>0;
            Sensor.activated=operate;
            if(!operate || Sensor.IsJammed())
            {
                reports.Clear(); desired=0; looking=false; nextLook=0;
                Sensor.detectedTargets?.Clear();
            }
            else
            {
                if(Time.time>=nextLook && Vehicle.IsServer)Look();
                if(!looking && (search==null || !search.Heading(out desired)))
                    desired=yaw+18f*Time.deltaTime;
            }
            a=Mathf.DeltaAngle(0f,Mathf.MoveTowardsAngle(yaw,desired,(operate?24f:60f)*Time.deltaTime));
            if(!operate && Mathf.Abs(Mathf.DeltaAngle(0,a))>.01f) p=1f;
            else if(!operate) a=0;
            // Index the turntable before lowering. Native stroke can lead
            // the visible hardware when a moving unit stows mid-turn.
            if(p<Phase)p=Mathf.Max(p,Phase-Time.deltaTime/8f);
        }
        if(p!=Phase || a!=yaw || (Loader && Loader.ammo!=previousAmmo))Draw(p,a);
        // Draw derives the damage box and scanner from the simulated pose.
        // Apply remote yaw only to the mesh, after both calculations.
        if(!preview && Sensor && Art.Rotor)Display?.Update(Vehicle,Art.Rotor,yaw);
    }

    static RamIlluminator Select(Unit owner,Unit target,bool released=false)
    {
        if(!owner || !owner.LocalSim || !owner.IsServer || !Hostile(target,owner) ||
           !owner.TryGetComponent<HeavyRig>(out var tel) || !tel.Ready || !tel.Loader || (!released && tel.Loader.ammo<1) ||
           !owner.NetworkHQ.TryGetKnownPosition(target,out var pos))return null;
        var range=(pos-owner.GlobalPosition()).sqrMagnitude;
        if(range<HeavyRound.MinRange*HeavyRound.MinRange || range>HeavyRound.MaxRange*HeavyRound.MaxRange)return null;
        RamIlluminator selected=null;
        float nearest=300f*300f;
        foreach(var r in radars)
        {
            if(!r || !r.Vehicle || r.Vehicle.NetworkHQ!=owner.NetworkHQ)continue;
            float d=(r.transform.position-owner.transform.position).sqrMagnitude;
            if(d<=300f*300f && Prefer(r,d,selected,nearest) && r.Authorizes(target)){nearest=d;selected=r;}
        }
        return selected;
    }

    [HarmonyPatch(typeof(Turret),"AssessTargetPriority")]
    static class Filter
    {
        static bool Prefix(Unit ___attachedUnit,Unit targetCandidate) =>
            !___attachedUnit || ___attachedUnit.definition!=Stormguard.Quad || !Stormguard.Quad ||
            Select(___attachedUnit,targetCandidate);
    }

    [HarmonyPatch(typeof(MissileLauncher),nameof(MissileLauncher.Fire))]
    static class Departure
    {
        // Repeat availability at the last native release check. Retain the
        // original station timing, ammunition, score and rearming path.
        static bool Prefix(MissileLauncher __instance,Unit owner,Unit target,ref int ___currentCell)
        {
            if(!Stormguard.HeavyMissile || __instance.missile!=Stormguard.HeavyMissile)return true;
            if(!owner || __instance.ammo<1 || __instance.ammo>4)return false;
            if(owner.LocalSim && !Select(owner,target))return false;
            ___currentCell=4-__instance.ammo;
            return true;
        }
    }

    // Called at actual local seeker initialization, including the final
    // round on a rack. A failed launch never occupies a guidance channel.
    internal static RamIlluminator Bind(Missile round,Unit target)
    {
        var source=Select(round.owner,target,true);
        return source;
    }
}
