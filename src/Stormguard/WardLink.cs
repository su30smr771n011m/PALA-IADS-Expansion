using System.Collections.Generic;
using UnityEngine;

namespace LocalStormguard;

// A faction contact can have any legitimate observer. Only our deployed
// vehicles may relay that report. A stale ID is never a replacement target.
internal sealed class WardLink
{
    internal static readonly HashSet<StormguardRig> Guards=new();
    internal static readonly HashSet<SupportVehicle> Cabins=new();
    static bool warned;
    internal static bool Connected(Missile m)
    {
        if(!m || !m.NetworkHQ)return false;
        try{
            foreach(var s in Guards){
                if(!s || !s.isActiveAndEnabled || !s.Vehicle || s.Vehicle.NetworkHQ!=m.NetworkHQ ||
                   s.Vehicle.disabled || !s.Vehicle.enabled || s.Deployment<.999f || !s.Mount ||
                   s.Mount.hitPoints<=0 || s.Mount.IsDetached() || !s.Turret || !s.Scanner)continue;
                var origin=s.Scanner.GetScanPoint();
                if(origin && TargetCalc.LineOfSight(origin,m.transform,0f))return true;
            }
            foreach(var c in Cabins){
                if(!c || !c.Vehicle || c.Vehicle.NetworkHQ!=m.NetworkHQ || !SupportVehicle.IsReady(c.Vehicle))continue;
                if(TargetCalc.LineOfSight(c.Cabin.transform,m.transform,0f))return true;
            }
        }catch(System.Exception e){
            if(!warned)Plugin.Log?.LogWarning("Ward link unavailable. Keeping last fix. "+e.Message);
            warned=true;
        }
        return false;
    }

    // Coalesce in-flight updates at the sampling rate and drain by source
    // timestamp. A one-second polling interval by itself can leak live data.
    const int Size=16;
    internal struct Fix {
        public GlobalPosition position;
        public Vector3 velocity;
        public float time, error;
        public bool warningOnly;
        public bool moving;
    }
    readonly Fix[] pending=new Fix[Size];
    int head,count;
    internal bool InTransit => count>0;
    Fix last;
    bool prior;
    public void Clear(){head=count=0;prior=false;}
    public void Queue(float now,float stamp,GlobalPosition position,float agl,bool warningOnly)
    {
        if(stamp>now || now-stamp>=4f || (prior && stamp<=last.time))return;
        // Estimate velocity from unperturbed positions. A sensor handoff
        // must not become an apparent acceleration of the contact.
        var fix=new Fix{position=position,time=stamp,warningOnly=warningOnly,
            error=WardErPolicy.LinkError(agl,warningOnly)};
        float dt=stamp-last.time;
        if(prior && dt>=.05f && dt<=BalanceRules.ScanSeconds+.15f){
            fix.moving=true;
            fix.velocity=Vector3.ClampMagnitude((position-last.position)/dt,3000f);
        }else if(prior && dt<.05f){
            fix.velocity=last.velocity;fix.moving=last.moving;
        }
        if(count==Size){head=(head+1)%Size;count--;}
        pending[(head+count)%Size]=fix;count++;
        last=fix;prior=true;
    }
    public bool Receive(float now,out Fix result)
    {
        result=default;
        bool have=false;
        while(count>0 && now-pending[head].time>=1f){
            result=pending[head];head=(head+1)%Size;count--;
            have=now-result.time<4f;
        }
        return have;
    }
}
