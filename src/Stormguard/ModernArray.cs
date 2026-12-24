using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

// Keep the sensor origin and search cadence native. The carriage, locking keys
// and panel follow the same sequence as Thunderclap's transport mechanism.
internal sealed class ModernArray : MonoBehaviour
{
    public GroundVehicle Vehicle;
    public Turret Turret;
    public Radar Search;
    public TargetDetector Optical;
    public Transform Panel, Fold, Sweep, KeyL, KeyR, DoorL, DoorR;

    private static readonly AccessTools.FieldRef<Turret,bool> Stowed =
        AccessTools.FieldRefAccess<Turret,bool>("stowed");
    private static readonly AccessTools.FieldRef<Turret,float> Traverse =
        AccessTools.FieldRefAccess<Turret,float>("traverseAngle");
    private float transitYaw;
    private const float Travel=.105f;
    private const float SweepDegreesPerSecond=156f; // 26 rpm
    private float heading, fold, slide;
    private float pitch=26f;
    private bool muted, resumeRadar, resumeOptical;

    private bool Parked => Stowed(Turret) || (!Vehicle.enabled &&
        GameManager.gameState!=GameState.Encyclopedia && GameManager.gameState!=GameState.Editor);
    internal bool Ready => Vehicle && !Vehicle.disabled && Turret && !Parked &&
        fold==0f && slide==0f && transitYaw==0f;

    // Native CarriedUnit replaces its flattened display with a newly spawned
    // vehicle at the ramp. Give that clone the packed pose before its first draw.
    internal void SnapForTransport()
    {
        if(!Turret || !Vehicle || Vehicle.disabled)return;
        transitYaw=180f;
        PositionTurret();
        heading=slide=0f;
        fold=90f;
        CloseDoors();
        pitch=26f;
        Panel.localRotation=Quaternion.Euler(-pitch,0f,0f);
        ApplyPose();
        SetTransportMute(true);
    }

    // The collar stays seated during the half-turn. Native aim resumes at this yaw.
    private void PositionTurret()
    {
        transform.localRotation=Quaternion.Euler(0f,transitYaw,0f);
        Traverse(Turret)=transitYaw;
    }

    private void SetTransportMute(bool mute)
    {
        if(mute)
        {
            if(!muted)
            {
                resumeRadar=Search && Search.activated;
                resumeOptical=Optical && Optical.activated;
                muted=true;
            }
            if(Search)Search.activated=false;
            if(Optical)Optical.activated=false;
        }
        else if(muted)
        {
            if(Search && Search.IsOperational())Search.activated=resumeRadar;
            if(Optical && Optical.IsOperational())Optical.activated=resumeOptical;
            muted=false;
        }
    }

    private void FixedUpdate()
    {
        if(!Vehicle || Vehicle.disabled || !Turret)return;
        float dt=Time.fixedDeltaTime;
        bool parked=Parked;
        if(!parked && transitYaw!=0f)
        {
            transitYaw=Mathf.MoveTowards(transitYaw,0f,100f*dt);
            PositionTurret();
        }
        if(parked)heading=Mathf.MoveTowardsAngle(heading,0f,180f*dt);
        // First index the panel. A reversal midway through a fold must still
        // keep both keys withdrawn until the shaft reaches its new stop.
        float stop=parked?90f:0f;
        if(Mathf.Abs(Mathf.DeltaAngle(heading,0f))<.01f)
        {
            slide=Mathf.MoveTowards(slide,fold==stop?0f:Travel,.48f*dt);
            if(slide==Travel)fold=Mathf.MoveTowards(fold,stop,60f*dt);
        }
        UpdateDoors(dt);
        ApplyPose();
        SetTransportMute(!Ready);
    }

    private void ApplyPose()
    {
        Sweep.localRotation=Quaternion.Euler(0f,heading,0f);
        Fold.localRotation=Quaternion.Euler(-fold,0f,0f);
        KeyL.localPosition=Fold.localPosition+Vector3.left*slide;
        KeyR.localPosition=Fold.localPosition+Vector3.right*slide;
    }

