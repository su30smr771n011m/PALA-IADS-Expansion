using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

// A near miss can detonate and send warnings without damaging anything.
// Only the game's positive net damage credit inside a missile damage call
// starts the observation window. This also covers the next fixed step, when
// Nuclear Option applies fragments separately from the detonation event.
public static class StrikeReport
{
    sealed class Receipt {
        internal Unit owner;
        internal PersistentID identity;
        internal float time;
    }
    static readonly ConditionalWeakTable<Aircraft,Receipt> recent=new();
    [ThreadStatic] static Unit current;
    internal static int Hits,Deferred;
    static bool warned;
    static void Fault(Exception e){
        if(!warned)Plugin.Log?.LogWarning("Hit report unavailable. Retaining local selection. "+e.Message);
        warned=true;
    }

    // Damage may synchronously trigger another explosion. Restore the
    // outer dealer even when a third-party handler throws.
    [HarmonyPatch(typeof(DamageEffects),nameof(DamageEffects.BlastFrag))]
    static class Fragments {
        static void Prefix(PersistentID __2,PersistentID __3,out Unit __state){
            __state=current;current=null;
            try {
                if(__3.IsValid && __2.TryGetUnit(out var u) && RelayCoordination.Shooter(u))current=u;
            } catch(Exception e){Fault(e);}
        }
        static void Finalizer(Unit __state){current=__state;}
    }
    [HarmonyPatch(typeof(Missile),"PenetrateObject")]
    static class Impact {
        static void Prefix(Missile __instance,out Unit __state){
            __state=current;current=null;
            try {
                if(__instance && RelayCoordination.Shooter(__instance.owner))current=__instance.owner;
            } catch(Exception e){Fault(e);}
        }
        static void Finalizer(Unit __state){current=__state;}
    }
    [HarmonyPatch(typeof(Unit),nameof(Unit.RecordDamage))]
    static class Damage {
        static void Postfix(Unit __instance,PersistentID __0,float __1){
            if(ReferenceEquals(current,null) || __instance is not Aircraft plane || !(__1>0f))return;
            try {
                if(!current || current.persistentID!=__0 || !plane || !plane.IsServer ||
                   !plane.NetworkHQ || plane.NetworkHQ==current.NetworkHQ)return;
                var r=recent.GetOrCreateValue(plane);
                if(r.owner!=current || Time.timeSinceLevelLoad-r.time>.15f)Hits++;
                r.owner=current;r.identity=plane.persistentID;r.time=Time.timeSinceLevelLoad;
            } catch(Exception e){Fault(e);}
        }
    }

    // One stock observation interval. Survivors become eligible again.
    // Sharing requires the same ready Relay as other joint fire decisions.
    public static bool Pending(Unit owner,Unit candidate){
        if(candidate is not Aircraft plane || !plane || !owner || !recent.TryGetValue(plane,out var r))return false;
        try {
            if(plane.persistentID!=r.identity || !r.owner || !owner.NetworkHQ ||
               owner.NetworkHQ!=r.owner.NetworkHQ || owner.NetworkHQ==plane.NetworkHQ)return false;
            float dt=Time.timeSinceLevelLoad-r.time;
            if(dt<0 || (dt>=RelayCoordination.Fresh&&!plane.HasEjected()))return false;
            if(owner!=r.owner && !RelayCoordination.Shared(owner,r.owner))return false;
            Deferred++;return true;
        }catch(Exception e){Fault(e);return false;}
    }
}
