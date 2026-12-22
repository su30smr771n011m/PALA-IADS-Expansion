using System;
using System.Collections.Generic;
using NuclearOption.SavedMission;
using NuclearOption.MissionEditorScripts;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Pala.Sites;

// Stock scenery records remain authoritative. No sidecar files, extra spawn
// outcomes, persistent vehicle references or per-frame scan of the unit pool.
internal sealed class Surfaces {
    sealed class Group {
        internal readonly Plan Plan;
        readonly SavedUnit[] saved;
        readonly Vector3[] local;
        readonly Quaternion[] facing;
        readonly bool[] found;
        internal Group(Plan plan){
            Plan=plan;
            int n=plan.Pieces.Count;
            saved=new SavedUnit[n];local=new Vector3[n];facing=new Quaternion[n];found=new bool[n];
        }
        internal void Add(int i,SavedUnit s)=>saved[i]=s;
        internal GameObject Build(string group,Transform parent){
            int reference=-1;int count=0;
            for(int i=0;i<saved.Length;i++){
                var s=saved[i];if(s==null)continue;
                local[i]=s.globalPosition.ToLocalPosition();
                facing[i]=s.rotation;found[i]=true;count++;
                if(reference<0 || i==Plan.Anchor)reference=i;
            }
            if(reference<0 || !found[Plan.Anchor] || (Plan.Vehicles>1 && count<2))return null;
            var anchor=Plan.Pieces[reference];
            var flat=Vector3.ProjectOnPlane(facing[reference]*Vector3.forward,Vector3.up);
            if(flat.sqrMagnitude<.01f)return null;
            var yaw=Quaternion.LookRotation(flat)*Quaternion.Euler(0,-anchor.Yaw,0);
            var pos=local[reference]-yaw*anchor.Offset;
            // Derive the trunk from the surviving scenery's horizontal positions.
            // Local rotation turns each piece in place, so its heading alone does
            // not tell us how the rest of a compound moved.
            if(count>1){
                int best=1;
                float widest=0;
                // A permanent compound can contain a hundred fence panels. Vote
                // from a small sample of the surviving anchors, against every piece.
                int samples=0;
                for(int a=0;a<found.Length&&samples<5&&best<count;a++){
                    if(!found[a])continue;
                    samples++;
                    for(int b=a+1;b<found.Length;b++){
                        if(!found[b])continue;
                        var initial=Plan.Pieces[b].Offset-Plan.Pieces[a].Offset;
                        var actual=local[b]-local[a];actual.y=0;
                        float spread=initial.sqrMagnitude;
                        if(spread<25 || Mathf.Abs(actual.magnitude-initial.magnitude)>1)continue;
                        var q=Quaternion.AngleAxis(Vector3.SignedAngle(initial,actual,Vector3.up),Vector3.up);
                        var o=local[a]-q*Plan.Pieces[a].Offset;
                        int votes=0;
                        for(int k=0;k<found.Length;k++){
                            if(!found[k])continue;
                            var delta=local[k]-o-q*Plan.Pieces[k].Offset;
                            if(delta.x*delta.x+delta.z*delta.z<1)votes++;
                        }
                        if(votes<best || (votes==best&&spread<=widest))continue;
                        best=votes;widest=spread;yaw=q;pos=o;
                        if(best==count)break;
                    }
                }
            }
            var types=new List<Road>(Plan.Paths.Count);
            var lines=Plan.Routes(pos,yaw,local,facing,found,types);
            if(lines.Count==0)return null;
            var root=new GameObject("PALA lane "+group);
            root.transform.SetParent(parent,false);
            root.transform.SetPositionAndRotation(pos,Quaternion.identity);
            try{Tracks.Build(root,lines,Plan,yaw,local,facing,found,types);return root;}
            catch{Object.Destroy(root);throw;}
        }
    }
    readonly List<GameObject> roots=new();
    readonly Dictionary<string,Group> pending=new();
    Mission mission;
    int stamp;
    float next;
    bool dirty;
    int current;
    float quiet;
    internal void Clear(){
        SiteFinish.Clear();
        foreach(var root in roots)if(root){root.SetActive(false);Object.Destroy(root);}
        roots.Clear();pending.Clear();mission=null;stamp=0;dirty=false;current=0;
    }
    internal static bool Read(SavedUnit s,out Plan plan,out string group,out int index){
        return Read(s.UniqueName,s.type,out plan,out group,out index);
    }
    internal static bool Read(string id,string type,out Plan plan,out string group,out int index)=>
        Catalog.Read(id,type,out plan,out group,out index);
    static void RefreshBank(SavedScenery s){
        if(!s.Unit || !LevelInfo.i || !LevelInfo.i.LoadedMapSettings || !LevelInfo.i.LoadedMapSettings.TerrainColorMap)return;
        if(!LevelInfo.i.LoadedMapSettings.TerrainColorMap.isReadable ||
           !LevelInfo.i.TryGetTerrainColorAtCoordinate(s.globalPosition,out var color))return;
        // The first field trial showed a dark ring against the grass.
        // Lift only the middle values on a green field. Keep snow, desert
        // and dark rock driven entirely by their stock map sample.
        if(color.g>color.r && color.g>color.b) {
            var amount=Mathf.Clamp01((color.g-color.b)*5)*Mathf.Clamp01(color.g*3)*.15f;
            color=Color.Lerp(color,new Color(1,.94f,.80f,1),amount);
        }
        var b=new MaterialPropertyBlock();
        foreach(var r in s.Unit.GetComponentsInChildren<MeshRenderer>(true)){
            var slots=r.sharedMaterials;
            for(int j=0;j<slots.Length;j++){
                if(!slots[j] || !slots[j].name.StartsWith("EarthCover",StringComparison.Ordinal))continue;
                b.Clear();r.GetPropertyBlock(b,j);b.SetColor("_BaseColor",color);r.SetPropertyBlock(b,j);
            }
        }
    }
    static IEnumerable<SavedUnit> FixedPieces(Mission mission){
        foreach(var s in mission.scenery)yield return s;
        if(mission.buildings!=null)foreach(var s in mission.buildings)yield return s;
    }
    internal void Update(){
        if(Time.unscaledTime<next)return;
        next=Time.unscaledTime+(MissionEditor.i?.25f:1f);
        var now=MissionManager.CurrentMission;
        if(!ReferenceEquals(mission,now)){Clear();mission=now;}
        if(now==null || !now.HasFullLoaded || now.scenery==null || !Datum.origin)return;
        try{
            int value=17;
            foreach(var s in FixedPieces(now)){
                if(s?.UniqueName==null || !s.UniqueName.StartsWith("PALA ",StringComparison.Ordinal))continue;
                unchecked{
                    value=value*31+s.UniqueName.GetHashCode();
                    value=value*31+s.globalPosition.AsVector3().GetHashCode();
                    value=value*31+s.rotation.GetHashCode();
                    value=value*31+(s.Unit?s.Unit.GetInstanceID():0);
                }
            }
            if(value!=current){current=value;dirty=true;quiet=Time.unscaledTime+.12f;return;}
            if(!dirty||Time.unscaledTime<quiet)return;
            dirty=false;
            if(value==stamp)return;
            stamp=value;
            foreach(var root in roots)if(root){root.SetActive(false);Object.Destroy(root);}
            roots.Clear();pending.Clear();
            HouseSkin.Prune();
            Viaduct.Prune();
            SiteFinish.Begin();
            foreach(var s in FixedPieces(now)){
                if(s?.UniqueName==null || !s.UniqueName.StartsWith("PALA ",StringComparison.Ordinal))continue;
                if(!Read(s,out var plan,out string group,out int i))continue;
                if(!pending.TryGetValue(group,out var g))pending[group]=g=new Group(plan);
                g.Add(i,s);
                if(plan.Pieces[i].Bay && s is SavedScenery scenery)RefreshBank(scenery);
                if(plan.Pieces[i].Deck&&s.Unit)Viaduct.Apply(s.Unit);
                if((plan.Pieces[i].House||plan.Pieces[i].Fence) && s.Unit)Architecture.Apply(s.Unit,plan.Pieces[i]);
                SiteFinish.Fit(s.Unit,plan.Pieces[i]);
            }
            SiteFinish.Finish();
            foreach(var entry in pending){
                var go=entry.Value.Build(entry.Key,Datum.origin);
                if(go)roots.Add(go);
            }
            pending.Clear();
        }catch(Exception ex){SitesPlugin.Log.LogError(ex);dirty=false;}
    }
}
