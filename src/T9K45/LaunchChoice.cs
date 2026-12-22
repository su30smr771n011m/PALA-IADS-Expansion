using UnityEngine;

namespace LocalT9K45;

// A game AI spending decision only. Never edit the tracker or an in-flight round.
internal static class LaunchChoice
{
    // An optimistic window from the stock-map trials. Allow an earlier meeting
    // than observed (5.4s at 5.7km, 7.7s at 7.5km and 16-18s at 22km).
    internal static float Window(float distance) =>
        distance<7500f ? Mathf.Lerp(1f,6.3f,distance/7500f) :
        Mathf.Lerp(6.3f,19f,(distance-7500f)/22500f);

    internal static string Screen(bool self,float distance,float across,float opening,float allySeconds)
    {
        if(self)return null;
        float window=Window(distance);
        // Leave room for hits beyond the displayed range. An aircraft near
        // the edge on an inbound or shallow crossing course stays eligible.
        float forward=distance+opening*window;
        float side=across*window;
        float reach=Round.Range*1.10f;
        if(forward>0f && forward*forward+side*side>reach*reach)return "leaving_range";
        if(allySeconds<window*.78f)return "too_late";
        // A rapid change of bearing is costly in this game's ACLOS mode.
        // Protect straight approaches and ordinary aircraft crossings. At
        // 22km the observed successful 450m/s pass falls well inside 30 deg.
        if(across>300f && side>Mathf.Max(0f,forward)*.57735027f)return "wide_crossing";
        return null;
    }

    internal static bool Allow(Unit owner,Unit target)
    {
        if(!owner || !target || !target.rb)return true;
        var threat=target as Missile;
        bool self=threat && threat.targetID==owner.persistentID;
        var line=target.transform.position-owner.transform.position;
        float distance=line.magnitude;
        if(distance<1f)return true;
        var velocity=target.rb.linearVelocity;
        float allySeconds=float.PositiveInfinity;
        if(threat && !self && threat.targetID.TryGetUnit(out var ally) && ally && !ally.disabled &&
            ally.NetworkHQ && ally.NetworkHQ==owner.NetworkHQ)
        {
            var course=ally.transform.position-target.transform.position;
            // The donor ejects vertically. Initial speed alone made a fast
            // crossing RAM-45 look stationary. Use CombatAI's own speed hint
            // for powered threats with a known friendly destination.
            var info=threat.GetWeaponInfo();
            float native=info && (threat.GetRemainingBurnTime()>0f || threat.timeSinceSpawn<threat.GetTotalBurnTime()) ? .67f*info.GetMaxSpeed() : 0f;
            if(native>velocity.magnitude && course.sqrMagnitude>1f)
                velocity=course.normalized*native;
            float closing=Vector3.Dot(velocity-(ally.rb?ally.rb.linearVelocity:Vector3.zero),course.normalized);
            if(closing>1f)allySeconds=course.magnitude/closing;
        }
        if(owner.rb)velocity-=owner.rb.linearVelocity;
        var direction=line/distance;
        float outward=Vector3.Dot(velocity,direction);
        float crossing=(velocity-outward*direction).magnitude;
        string reason=Screen(self,distance,crossing,outward,allySeconds);
        if(reason==null)return true;
        return false;
    }
}
