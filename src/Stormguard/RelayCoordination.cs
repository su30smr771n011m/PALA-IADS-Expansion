using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

// The native MSV subscribes searchForRadar turrets by replacing their radar.
// The PALA turrets must keep their own sensors, station choice, aim and launch
// gates. Share just their intentions and confirmed departures through Relay.
public static class RelayCoordination
{
    private const float LinkRange = 300f; // Turret.SearchForRadar
    internal const float Fresh = 4f;        // TrackingInfo.Observed
    private const float Weight = 2f;
    private const float Decision = 1f;
    // The cabin is optional. A missing component or a stale subscription
    // must leave the game's local decision and firing path untouched.
    private static bool warned;
    private static void Fault(System.Exception error)
    {
        if (warned) return;
        warned = true;
        Plugin.Log?.LogWarning("Relay advisory unavailable. Using local decisions. "+error.Message);
    }
    private static readonly AccessTools.FieldRef<FactionHQ,List<FireControl>> Controllers;
    private static readonly AccessTools.FieldRef<FireControl,Unit> Host;
    private static readonly AccessTools.FieldRef<Turret,bool> Manual,Stowed;
    static RelayCoordination()
    {
        try {
            Host=AccessTools.FieldRefAccess<FireControl,Unit>("attachedUnit");
            Manual=AccessTools.FieldRefAccess<Turret,bool>("manual");
            Stowed=AccessTools.FieldRefAccess<Turret,bool>("stowed");
            Controllers=AccessTools.FieldRefAccess<FactionHQ,List<FireControl>>("fireControls");
        } catch(System.Exception error) { Fault(error); }
    }

    // The faction owns the records, so a second Relay can cover a loss.
    // Weak keys release them on mission teardown. No target record is created
    // in the game, and no attacker counters or guidance state are changed.
    private static readonly ConditionalWeakTable<FactionHQ,Board> Boards = new();
    internal static int Assignments, Weighted, Diverted, Launches, Holds;

    internal static bool Shooter(Unit unit)
    {
        if (!(unit is GroundVehicle) || !unit || !unit.definition) return false;
        switch (unit.definition.jsonKey)
        {
            case Stormguard.ModernKey:
            case Stormguard.Key:
            case Stormguard.TelKey:
            case "local_t9k45":
                return unit.isActiveAndEnabled && !unit.disabled && unit.NetworkHQ && unit.IsServer && unit.LocalSim;
            default:
                return false;
        }
    }

    internal static FireControl FindRelay(Unit shooter)
    {
        if (!Shooter(shooter)) return null;
        return NearbyRelay(shooter);
    }

    private static bool ReadyCabin(FireControl fc, FactionHQ hq)
    {
        if (!fc || !fc.isActiveAndEnabled || Host==null) return false;
        var host = Host(fc);
        return host && host.definition && host.definition.jsonKey == "local_t9k44" &&
               host.NetworkHQ == hq && !host.disabled && host.isActiveAndEnabled &&
               SupportVehicle.IsReady(host);
    }

    // A second, nearer Relay must not mask an existing link. Require one
    // deployed cabin in reach of both endpoints. Never chain controllers.
    internal static bool CanCue(Unit receiver, Unit source)
    {
        if (!receiver || !source || !receiver.NetworkHQ || source.NetworkHQ != receiver.NetworkHQ)
            return false;
        var a = receiver.transform.position;
        var b = source.transform.position;
        const float limit = LinkRange * LinkRange;
        if ((a - b).sqrMagnitude <= limit) return true;
        return CommonCabin(receiver,source);
    }

    internal static bool Shared(Unit receiver,Unit source)
    {
        if(!receiver || !source || !receiver.NetworkHQ || receiver.NetworkHQ!=source.NetworkHQ)return false;
        try { return CommonCabin(receiver,source); }
        catch(System.Exception e){Fault(e);return false;}
    }

    private static bool CommonCabin(Unit receiver,Unit source)
    {
        var hq=receiver.NetworkHQ;
        var list=Controllers?.Invoke(hq);
        if(list==null)return false;
        var a=receiver.transform.position;
        var b=source.transform.position;
        const float limit=LinkRange*LinkRange;
        foreach (var fc in list)
        {
            if (!ReadyCabin(fc, hq)) continue;
            var at = fc.transform.position;
            if ((at - a).sqrMagnitude < limit && (at - b).sqrMagnitude < limit) return true;
        }
        return false;
    }

