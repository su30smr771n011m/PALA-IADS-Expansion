using UnityEngine;

namespace LocalStormguard;

// The MSV's DeployParts drives Stroke on both host and client. The art
// uses that time to sequence the outriggers, wings, cabin slides and steps.
internal sealed class SupportVehicle : MonoBehaviour
{
    public GroundVehicle Vehicle;
    public SupportArt Art;
    public Transform Stroke;
    public Radar Scanner;
    public BoxCollider Cabin, Panel;
    public UnitPart Housing;
    public LookoutArray Lookout;
    public bool Static;
    public Transform Antenna;
    public BoxCollider Shaft;
    internal bool EWReady => Static && ready && pose>=1f && !InTransit;

    private const float SweepDegreesPerSecond=48f; // 8 rpm
    private float pose=-1f, heading;
    private bool ready;
    private SupportCargo.Transit transit;
    internal bool InTransit => transit != null;

    internal void BeginTransport()
    {
        if (transit != null || !Vehicle || Vehicle.disabled) return;
        ready=false;
        if (Lookout) Lookout.State(false);
        heading=0;
        if (Scanner)
        {
            Scanner.activated=false;
            Scanner.detectedTargets?.Clear();
        }
        Refresh(0,0);
        transit=new SupportCargo.Transit(this);
    }

    internal static bool IsReady(Unit relay) =>
        relay && !relay.disabled && relay.TryGetComponent<SupportVehicle>(out var rig) && !rig.Static && rig.ready &&
          rig.isActiveAndEnabled && rig.Cabin && rig.Housing && rig.Housing.hitPoints>0f && !rig.Housing.IsDetached() &&
          rig.Vehicle && rig.Vehicle==relay && rig.Vehicle.NetworknetworkStationary && !rig.InTransit;

    private void Awake()
    {
        Vehicle.onInitialize+=Initialized;
        if (Scanner) HeavyRig.Watchtowers.Add(this);
        if(Cabin && !Scanner && !Static) WardLink.Cabins.Add(this);
        Vehicle.onDisableUnit+=Offline;
    }

    void Initialized()
    {
        // TargetDetector starts a scan task independently of its Update.
        if (Scanner) Scanner.activated=false;
        Refresh(0f,0f);
    }

    void Offline(Unit unit)
    {
        ready=false;
        if (Lookout) Lookout.State(false);
        if(Scanner) Scanner.activated=false;
        enabled=false;
    }

    private void OnDestroy()
    {
        HeavyRig.Watchtowers.Remove(this);
        WardLink.Cabins.Remove(this);
        if(!Vehicle)return;
        Vehicle.onInitialize-=Initialized;
        Vehicle.onDisableUnit-=Offline;
    }

    private void LateUpdate()
    {
        if (!Vehicle || Vehicle.disabled || !Art || !Stroke) return;
        bool display=GameManager.gameState==GameState.Encyclopedia;
        float phase=display ? 1f : Mathf.Clamp01(Stroke.localPosition.y);
        if (transit != null)
        {
            // Native deployment animation may already be running while the
            // landed parachute frame still holds the vehicle for five seconds.
            transit.Pause();
            if (!Vehicle.enabled)
            {
                if (Scanner) Scanner.activated=false;
                return;
            }
            phase=Mathf.Min(phase,pose+Time.deltaTime/(Scanner||Static?8f:5f));
        }
        bool operational=phase>=1f && (display || Vehicle.NetworknetworkStationary);
        if (Lookout)
        {
            heading=0;
            Lookout.State(operational && !display);
        }
        else if(Scanner)
        {
            if (operational)
                heading=Mathf.Repeat(heading+Time.deltaTime*SweepDegreesPerSecond,360f);
            else if (Mathf.Abs(Mathf.DeltaAngle(heading,0))>.01f)
            {
                // Index the rotating assembly before retracting the outer rails.
                heading=Mathf.MoveTowardsAngle(heading,0,180f*Time.deltaTime);
                phase=1f;
            }
            else heading=0;
            if(!operational && (ready || Scanner.activated)) Scanner.detectedTargets?.Clear();
            Scanner.activated=operational && !display;
        }
        ready=operational && !display;
        if(phase<pose && phase<1f) phase=Mathf.Max(phase,pose-Time.deltaTime*.19f);
        if(!Mathf.Approximately(pose,phase) || (Scanner && !Lookout && (heading!=0 || pose==1f)) ||
            (transit!=null && ready && pose!=1f)) Refresh(phase,heading);
        if (transit != null && ready)
        {
            transit.Resume();
            transit=null;
        }
    }

    internal void Refresh(float fraction,float yaw)
    {
        Art.Pose(fraction,yaw);
        pose=fraction;
        Art.GetBox(fraction,out var center,out var tilt,out var size);
        if (Lookout) { Lookout.Pose(center,tilt,size); return; }
        if (Static)
        {
            if(!Panel || !Shaft || !Antenna)return;
            Panel.center=center;
            Panel.size=size+Vector3.one*.0021f;
            float top=center.y-.0115f;
            Antenna.localPosition=new Vector3(0,top,1.09f);
            Shaft.enabled=top>3.35f;
            if(Shaft.enabled){
                Shaft.center=new Vector3(0,(top+3.34f)*.5f,1.09f);
                Shaft.size=new Vector3(.68f,top-3.34f,.68f);
            }
            return;
        }
        if (Cabin)
        {
            Cabin.center=center;
            Cabin.size=size;
            return;
        }
        if(!Panel || !Scanner) return;
        var rotate=Quaternion.Euler(0,yaw,0);
        Scanner.transform.SetLocalPositionAndRotation(rotate*center,rotate*tilt);
        Panel.size=size;
    }
}
