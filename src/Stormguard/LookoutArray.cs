using System;
using UnityEngine;

namespace LocalStormguard;

internal static partial class Stormguard
{
    // Call only on the inactive, private Truck2-R clone after FitExtendedHull.
    internal static void ConfigureLookout(SupportVehicle rig, Radar sensor, Renderer[] upper, float offset)
    {
        if (!sensor || sensor.GetAttachedUnit()!=rig.Vehicle || !sensor.GetScanPoint() ||
            !(bool)NativeAccess.Get(sensor,"shared"))
            throw new InvalidOperationException("Lookout requires the MSV's shared scanner");
        var bed=rig.transform.Find("upfit");
        var hinge=bed.Find("radarHinge");
        var mount=bed.GetComponent<UnitPart>();
        var head=sensor.GetComponent<UnitPart>();
        if (!head || !mount || sensor.transform.parent!=hinge)
            throw new InvalidOperationException("Unexpected MSV radar hierarchy");

        // Neutralize both donor pivots. All 169 head centers are ground-local.
        bed.SetLocalPositionAndRotation(new Vector3(0,2.4305f-offset,-.590f),Quaternion.identity);
        hinge.SetLocalPositionAndRotation(new Vector3(0,-2.4305f,.590f),Quaternion.identity);
        mount.mass=8000f;
        head.mass=6000f;
        AddBox(bed.gameObject,Vector3.zero,new Vector3(3.188f,.731f,4.952f));
        SetDamageRenderers(mount,upper);  // one moving, textured mesh
        SetDamageRenderers(head,Array.Empty<Renderer>());

        rig.Scanner=sensor;
        rig.Panel=head.gameObject.AddComponent<BoxCollider>();
        rig.Lookout=rig.gameObject.AddComponent<LookoutArray>();
        rig.Lookout.Bind(rig,mount,head,head.gameObject.AddComponent<BoxCollider>());

        // A single shared aperture keeps one HQ entry, one radar warning source
        // and one detection job per return. The four fixed faces cover all azimuths.
        sensor.GetScanPoint().SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        EmptyArray(sensor,"rotators");
        NativeAccess.Set(sensor,"part",head,typeof(TargetDetector));
        NativeAccess.Set(sensor,"radarCone",360f);
        NativeAccess.Set(sensor,"checkInterval",1f,typeof(TargetDetector));
        NativeAccess.Set(sensor,"alertCheckInterval",1f,typeof(TargetDetector));
        // Defer native HQ lookup visibility until deployed. In 0.35.2 shared
        // controls automatic registration and removal only, not detection.
        NativeAccess.Set(sensor,"shared",false,typeof(TargetDetector));
        sensor.activated=false;
    }
}

[DefaultExecutionOrder(100)]
internal sealed class LookoutArray : RamIlluminator
{
    [SerializeField] SupportVehicle rig;
    [SerializeField] UnitPart mount,head;
    [SerializeField] BoxCollider shaft;
    FactionHQ listed;
    internal override bool Auxiliary=>true;
    internal override bool Ready=>listed && rig && isActiveAndEnabled && rig.isActiveAndEnabled &&
        Vehicle && Vehicle.NetworkHQ==listed && !Vehicle.disabled && Vehicle.NetworknetworkStationary &&
        !rig.InTransit && Healthy(mount) && Healthy(head) && Sensor && Sensor.activated && Sensor.IsOperational();

    internal void Bind(SupportVehicle support,UnitPart basePart,UnitPart headPart,BoxCollider stem)
    {
        rig=support;
        Vehicle=support.Vehicle;
        Sensor=support.Scanner;
        Face=Sensor.GetScanPoint();
        mount=basePart;
        head=headPart;
        shaft=stem;
    }

    void Awake()
    {
        Register();
        rig.Scanner.onDisabled+=Lost;
        rig.Vehicle.onDisableUnit+=Destroyed;
        rig.Vehicle.onInitialize+=Initialized;
    }

    // Run after the donor TargetDetector has initialized its scan task.
    void Initialized() => State(false);
    void Lost(TargetDetector _) => State(false);
    void Destroyed(Unit _) => State(false);
    void OnDisable() => State(false);
    void OnDestroy()
    {
        Remove();
        if (!rig) return;
        if (rig.Scanner) rig.Scanner.onDisabled-=Lost;
        if (rig.Vehicle)
        {
            rig.Vehicle.onDisableUnit-=Destroyed;
            rig.Vehicle.onInitialize-=Initialized;
        }
    }

    static bool Healthy(UnitPart p) => p && p.hitPoints>0f && !p.IsDetached();

    internal void State(bool deployed)
    {
        if (!rig) return;
        var unit=rig.Vehicle;
        var radar=rig.Scanner;
        bool active=deployed && isActiveAndEnabled && rig.isActiveAndEnabled &&
                    unit && unit.enabled && !unit.disabled && unit.NetworknetworkStationary &&
                    !rig.InTransit && Healthy(mount) && Healthy(head) &&
                    radar && radar.IsOperational();
        if (radar)
        {
            radar.activated=active;
            // A pending line-of-sight job can write after the previous frame.
            if (!active && radar.detectedTargets.Count!=0) radar.detectedTargets.Clear();
        }
        var next=active && unit.IsServer ? unit.NetworkHQ : null;
        if (listed==next){
            if (listed && radar.IsJammed())reports.Clear();
            return;
        }
        StopReports();
        if (listed) {
            listed.DeregisterRadar(radar);
            RadarWithdrawal.Release(listed,radar);
        }
        listed=next;
        if (listed) listed.RegisterRadar(radar);
    }

    internal void Pose(Vector3 center,Quaternion tilt,Vector3 size)
    {
        if (!rig.Panel || !head || head.IsDetached()) return;
        rig.Panel.transform.SetLocalPositionAndRotation(center,tilt);
        rig.Panel.size=size;
        // GroundVehicle.RampDeploySequence takes the first disabled collider
        // and destroys it at handoff. Keep this permanent damage part enabled.
        // The bottom 20 mm of the stowed head socket sits inside the deck.
        float span=Mathf.Max(.02f,center.y-size.y*.5f-2.325f);
        shaft.center=Vector3.down*((span+size.y)*.5f);
        shaft.size=new Vector3(.53f,span,.53f);
    }
}