    public MissileLauncher Launcher;
    private const float DoorSeconds=.30f;
    private float open;
    private double requestedUntil=-1, holdUntil=-1, waitingTick=-1;
    private Missile departing;

    internal void CloseDoors()
    {
        departing=null;
        requestedUntil=holdUntil=waitingTick=-1;
        open=0f;
        ApplyDoors();
    }

    private void ApplyDoors()
    {
        float angle=Mathf.SmoothStep(90f,0f,open);
        DoorL.localRotation=Quaternion.Euler(0f,0f,-angle);
        DoorR.localRotation=Quaternion.Euler(0f,0f, angle);
    }

    // Use the tracker's actual yaw (not the spinning search antenna).
    // Elevation is independent of the ±60 degree horizontal sector.
    internal bool Covers(Unit target)
    {
        if(!Ready || !Panel || !target || target.disabled)return false;
        var offset=transform.InverseTransformDirection(target.transform.position-Panel.position);
        return BalanceRules.InPanel(offset.x,offset.z);
    }

    internal bool RequestLaunch(WeaponStation station,Unit target)
    {
        if(!Covers(target) || !target.NetworkHQ || target.NetworkHQ==Vehicle.NetworkHQ ||
           station!=Turret.GetWeaponStation() || target!=Turret.GetTarget() || !station.Ready() ||
           !Launcher || Launcher.ammo<=0 || !Launcher.IsAttached())return false;
        // This is a request for cover motion only. Every shot still has to pass
        // the stock turret's live range, lock, obstruction and readiness checks.
        double now=Time.fixedTimeAsDouble;
        requestedUntil=now+2*Time.fixedDeltaTime;
        waitingTick=open==1f?-1:now;
        return open==1f;
    }

    internal bool WaitingForDoors => waitingTick==Time.fixedTimeAsDouble &&
        Turret && Turret.GetTarget() && !Turret.GetTarget().disabled;

    internal void Departing(Missile missile)
    {
        // Only a real departure earns the interval between consecutive shots.
        // Other clients learn of it via the missile's own network start.
        departing=missile;
        holdUntil=Time.fixedTimeAsDouble+Stormguard.ModernCadence+.10;
        if(!Vehicle.LocalSim)
        {
            open=1f;
            ApplyDoors();
        }
    }

    private void UpdateDoors(float dt)
    {
        double now=Time.fixedTimeAsDouble;
        if(departing && (departing.disabled || BoltstrikeFins.TailClear(departing,Vehicle)))
        {
            holdUntil=System.Math.Max(holdUntil,now+.30);
            departing=null;
        }
        bool firing=departing || (Ready && (now<=requestedUntil || now<=holdUntil));
        float goal=firing?1f:0f;
        float value=Mathf.MoveTowards(open,goal,dt/DoorSeconds);
        if(Mathf.Abs(value-goal)<.00001f)value=goal; // Avoid an extra tick at 50 Hz.
        if(value==open)return;
        open=value;
        ApplyDoors();
    }

    // Only the forward tracker and its coaxial window follow elevation.
    private void LateUpdate()
    {
        if(!Turret || !Panel || !Vehicle || Vehicle.disabled)return;
        // Sweep on the display clock. FixedUpdate retains the transport interlock.
        if(Ready && Search && Search.activated && Search.IsOperational())
        {
            heading=Mathf.Repeat(heading+SweepDegreesPerSecond*Time.deltaTime,360f);
            Sweep.localRotation=Quaternion.Euler(0f,heading,0f);
        }
        var target=Ready?Turret.GetTarget():null;
        float goal=26f;
        if(target)
        {
            var d=transform.InverseTransformDirection(target.transform.position-Panel.position);
            goal=Mathf.Clamp(Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg,9f,40f);
        }
        pitch=Mathf.MoveTowards(pitch,goal,42f*Time.deltaTime);
        Panel.localRotation=Quaternion.Euler(-pitch,0f,0f);
    }
}
