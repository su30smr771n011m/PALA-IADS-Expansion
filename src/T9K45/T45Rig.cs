using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LocalT9K45;

// Holds serialized Unity references only. Unity remaps all of them to each spawned instance.
public sealed class T45Rig : MonoBehaviour
{
    public GroundVehicle Unit;
    public Turret Head;
    public MissileLauncher Launcher;
    public Radar Search;
    public TargetDetector Optical;
    public Transform Guns, Optic, Rack, Fold, Spin, Whips;
    public Transform[] Lock, Barrel, Rod;
    public Vector3[] Top;
    public GameObject[] Caps;
    public float Travel;

    private static readonly AccessTools.FieldRef<Turret,bool> Stowed =
        AccessTools.FieldRefAccess<Turret,bool>("stowed");
    private const float SweepDegreesPerSecond = 156f; // 26 rpm
    private float lift, fold, slide, heading;
    private int previous = -1;
    private float holdUntil;
    private float raisedFor;
    private Unit following;
    private float settleUntil;
    internal bool Settling(Unit candidate) => ReferenceEquals(following,candidate) && Time.time < settleUntil;
    private RackMotion motion;
    private bool muted, resumeRadar, resumeOptical;
    internal float LastContact;
    internal bool Ready => Head && !Stowed(Head) && !Unit.disabled && fold == 0 && slide == 0;
    internal bool Radiating => Ready && Search && Search.activated && Search.IsOperational();
    // Require the mechanism to arrive and hold for several physics ticks.
    internal const float RackStop = 38f; // 76 mm of rod remains in each original cylinder.
    internal CommandPost Commands { get; private set; }

    private void OnEnable()
    {
        if (Unit && Search && Optical) Commands = new CommandPost(this);
    }

    private void OnDisable()
    {
        following = null;
        raisedFor = 0f;
        Commands?.Close();
        Commands = null;
    }

    // The animation and the fire check use the same already-tracked pose.
    internal bool CanLaunch(Unit target) => Ready && target && target == following &&
        raisedFor >= .15f && Mathf.Abs(lift - motion.Desired) < .30f;

    private float Elevation(Unit target)
    {
        Vector3 direction = Unit.transform.InverseTransformDirection(target.transform.position-Rack.position);
        float elevation = Mathf.Atan2(direction.y, Mathf.Sqrt(direction.x*direction.x + direction.z*direction.z)) * Mathf.Rad2Deg;
        return elevation;
    }

    // Gun and ball sit on different pivots, both in the turret yaw frame.
    private void LateUpdate()
    {
        if (Optic && Guns) Optic.localRotation=Guns.localRotation;
        // Keep sweep smooth between physics ticks. Only Animate can index
        // the panel and unlock the fold mechanism for transport.
        if (Head && Unit && Radiating)
        {
            heading = Mathf.Repeat(heading + SweepDegreesPerSecond*Time.deltaTime,360f);
            Spin.localRotation = Quaternion.Euler(0,heading,0);
        }
    }

    // A fresh vehicle replacing a carried visual is already folded. Do not
    // let it briefly sweep its radar through the hold on its first frame.
    internal void SnapForTransport()
    {
        if (!Head || !Unit || Unit.disabled) return;
        following = null;
        heading = slide = raisedFor = holdUntil = 0f;
        fold = 90f;
        NativeAccess.Set(Head,"traverseAngle",0f);
        NativeAccess.Set(Head,"elevationAngle",0f);
        Head.transform.localRotation = Guns.localRotation = Optic.localRotation = Quaternion.identity;
        Spin.localRotation = Quaternion.identity;
        Fold.localRotation = Quaternion.Euler(-fold,0,0);
        Whips.localRotation = Quaternion.Euler(fold,0,0);
        Lock[0].localPosition = Lock[1].localPosition = Vector3.zero;
        LiftRack(0f);
        RefreshSensors();
    }

    private void FixedUpdate()
    {
        if (!Head || Unit.disabled) return;
        Optic.localRotation=Guns.localRotation;
        bool parked = Stowed(Head);
        RefreshSensors();
        Animate(parked, Time.fixedDeltaTime);
        UpdateCaps();
    }

    private void RefreshSensors()
    {
        if (!Ready)
        {
            if (!muted)
            {
                resumeRadar = Search && Search.activated;
                resumeOptical = Optical && Optical.activated;
                muted = true;
            }
            if (Search) Search.activated = false;
            if (Optical) Optical.activated = false;
        }
        else if (muted)
        {
            if (Search && Search.IsOperational()) Search.activated = resumeRadar;
            if (Optical && Optical.IsOperational()) Optical.activated = resumeOptical;
            muted = false;
        }
    }

    private void Animate(bool parked, float dt)
    {
        // The lock keys have to clear the fold shaft before it turns. Stop search
        // in line with the hull before retracting the keys.
        if (parked)
            heading = Mathf.MoveTowardsAngle(heading, 0, 180f*dt);
        Spin.localRotation = Quaternion.Euler(0,heading,0);
        float goal = parked ? 90f : 0f;
        if (Mathf.Abs(Mathf.DeltaAngle(heading,0)) < .01f || (!parked && fold != 0f))
        {
            slide = Mathf.MoveTowards(slide, fold == goal ? 0f : Travel, dt*.48f);
            if (slide == Travel) fold = Mathf.MoveTowards(fold, goal, 60f*dt);
            Fold.localRotation = Quaternion.Euler(-fold,0,0);
            Whips.localRotation = Quaternion.Euler(fold,0,0);
            Lock[0].localPosition = Vector3.left*slide;
            Lock[1].localPosition = Vector3.right*slide;
        }
        Unit target = Head.GetTarget();
        bool tracking = Ready && target && !target.disabled && Launcher.ammo>0 &&
                        Head.GetWeaponStation()?.WeaponInfo == Round.Info;
        bool changed = tracking && following != target;
        following = tracking ? target : null;
        if (changed)
        {
            raisedFor = 0f;
            settleUntil = Time.time + Engagement.SettleSeconds;
        }
        if (tracking) holdUntil = Time.time + 1.6f;
        float angle = tracking ? motion.Follow(Elevation(target),dt,changed) :
            !parked && holdUntil>Time.time ? lift : 0f;
        if (angle != lift) LiftRack(Mathf.MoveTowards(lift,angle,36f*dt));
        raisedFor = tracking && Mathf.Abs(lift-angle)<.30f ? raisedFor+dt : 0f;
    }

    internal void UpdateCaps()
    {
        int loaded = Launcher.ammo;
        if (loaded == previous) return;
        if (loaded < previous) settleUntil = 0f;
        previous = loaded;
        for (int i=0; i<Caps.Length; ++i) Caps[i].SetActive(i >= Caps.Length - loaded);
    }

    private void LiftRack(float angle)
    {
        lift = angle;
        var q = Rack.localRotation = Quaternion.Euler(-angle,0,0);
        for (int i=0;i<2;i++)
        {
            var anchor = Barrel[i].localPosition;
            var end = Rack.localPosition + q*(Top[i]-Rack.localPosition);
            var swing = Quaternion.FromToRotation(Top[i]-anchor,end-anchor);
            Barrel[i].localRotation = swing;
            Rod[i].localRotation = swing;
            Rod[i].localPosition = end;
        }
    }
}
