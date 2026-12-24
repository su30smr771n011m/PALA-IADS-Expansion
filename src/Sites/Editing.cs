using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NuclearOption.SavedMission;
using NuclearOption.MissionEditorScripts;
using UnityEngine;

namespace Pala.Sites;

// Selecting scenery in 0.35.2 asks DynamicMap for a zero-size icon the game
// deliberately never creates. Don't ask for it when selecting our scenery.
// The inspector, selection outlines and all vehicle icons stay native.
[HarmonyPatch]
static class StockMap {
    static IEnumerable<MethodBase> TargetMethods(){
        yield return AccessTools.Method(typeof(DynamicMap),"SelectIcon",new[]{typeof(Unit)});
        yield return AccessTools.Method(typeof(DynamicMap),"DeselectIcon",new[]{typeof(Unit)});
    }
    static bool Prefix(Unit __0) =>
        !MissionEditor.i || !(__0 is Scenery) || !__0 || !__0.definition || __0.definition.mapIconSize>0 ||
        __0.SavedUnit==null || !Surfaces.Read(__0.SavedUnit,out _,out _,out _);
}

[HarmonyPatch]
static class TerrainMove {
    static IEnumerable<MethodBase> TargetMethods(){
        yield return AccessTools.Method(typeof(MultiSelectSelectionDetails),"OnPositionChanged");
        yield return AccessTools.Method(typeof(MultiSelectSelectionDetails),"OnRotationChanged");
    }
    static bool fitting;
    internal sealed class Batch {
        internal Plan Plan;
        internal SavedUnit[] Items;
        internal HashSet<Unit> Members;
        internal GlobalPosition Previous;
        internal Quaternion Yaw;
        internal Quaternion Heading(){
            // Fit composes a tilt about a horizontal axis *after* yaw.
            // Projecting the pitched forward axis adds a little yaw on every
            // move. Removing the tilt recovers the original rotation instead.
            var q=Items[Plan.Anchor].rotation;
            var level=Quaternion.FromToRotation(q*Vector3.up,Vector3.up)*q;
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(level*Vector3.forward,Vector3.up))*
                Quaternion.Euler(0,-Plan.Pieces[Plan.Anchor].Yaw,0);
        }
        Vector3 Origin(Fit fit,Quaternion heading){
            // A buried wall's pivot slides downhill by a different amount at
            // each stop. Use a member with a known, reversible pivot offset.
            for(int i=0;i<Items.Length;i++){
                var p=Plan.Pieces[i];
                if(p.Seat>=0 || !fit.Defs[i])continue;
                if(!p.Vehicle&&!p.Supply&&!p.Building&&!p.Deck&&!p.Fence)continue;
                var point=Items[i].globalPosition.ToLocalPosition();
                if(p.Vehicle||p.Supply)point-=Items[i].rotation*Vector3.up*fit.Defs[i].spawnOffset.y;
                return point-heading*p.Offset;
            }
            return Items[Plan.Anchor].globalPosition.ToLocalPosition()-heading*Plan.Pieces[Plan.Anchor].Offset;
        }
        internal bool Original(){
            Previous=Items[Plan.Anchor].globalPosition;
            Yaw=Heading();
            for(int i=0;i<Items.Length;i++){
                var p=Plan.Pieces[i];
                if(Items[i]==null || Items[i].type!=p.Key)return false;
                var offset=p.Offset;
                if(p.Seat>=0 && !Plan.Pieces[p.Seat].Deck)offset+=Quaternion.Euler(0,p.Yaw,0)*Vector3.forward*(Plan.Pieces[p.Seat].Key=="Hulldown1"?-.95f:-.18f);
                var relative=Items[i].globalPosition-Previous;
                var error=relative-Yaw*(offset-Plan.Pieces[Plan.Anchor].Offset);
                if(Mathf.Abs(error.x)>.95f||Mathf.Abs(error.z)>.95f)return false;
                var forward=Items[i].rotation*Vector3.forward;
                var expected=Yaw*Quaternion.Euler(0,p.Yaw,0)*Vector3.forward;
                if(Vector3.Angle(Vector3.ProjectOnPlane(forward,Vector3.up),expected)>2)return false;
            }
            return true;
        }
        internal void Apply(object details,bool copied=false){
            var at=Items[Plan.Anchor].globalPosition;
            var delta=at-Previous;
            var heading=Heading();
            if(!copied && delta.x*delta.x+delta.z*delta.z<.00001f && Quaternion.Angle(heading,Yaw)<.005f)return;
            var fit=new Fit(Plan);
            fit.Solve(Origin(fit,heading),heading,false,Members);
            if(fit.Bad>=0){
                SitesPlugin.Unseated(fit.Hint);
                return;
            }
            SitesPlugin.Unseated(null);
            for(int i=0;i<Items.Length;i++){
                var saved=Items[i];
                var atPoint=fit.Points[i].ToGlobalPosition();
                var rotation=fit.Rotations[i];
                if(copied && saved.Unit && !saved.Unit.didStart){
                    // A new copy's blocker registers at Start. Its SavedUnit callback
                    // would also register it on the first transform change. Set the
                    // pose once here, then notify all other wrapper subscribers.
                    saved.Unit.transform.SetPositionAndRotation(atPoint.ToLocalPosition(),rotation);
                    saved.SetPosition(atPoint,rotation,saved);
                }else saved.SetPosition(atPoint,rotation,details);
            }
        }
    }
    static void Prefix(MultiSelectSelectionDetails __instance,MethodBase __originalMethod,out Batch __state){
        __state=null;
        if(fitting || !MissionEditor.i || MissionEditorInput.IsAlt || __instance.Items.Count<2)return;
        if(__originalMethod.Name=="OnRotationChanged" && MultiSelectSelectionDetails.RotationMode==GroupRotationMode.Local)return;
        Batch b=null;string id=null;
        foreach(var entry in __instance.Items){
            if(!(entry is UnitSelectionDetails u)||!u.Unit||u.SavedUnit==null||
               !Surfaces.Read(u.SavedUnit,out Plan plan,out string name,out int i))return;
            plan=plan.ForSelection(__instance.Items.Count);
            if(plan.Pieces.Count!=__instance.Items.Count||i>=plan.Pieces.Count)return;
            if(b==null){
                id=name;
                b=new Batch{Plan=plan,Items=new SavedUnit[plan.Pieces.Count],Members=new HashSet<Unit>()};
            }
            if(name!=id || b.Items[i]!=null)return;
            if(plan.DefinesEdition(i))b.Plan=plan;
            b.Items[i]=u.SavedUnit;b.Members.Add(u.Unit);
        }
        if(b!=null&&b.Original())__state=b;
    }
    static void Postfix(MultiSelectSelectionDetails __instance,Batch __state){
        if(__state==null||fitting)return;
        fitting=true;
        try{__state.Apply(__instance);}
        catch(Exception ex){SitesPlugin.Log.LogError(ex);}
        finally{fitting=false;}
    }
}

[HarmonyPatch(typeof(MissionEditor),"DuplicateUnits")]
static class CopySite {
    static void Postfix(MissionEditor __instance,List<Unit> __result){
        if(!__instance || __result==null || __result.Count<2)return;
        try{
            TerrainMove.Batch copy=null;
            string id=null;
            foreach(var unit in __result){
                if(!unit || unit.SavedUnit==null || !Surfaces.Read(unit.SavedUnit,out var plan,out string group,out int index))return;
                plan=plan.ForSelection(__result.Count);
                if(plan.Pieces.Count!=__result.Count||index>=plan.Pieces.Count)return;
                if(copy==null){
                    copy=new TerrainMove.Batch{Plan=plan,Items=new SavedUnit[__result.Count],Members=new HashSet<Unit>()};
                    id=group;
                }
                if(id!=group ||copy.Items[index]!=null)return;
                if(plan.DefinesEdition(index))copy.Plan=plan;
                copy.Items[index]=unit.SavedUnit;copy.Members.Add(unit);
            }
            if(copy!=null&&copy.Original()){copy.Apply(__instance,true);Physics.SyncTransforms();}
        }catch(Exception ex){SitesPlugin.Log.LogError(ex);}
    }
}