    // A handoff needs a single live cabin covering the release point,
    // the original set's position at launch and the receiving radar now.
    // Capture the fixed positions so a destroyed set cannot invalidate a
    // legitimate handoff or extend its reach by moving.
    internal static bool Routes(FactionHQ hq,GlobalPosition launch,GlobalPosition origin,Unit receiver)
    {
        if (!hq || !receiver || receiver.disabled || receiver.NetworkHQ!=hq) return false;
        try {
            const float limit=LinkRange*LinkRange;
            var list=Controllers?.Invoke(hq);
            if(list==null)return false;
            var dest=receiver.GlobalPosition();
            foreach(var fc in list){
                if(!ReadyCabin(fc,hq))continue;
                var at=fc.transform.GlobalPosition();
                if((at-launch).sqrMagnitude<limit && (at-origin).sqrMagnitude<limit &&
                   (at-dest).sqrMagnitude<limit)return true;
            }
        } catch(System.Exception e){Fault(e);}
        return false;
    }

    internal static FireControl NearbyRelay(Unit shooter)
    {
        if(!shooter || !shooter.NetworkHQ)return null;
        var hq = shooter.NetworkHQ;
        var at = shooter.GlobalPosition();
        float range = LinkRange;
        FireControl best = null;
        // TryGetFireControl chooses only the nearest MSV or Relay. A stock
        // MSV next door must not hide a second, in-range Relay.
        var list=Controllers?.Invoke(hq);
        if(list==null)return null;
        foreach (var fc in list)
        {
            if (!ReadyCabin(fc, hq)) continue;
            var pos = fc.transform.GlobalPosition();
            if (!FastMath.InRange(at,pos,range)) continue;
            best = fc;
            range = FastMath.Distance(at,pos);
        }
        return best;
    }

    private static bool LinkedContact(Unit shooter, Unit target, out Board board)
    {
        board = null;
        if (!(target is Aircraft || target is Missile) || !target || !target.definition || target.disabled ||
            !Shooter(shooter) || !target.NetworkHQ || target.NetworkHQ == shooter.NetworkHQ ||
            Manual==null || Stowed==null ||
            (target is Missile inbound && inbound.targetID == shooter.persistentID)) return false;
        var hq = shooter.NetworkHQ;
        var track = hq.GetTrackingData(target.persistentID);
        if (track == null || !track.Observed() || !track.TryGetUnit(out var actual) || actual!=target || !FindRelay(shooter)) return false;
        board = Boards.GetOrCreateValue(hq);
        return true;
    }

    // Only completed departures count. Always remember the firing unit's
    // own shots. Access to a peer's shots depends on a live common Relay now.
    public static bool Full(Unit owner, Unit target, Missile except = null)
    {
        if (!(target is Aircraft) || !target || target.disabled || !Shooter(owner)) return false;
        try {
            return Boards.TryGetValue(owner.NetworkHQ,out var b) && b.AtLimit(owner,target,except);
        } catch(System.Exception error) { Fault(error); return false; }
    }

    // Borrow only the bearing of an already observed report. This deliberately
    // does not touch Turret.target, native attack scores or the launch cap.
    internal static bool SupportPoint(GroundVehicle owner, out GlobalPosition point)
    {
        point = default;
        if (!Shooter(owner)) return false;
        try {
            return Boards.TryGetValue(owner.NetworkHQ,out var board) && board.Look(owner,out point);
        } catch(System.Exception error) { Fault(error); return false; }
    }

    private sealed class Board
    {
        private readonly List<(Turret head, Unit target, float until)> aims = new();
        private readonly List<(Missile round, float born)> shots = new();

        internal void Trim()
        {
            float now = Time.timeSinceLevelLoad;
            for (int i = aims.Count - 1; i >= 0; i--)
            {
                var a = aims[i];
                if (a.until <= now || !a.head || !a.target || a.target.disabled || a.head.GetTarget() != a.target)
                    aims.RemoveAt(i);
            }
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                if (now < s.born || !s.round || s.round.disabled ||
                    !s.round.isActiveAndEnabled || !s.round.owner || s.round.owner.disabled)
                    shots.RemoveAt(i);
            }
        }

        internal void Assign(Turret head, Unit target)
        {
            Trim();
            for (int i = aims.Count - 1; i >= 0; i--)
                if (aims[i].head == head) aims.RemoveAt(i);
            aims.Add((head, target, Time.timeSinceLevelLoad + Decision));
            Assignments++;
        }

