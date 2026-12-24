using HarmonyLib;
using UnityEngine;

namespace LocalT9K45;

// Read the native solution once. Re-running AimSolver would also advance its
// smoothing history. The fire and guidance paths never create test bullets.
internal static class Clearance
{
    private static readonly AccessTools.FieldRef<Turret,Vector3> Aim =
        AccessTools.FieldRefAccess<Turret,Vector3>("aimVector");

    internal static bool Visible(Vector3 from,Unit target) =>
        Clear(from,target.transform.position,target);

    private static bool Clear(Vector3 from,Vector3 end,Unit target)
    {
        if(!Physics.Linecast(from,end,out var hit,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))
            return true;
        // Fixed installations may supply their own static colliders.
        return hit.collider.GetComponentInParent<Unit>()==target;
    }

    // Both fire hooks run synchronously on the simulation thread. Grow the
    // shared buffer only if a crowded path could have truncated the results.
    private static Collider[] contacts=new Collider[512];
    private static bool FriendlyClear(Unit owner,Vector3 start,Vector3 target)
    {
        var hq=owner.NetworkHQ;
        var offset=target-start;
        float range=offset.magnitude;
        if(!hq || range<=0f)return false;
        var end=start+offset*(ClearancePolicy.PathLength(range)/range);
        int count;
        while((count=Physics.OverlapCapsuleNonAlloc(start,end,ClearancePolicy.QueryRadius,
            contacts,PhysicsLayers.OnlySolid,QueryTriggerInteraction.Collide))==contacts.Length)
            contacts=new Collider[contacts.Length*2];

        bool clear=true;
        for(int i=0;i<count;i++)
        {
            var hit=contacts[i];
            // BulletSim resolves damageable parts directly. Some solid hull
            // and building colliders instead belong to a parent Unit.
            Unit unit=hit.TryGetComponent<IDamageable>(out var part) ? part.GetUnit() : null;
            if(!unit)unit=hit.GetComponentInParent<Unit>();
            if(!unit || unit==owner || unit.NetworkHQ!=hq ||
               (unit is Missile round && round.owner==owner))continue;
            clear=false;
            break;
        }
        System.Array.Clear(contacts,0,count);
        return clear;
    }

    internal static bool Rail(Unit owner,Transform cell,Unit target)
    {
        if(!cell || !target || target.disabled)return false;
        var start=cell.position;
        var distance=Vector3.Distance(start,target.transform.position);
        // Keep the game's 200 m forward clearance, but at the actual raised tube.
        return Visible(start,target) && Clear(start,start+cell.forward*Mathf.Min(distance,200f),target)
            && FriendlyClear(owner,start,target.transform.position);
    }

    private static bool GunClear(Gun gun,T45Rig rig,Transform[] muzzles,float speed)
    {
        var turret=rig.Head;
        var target=turret.GetTarget();
        if(!rig.Ready || !target || target.disabled || !target.NetworkHQ ||
           target.NetworkHQ==rig.Unit.NetworkHQ || turret.GetWeaponStation()?.WeaponInfo!=gun.info ||
           !muzzles[0] || !muzzles[1] || speed<=0)return false;
        var aim=Aim(turret);
        var predicted=gun.transform.position+aim;
        var range=gun.info.targetRequirements.maxRange;
        if(aim.sqrMagnitude<1f || (target.transform.position-gun.transform.position).sqrMagnitude>=range*range)
            return false;
        var inherited=gun.velocityInherit ? gun.velocityInherit.linearVelocity : Vector3.zero;
        foreach(var muzzle in muzzles)
        {
            var start=muzzle.position;
            if(!Visible(start,target) || !Clear(start,predicted,target) ||
               !FriendlyClear(rig.Unit,start,target.transform.position) ||
               ((predicted-target.transform.position).sqrMagnitude>1f && !FriendlyClear(rig.Unit,start,predicted)))return false;
            // A straight cast to the elevated aim marker can miss a ridge
            // underneath it. Check the nominal BulletSim path as well.
            if(!ClearArc(start,muzzle.forward,inherited,speed,gun.info,predicted,target))return false;
        }
        return true;
    }

    private static bool ClearArc(Vector3 start,Vector3 forward,Vector3 inherited,float speed,
        WeaponInfo info,Vector3 predicted,Unit target)
    {
        float remaining=Vector3.Dot(predicted-start,forward);
        if(remaining<=0f)return false;
        var point=start;
        var velocity=forward*speed+inherited;
        float dt=Time.fixedDeltaTime;
        // Use BulletSim's fixed step. Combine adjacent ticks into short casts
        // and clip the last segment to the lead point's depth.
        for(int i=0;i<128;i++)
        {
            var before=point;
            for(int j=0;j<6;j++)
            {
                velocity.y-=9.81f*dt*info.gravMult;
                velocity-=velocity.magnitude*velocity*(info.dragCoef*dt/info.muzzleVelocity);
                var step=velocity*dt;
                float advance=Vector3.Dot(forward,step);
                if(advance<=0f)return false;
                if(advance>=remaining)return Clear(before,point+step*(remaining/advance),target);
                point+=step;
                remaining-=advance;
            }
            if(!Clear(before,point,target))return false;
        }
        return false;
    }

    [HarmonyPatch(typeof(Gun),"FixedUpdate")]
    private static class CheckBurst
    {
        private static void Prefix(Gun __instance,Transform[] ___muzzles,float ___muzzleVelocity,
            ref int ___ticksSinceTriggerPull,int ___bulletsLoaded)
        {
            if(___ticksSinceTriggerPull>=2 || ___bulletsLoaded<=0 ||
               !Vehicle.Cannon || __instance.info!=Vehicle.Cannon ||
               !__instance.attachedUnit || !__instance.attachedUnit.LocalSim)return;
            var rig=__instance.attachedUnit.GetComponent<T45Rig>();
            // Release the trigger before Gun.FixedUpdate consumes a queued shot.
            // Run the original method so that reloads and sound still advance.
            if(rig && !GunClear(__instance,rig,___muzzles,___muzzleVelocity))___ticksSinceTriggerPull=2;
        }
    }
}
