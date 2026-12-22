using System;
using System.Collections.Generic;
using UnityEngine;

namespace LocalStormguard;

// One stock JammingPod effect, supplied by the deployed T9K49. GroundVehicle
// has no aircraft power bus or held fire input. The game owns every receiver.
internal sealed class StaticEW : MonoBehaviour
{
    [SerializeField] SupportVehicle rig;
    [SerializeField] UnitPart head;
    [SerializeField] Transform antenna;
    [SerializeField] AnimationCurve falloff;
    [SerializeField] float reach;
    readonly List<TrackingInfo> contacts = new();
    float lastTick;

    internal static void Attach(Encyclopedia enc, SupportVehicle rig, Transform antenna, UnitPart head)
    {
        if (!rig || !antenna || !head) throw new InvalidOperationException("Incomplete T9K49 installation");
        foreach (var mount in enc.weaponMounts)
        {
            if (!mount || mount.jsonKey != "JammingPod1" || !mount.prefab) continue;
            var pod = mount.prefab.GetComponentInChildren<JammingPod>(true);
            if (!pod || !(NativeAccess.Get(pod,"rangeFalloff") is AnimationCurve curve) ||
                curve.length < 2 || !(curve[curve.length-1].time > 0f)) break;
            var ew = rig.gameObject.AddComponent<StaticEW>();
            ew.rig = rig;
            ew.antenna = antenna;
            ew.head = head;
            ew.falloff = (AnimationCurve)NativeAccess.CopyManaged(curve);
            ew.reach = curve[curve.length-1].time;
            return;
        }
        throw new InvalidOperationException("T9K49 needs the stock JammingPod1 range curve");
    }

    static bool Intact(UnitPart p) => p && p.hitPoints > 0f && !p.IsDetached();

    void OnEnable() => lastTick = Time.timeSinceLevelLoad;

    void FixedUpdate()
    {
        float now = Time.timeSinceLevelLoad;
        if (now-lastTick <= .2f) return;
        lastTick = now;
        if (!rig || !rig.isActiveAndEnabled || !rig.EWReady || !antenna ||
            !Intact(rig.Housing) || !Intact(head)) return;
        var host = rig.Vehicle;
        if (!host || !host.isActiveAndEnabled || host.disabled || !host.IsServer ||
            !host.NetworknetworkStationary || !host.NetworkHQ ||
            (GameManager.gameState != GameState.SinglePlayer && GameManager.gameState != GameState.Multiplayer)) return;

        var hq = host.NetworkHQ;
        hq.GetTargetsWithinRange(contacts, antenna, reach, false);
        Unit best = null;
        float nearest = float.PositiveInfinity;
        var origin = antenna.position;
        foreach (var track in contacts)
        {
            // The native range query alone can retain a last known position.
            if (!track.Observed() || !track.TryGetUnit(out var t) || !t || t.disabled || track.id != t.persistentID ||
                !t.isActiveAndEnabled || !t.NetworkHQ || t.NetworkHQ == hq) continue;
            Vector3 aim;
            if (t is Missile m)
            {
                if (!m.targetID.IsValid || !UnitRegistry.TryGetUnit(m.targetID, out Unit defended) ||
                    !defended || defended.disabled || !defended.isActiveAndEnabled ||
                    defended is Missile || defended.NetworkHQ != hq ||
                    !m.CheckIsTarget(defended) || m.MissedTarget() ||
                    !(m.TryGetComponent<ARHSeeker>(out _) || m.TryGetComponent<SARHSeeker>(out _))) continue;
                aim = m.transform.position;
            }
            else
            {
                if (!(t is Aircraft) || best is Missile || !(t.radar is Radar radar) || !radar ||
                    radar.GetAttachedUnit() != t || !radar.activated || !radar.IsOperational()) continue;
                var point = radar.GetScanPoint();
                if (!point) continue;
                aim = point.position;
            }
            float d2 = (t.transform.position-origin).sqrMagnitude;
            if ((best is Missile) == (t is Missile) && d2 >= nearest) continue;
            if (Physics.Linecast(origin, aim, PhysicsLayers.StaticsMask)) continue;
            best = t;
            nearest = d2;
        }
        contacts.Clear();
        if (!best || !hq.IsTargetBeingTracked(best)) return;
        float amount = falloff.Evaluate(Mathf.Sqrt(nearest));
        if (amount > 0f) best.Jam(new Unit.JamEventArgs { jammingUnit = host, jamAmount = amount });
    }
}