        internal void Launched(Missile round)
        {
            Trim();
            for(int i=0;i<shots.Count;i++) if(shots[i].round==round)return;
            shots.Add((round, Time.timeSinceLevelLoad));
            Launches++;
        }

        private static bool Peer(Unit owner, Unit other) =>
            other && other != owner && owner.NetworkHQ == other.NetworkHQ && Shooter(other) && CommonCabin(owner,other);

        private static bool Live(Missile round,Unit candidate)
        {
            if (!candidate || candidate.disabled || round.targetID != candidate.persistentID ||
                !round.targetID.TryGetUnit(out var target) || target != candidate) return false;
            // A command or SARH loss clears targetID or enters activeSearch.
            // RAM-68 keeps the original ID even while searching from memory.
            if (candidate is Aircraft && round.TryGetComponent<WardErGuidance>(out var ward))
                return ward.Tracking;
            return !(candidate is Aircraft) || round.seekerMode!=Missile.SeekerMode.activeSearch;
        }

        internal bool Look(Unit owner,out GlobalPosition point)
        {
            point = default;
            Trim();
            // Prefer the last departure. Never turn a peer's shot into a
            // local task, or a connected link into a new sensor observation.
            for (int i=shots.Count-1;i>=0;--i) {
                var m=shots[i].round;
                if (m.owner!=owner || m.NetworkHQ!=owner.NetworkHQ || !m.LocalSim ||
                    !m.TryGetComponent<WardErGuidance>(out var guide) || !guide.LinkLive ||
                    guide.Mode!=WardErGuidance.TrackMode.Datalink || m.targetID.NotValid ||
                    !owner.NetworkHQ.trackingDatabase.TryGetValue(m.targetID,out var report) ||
                    report==null || !report.Observed() || !report.TryGetUnit(out var contact) ||
                    !contact || contact.disabled || contact.NetworkHQ==owner.NetworkHQ ||
                    contact.persistentID!=m.targetID) continue;
                point=report.lastKnownPosition;
                return true;
            }
            return false;
        }

        internal bool AtLimit(Unit owner,Unit candidate,Missile except)
        {
            Trim();
            int count=0;
            foreach(var s in shots) {
                if(s.round==except || !Live(s.round,candidate))continue;
                if((s.round.owner==owner || Peer(owner,s.round.owner)) &&
                    BalanceRules.Full(candidate is Aircraft,++count))return true;
            }
            return false;
        }

        // Keep the first tick unconditional. Afterwards a distant incoming
        // weapon needs an actual peer lock, with a full observed-contact
        // window and one controller tick left for a local retry.
        private static bool Confirmed(Unit owner, Missile inbound, Missile peer)
        {
            if (peer.seekerMode != Missile.SeekerMode.activeLock || !(inbound.speed > 0f)) return false;
            var track = owner.NetworkHQ.GetTrackingData(inbound.persistentID);
            return track != null && !FastMath.InRange(owner.GlobalPosition(),track.lastKnownPosition,
                (Fresh + Decision) * inbound.speed + 2f * LinkRange);
        }

        internal bool Covered(Unit owner, Unit candidate)
        {
            Trim();
            // A turning gun, stalled rack or empty launcher is not a shot.
            var incoming=candidate as Missile;
            if(!incoming) foreach (var a in aims)
            {
                if (a.target != candidate || !a.head.isActiveAndEnabled || Stowed(a.head) || Manual(a.head)) continue;
                var station = a.head.GetWeaponStation();
                if (station != null && station.WeaponInfo && !station.WeaponInfo.gun &&
                    station.Ammo > 0 && !station.Reloading && Peer(owner,a.head.GetAttachedUnit()))
                    return true;
            }
            foreach (var s in shots)
                if (Live(s.round,candidate) && (!incoming || (Time.timeSinceLevelLoad < s.born + Fresh &&
                    (Time.timeSinceLevelLoad < s.born + Decision || Confirmed(owner,incoming,s.round)))) &&
                    Peer(owner,s.round.owner)) return true;
            return false;
        }

