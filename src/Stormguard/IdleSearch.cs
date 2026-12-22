using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace LocalStormguard;

// Local formation advice for idle turrets. The stock scanner is still
// responsible for all returns. No enemy or target list is read here.
internal sealed class IdleSearch
{
    static readonly List<IdleSearch> roster=new();
    static readonly List<IdleSearch> group=new();
    static readonly AccessTools.FieldRef<Turret,bool> manual,stowed,disabled;
    static float next,previous;
    static bool warned;
    readonly GroundVehicle owner;
    readonly StormguardRig guard;
    readonly HeavyRig director;
    readonly Radar scanner;
    FireControl relay;
    float center;
    int count;
    bool eligible;

    static IdleSearch()
    {
        try {
            manual=AccessTools.FieldRefAccess<Turret,bool>("manual");
            stowed=AccessTools.FieldRefAccess<Turret,bool>("stowed");
            disabled=AccessTools.FieldRefAccess<Turret,bool>("disabled");
        } catch(System.Exception e){ Warn(e); }
    }
    static void Warn(System.Exception e)
    {
        if(warned)return;
        warned=true;
        Plugin.Log?.LogWarning("Idle search using individual scan. "+e.Message);
    }

    internal IdleSearch(GroundVehicle vehicle, Radar radar, StormguardRig storm=null, HeavyRig heavy=null)
    {
        owner=vehicle; scanner=radar; guard=storm; director=heavy;
        roster.Add(this);
        next=0;
    }
    internal void Remove(){roster.Remove(this);next=0;}

    internal static bool PlayerOrStowed(Turret t)
    {
        try { return t && ((manual!=null && manual(t)) || (stowed!=null && stowed(t)) ||
                           (disabled!=null && disabled(t))); }
        catch(System.Exception e){ Warn(e);return false; }
    }
    bool Available()
    {
        if(!owner || !owner.NetworkHQ || !owner.isActiveAndEnabled || owner.disabled ||
           !scanner || !scanner.activated || !scanner.IsOperational() || scanner.IsJammed())return false;
        if(guard) return guard.Searching && !PlayerOrStowed(guard.Turret);
        return director && director.Searching;
    }
    bool Joins(IdleSearch other)
    {
        if(!other.eligible || other.count!=0 || (bool)guard!=(bool)other.guard ||
           owner.NetworkHQ!=other.owner.NetworkHQ || relay!=other.relay)return false;
        // One actual cabin may join separated trucks. Without a cabin,
        // require every member to be in range of every peer, no daisy chains.
        if(relay)return true;
        foreach(var peer in group)
            if((peer.owner.transform.position-other.owner.transform.position).sqrMagnitude>90000f)return false;
        return true;
    }

    static void Refresh(float now)
    {
        if(now>=previous && now<next)return;
        previous=now; next=now+.5f;
        foreach(var s in roster){
            s.count=0; s.eligible=false; s.relay=null;
            try {
                if(!s.Available())continue;
                s.eligible=true;
                s.relay=RelayCoordination.NearbyRelay(s.owner);
            } catch(System.Exception e){ Warn(e); }
        }
        foreach(var s in roster){
            if(!s.eligible || s.count!=0)continue;
            group.Clear();
            group.Add(s);
            foreach(var other in roster)
                if(other!=s && s.Joins(other))group.Add(other);
            var lead=s.relay?s.relay.transform:s.owner.transform;
            float course=lead.eulerAngles.y;
            for(int i=0;i<group.Count;i++){
                var peer=group[i];
                peer.count=group.Count;
                peer.center=course+i*(360f/group.Count);
            }
        }
        group.Clear();
    }

    internal static float WorldYaw(float center,int count,float now)
    {
        // At level flight the narrower projected cone is approximately
        // 104 degrees across. Leave a small overlap on each return pass.
        float extent=Mathf.Max(10f,180f/count-42f);
        return center+extent*Mathf.Sin(now*(2f*Mathf.PI/16f));
    }
    internal bool Heading(out float local)
    {
        local=0;
        try{
            Refresh(Time.time);
            if(count<2 || !owner)return false;
            var horizontal=Quaternion.Euler(0,WorldYaw(center,count,Time.time),0)*Vector3.forward;
            var dir=owner.transform.InverseTransformDirection(horizontal);
            local=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            return true;
        }catch(System.Exception e){Warn(e);return false;}
    }
}