        internal bool Hold(Unit owner, Unit candidate, WeaponInfo info)
        {
            Trim();
            int count = 0;
            foreach (var s in shots)
            {
                if (Time.timeSinceLevelLoad >= s.born + Fresh ||
                    !Live(s.round,candidate) || !Peer(owner,s.round.owner)) continue;
                // Stagger simultaneous attempts for one controller tick.
                // Beyond it, defer only if peers have met the game's own
                // demand for this contact, for at most one observation window.
                if (Time.timeSinceLevelLoad < s.born + Decision) return true;
                if (candidate is Missile inbound)
                {
                    if (!Confirmed(owner,inbound,s.round)) continue;
                    // CombatAI.LookForMissileTargets floors demand, minimum one.
                    if (++count >= Mathf.FloorToInt(info.CalcAttacksNeeded(candidate))) return true;
                }
                else if (candidate is not Aircraft && ++count >= info.CalcAttacksNeeded(candidate)) return true;
            }
            return false;
        }
    }

    // Scale the comparison threshold during this candidate only. This also
    // wraps Thunderclap's replacement scorer. A sole candidate can still win.
    [HarmonyPatch(typeof(Turret), "AssessTargetPriority")]
    private static class Assess
    {
        [HarmonyPriority(Priority.First), HarmonyBefore("local.t9k45")]
        private static bool Prefix(Unit ___attachedUnit, Unit targetCandidate, bool ___manual,
            bool ___stowed, ref float priorityThreshold, out bool __state)
        {
            __state=false;
            if (___manual || ___stowed || !Shooter(___attachedUnit)) return true;
            // The mixed 45 station applies this to the missile score alone.
            if (___attachedUnit.definition.jsonKey!="local_t9k45" &&
                (StrikeReport.Pending(___attachedUnit,targetCandidate) || Full(___attachedUnit,targetCandidate)))return false;
            try {
                __state = LinkedContact(___attachedUnit,targetCandidate,out var board) &&
                    board.Covered(___attachedUnit,targetCandidate);
            } catch (System.Exception e) { Fault(e); return true; }
            if (__state) { priorityThreshold *= Weight; Weighted++; }
            return true;
        }

        private static void Postfix(bool __state, ref float priorityThreshold)
        {
            if (__state) priorityThreshold /= Weight;
        }
    }

    [HarmonyPatch(typeof(Turret), "ChooseTarget")]
    private static class Chosen
    {
        private static void Prefix(Turret __instance, out Unit __state) =>
            __state = __instance ? __instance.GetTarget() : null;

        private static void Postfix(Turret __instance, Unit __state, bool ___manual, bool ___stowed, bool ___disabled)
        {
            if (!__instance || ___manual || ___stowed || ___disabled) return;
            var owner = __instance.GetAttachedUnit();
            if (!Shooter(owner)) return;
            try {
                var target = __instance.GetTarget();
                if (!LinkedContact(owner,target,out var board)) return;
                if (__state && __state != target && board.Covered(owner,__state) && !board.Covered(owner,target))
                    Diverted++;
                board.Assign(__instance,target);
            } catch (System.Exception e) { Fault(e); }
        }
    }

    // A request held by a door, rack or local interlock is not a launch.
    [HarmonyPatch(typeof(Missile), "StartMissile")]
    private static class Departed
    {
        private static void Postfix(Missile __instance)
        {
            if (!__instance || !Shooter(__instance.owner)) return;
            try {
                Boards.GetOrCreateValue(__instance.owner.NetworkHQ).Launched(__instance);
            } catch (System.Exception e) { Fault(e); }
        }
    }

    [HarmonyPatch(typeof(WeaponStation), nameof(WeaponStation.Fire), new[]{typeof(Unit),typeof(Unit)})]
    private static class Deconflict
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(WeaponStation __instance, Unit owner, Unit target)
        {
            if (!Shooter(owner) || __instance==null || !__instance.WeaponInfo || __instance.WeaponInfo.gun) return true;
            try {
                if(Manual==null || Stowed==null)return true;
                var head = __instance.GetTurret();
                if (!head || head.GetAttachedUnit() != owner || head.GetTarget() != target || Manual(head) ||
                    Stowed(head) || !head.isActiveAndEnabled) return true;
                if (!Full(owner,target) && !StrikeReport.Pending(owner,target) &&
                    (!LinkedContact(owner,target,out var board) || !board.Hold(owner,target,__instance.WeaponInfo))) return true;
                Holds++;
                return false;
            } catch (System.Exception e) { Fault(e); return true; }
        }
    }
}
