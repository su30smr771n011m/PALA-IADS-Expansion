using System;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Effects;

namespace Pala.Sites;

// Terrain grass masks don't remove the separate trees in 0.35.2.
// Index the same world coordinates ScatterLoad reads. Never clear or write
// vegetation buffers when previewing, placing, or moving an installation.
internal sealed class TreeSurvey {
    static TreeSurvey index;
    static DetailRenderer owner;
    readonly Dictionary<long,int> top=new();
    readonly Vector2[] trunks;
    readonly float[] radii;
    readonly float widest;
    readonly int[] next;
    static int Cell(float x)=>Mathf.FloorToInt(x/32f);
    static long Key(int x,int z)=>((long)x<<32)|(uint)z;
    internal static TreeSurvey Current(){
        var current=DetailRenderer.i;
        if(!current){index=null;owner=null;return null;}
        if(!ReferenceEquals(current,owner)||index==null){
            owner=current;
            index=new TreeSurvey(current);
        }
        return index;
    }
    internal static void Release(){index=null;owner=null;}
    TreeSurvey(DetailRenderer detail){
        var sources=detail.GetComponentsInChildren<TreeRenderer>(true);
        int count=0;
        foreach(var r in sources)if(r.PositionData)count+=r.PositionData.GetData<Vector3>().Length;
        trunks=new Vector2[count];next=new int[count];radii=new float[count];
        var meshField=HarmonyLib.AccessTools.Field(typeof(TreeRenderer),"mesh");
        int k=0;
        foreach(var r in sources){
            if(!r.PositionData)continue;
            // One map sample can draw a cluster of several trees. On Ignus the
            // stock deciduous cluster reaches almost 28 m from its pivot.
            // Measure each renderer once. Never edit mesh or vegetation data.
            float radius=0;
            if(meshField?.GetValue(r) is Mesh mesh && mesh){
                var b=mesh.bounds;
                radius=Mathf.Max(Mathf.Abs(b.center.x)+b.extents.x,Mathf.Abs(b.center.z)+b.extents.z);
                widest=Mathf.Max(widest,radius);
            }
            var set=r.PositionData.GetData<Vector3>();
            for(int j=0;j<set.Length;j++){
                var p=set[j];long key=Key(Cell(p.x),Cell(p.z));
                trunks[k]=new Vector2(p.x,p.z);radii[k]=radius;
                if(!top.TryGetValue(key,out next[k]))next[k]=-1;
                top[key]=k++;
            }
        }
        SitesPlugin.Log.LogInfo("Site check indexed "+count+" tree locations.");
    }
    internal bool Blocked(Vector3 point,Vector3 axis,float x,float z,bool canopy){
        if(trunks.Length==0)return false;
        var world=point.ToGlobalPosition();
        float cx=world.x,cz=world.z;
        float u=Mathf.Abs(axis.x),v=Mathf.Abs(axis.z);
        float pad=canopy?widest:0f;
        float extentX=v*x+u*z+pad,extentZ=u*x+v*z+pad;
        for(int a=Cell(cx-extentX);a<=Cell(cx+extentX);a++)
        for(int b=Cell(cz-extentZ);b<=Cell(cz+extentZ);b++){
            if(!top.TryGetValue(Key(a,b),out int i))continue;
            for(;i!=-1;i=next[i]){
                float dx=trunks[i].x-cx,dz=trunks[i].y-cz;
                float aX=Mathf.Max(0,Mathf.Abs(dx*axis.z-dz*axis.x)-x);
                float aZ=Mathf.Max(0,Mathf.Abs(dx*axis.x+dz*axis.z)-z);
                float radius=canopy?radii[i]:0;
                if(aX*aX+aZ*aZ<=radius*radius)return true;
            }
        }
        return false;
    }
}

internal sealed class Fit {
    internal readonly Plan Plan;
    internal readonly UnitDefinition[] Defs;
    internal readonly Vector3[] Points;
    internal readonly Quaternion[] Rotations;
    internal Vector3 Origin;
    internal Quaternion Rotation;
    internal List<Vector3[]> Roads=new();
    internal int Bad;
    internal string Hint;
    readonly Collider[] nearby=new Collider[128];
    bool ready;
    float timestamp;
    internal Fit(Plan plan){
        Plan=plan;
        int n=Plan.Pieces.Count;
        Defs=new UnitDefinition[n];Points=new Vector3[n];Rotations=new Quaternion[n];
        for(int i=0;i<n;i++){
            var part=plan.Pieces[i];
            if(Encyclopedia.Lookup.TryGetValue(part.Key,out var d)&&d&&d.jsonKey==part.Key&&d.unitPrefab&&
               d.unitPrefab.TryGetComponent<Unit>(out var u)&&u.definition==d&&
               (!part.Magazine || (u.TryGetComponent<Rearmer>(out var store)&&store.attachedUnit==u&&
                   !store.Naval&&store.Range>=300f&&store.Capacity>=10000f))&&
               (part.Vehicle?d is VehicleDefinition:part.Building?d is BuildingDefinition:
                   part.Supply?u is Container && u.TryGetComponent<Rearmer>(out var supply) &&
                               supply.attachedUnit==u && !supply.Naval && supply.Range>=100f && supply.Capacity>=6000f:
                   d is SceneryDefinition))Defs[i]=d;
        }
    }
    void Reject(int index,string cause){
        if(Bad!=-1)return;
        Bad=index;
        Hint=Plan.Pieces[index].Name+": "+cause;
    }
    static bool Dry(Vector3 point)=>point.y>Datum.LocalSeaY+.06f && (!WaterManager.i || WaterManager.GetHeightAboveWater(point,1f)>.03f);
    static bool Land(Vector3 p,out Vector3 hit){
        hit=p;
        if(!Tracks.TryGround(p,out var r))return false;
        hit=r.point;
        return Dry(hit);
    }
    static void Limits(Piece item,out float x,out float z,out float max){
        if(item.Deck){x=5.4f;z=7.4f;max=.86f;return;}
        if(item.Bay){x=7.8f;z=8.2f;max=.74f;return;}
        if(item.Key=="Truck2-M"){x=1.65f;z=5.1f;max=.36f;return;}
        if(item.Key=="ammoDump"){x=5.7f;z=6.6f;max=.25f;return;}
        if(item.Vehicle){x=1.65f;z=3.6f;max=.36f;return;}
        if(item.Key=="MunitionsContainer1"){x=1.4f;z=3.1f;max=.14f;return;}
        if(item.Supply){x=.825f;z=2.6f;max=.10f;return;}
        if(item.House){x=item.Name=="Checkpoint"?1.22f:3.76f;z=6.095f;max=.60f;return;}
        if(item.Key=="ammunitionBunker"){x=18.7f;z=25.25f;max=1.5f;return;}
        if(item.Building){x=z=3;max=.95f;return;}
        if(item.Fence){x=.27f;z=Fencing.Half;max=1.2f;return;}
        switch(item.Key){
            case "camoNet1": x=z=7.2f;max=.78f;return;
            case "Container2":case "Container4":x=1.2f;z=6;max=.21f;return;
            case "hesco5":x=.82f;z=4.93f;max=.28f;return;
            default:x=.24f;z=1.32f;max=.19f;return;
        }
    }
    bool Obstructed(Vector3 center,Quaternion pose,float x,float z,bool bay,HashSet<Unit> own){
        float half=bay?2:1.5f;
        var count=Physics.OverlapBoxNonAlloc(center+pose*Vector3.up*half,new Vector3(x,half,z),nearby,pose,~0,QueryTriggerInteraction.Ignore);
        if(count>=nearby.Length)return true;
        for(int i=0;i<count;i++){
            var c=nearby[i];
            if(!c || !c.enabled)continue;
            var u=c.GetComponentInParent<Unit>();
            if(u && u.SavedUnit!=null && u.isActiveAndEnabled && (own==null||!own.Contains(u)))return true;
            if(!u && c.gameObject.layer==6 && c is MeshCollider && !c.sharedMaterial && c.bounds.max.y>center.y+.75f)return true;
        }
        return false;
    }
    internal void Update(Transform cursor,bool commit){
        Vector3 origin=cursor.position;
        var forward=Vector3.ProjectOnPlane(cursor.forward,Vector3.up);
        Quaternion yaw=forward.sqrMagnitude<.01f?Quaternion.identity:Quaternion.LookRotation(forward);
        if(!commit && ready && (Origin-origin).sqrMagnitude<.0025f && Quaternion.Angle(yaw,Rotation)<.05f && Time.unscaledTime-timestamp<.35f)return;
        Solve(origin,yaw,commit,null);
    }
    internal void Solve(Vector3 origin,Quaternion yaw,bool commit,HashSet<Unit> own){
        Origin=origin; Rotation=yaw; timestamp=Time.unscaledTime;ready=true; Bad=-1;Hint=null;
        var trees=TreeSurvey.Current();
        bool canopy=Plan.Revision==Catalog.NextRevision;
        for(int i=0;i<Defs.Length;i++){
            var part=Plan.Pieces[i];
            var def=Defs[i];
            Vector3 center=origin+yaw*part.Offset;
            Quaternion heading=yaw*Quaternion.Euler(0,part.Yaw,0);
            Points[i]=center;Rotations[i]=heading;
            if(!def){Reject(i,"missing unit "+part.Key);continue;}
            if(part.Seat>=0){
                int b=part.Seat;
                float floor=Plan.Pieces[b].Deck?Viaduct.Top:Plan.Pieces[b].Key=="Hulldown1"?.925f:1;
                // The floor has a little more room aft of centre on the square model.
                float inset=Plan.Pieces[b].Deck?0:Plan.Pieces[b].Key=="Hulldown1"?-.95f:-.18f;
                Rotations[i]=Rotations[b];
                Points[i]=Points[b]+Rotations[b]*new Vector3(0,floor+def.spawnOffset.y,inset);
                continue;
            }
            if(!Land(center,out var mid)){Reject(i,"dry ground required");continue;}
            Points[i]=mid;
            Limits(part,out float x,out float z,out float limit);
            float buffer=part.Fence?1.15f:part.Vehicle?4:2;
            if(trees!=null&&trees.Blocked(mid,heading*Vector3.forward,part.Bay?14:x+buffer,part.Bay?14:z+buffer,canopy))
                Reject(i,"trees in the way");
            var r=heading*Vector3.right*x;var f=heading*Vector3.forward*z;
            if(!(Land(mid-r-f,out var a)&&Land(mid+r-f,out var b1)&&Land(mid-r+f,out var c)&&Land(mid+r+f,out var d))){
                Reject(i,"footprint crosses water");continue;
            }
            var normal=Vector3.Cross((c-a)+(d-b1),(b1-a)+(d-c)).normalized;
            if(normal.y<(part.Bay?.9763f:.9563f))Reject(i,"slope too steep");
            float low=Mathf.Min(Mathf.Min(Vector3.Dot(a-mid,normal),Vector3.Dot(b1-mid,normal)),Mathf.Min(Vector3.Dot(c-mid,normal),Vector3.Dot(d-mid,normal)));
            float high=Mathf.Max(Mathf.Max(Vector3.Dot(a-mid,normal),Vector3.Dot(b1-mid,normal)),Mathf.Max(Vector3.Dot(c-mid,normal),Vector3.Dot(d-mid,normal)));
            if(Mathf.Max(0,high)-Mathf.Min(0,low)>limit)Reject(i,"uneven ground");
            var q=Quaternion.FromToRotation(Vector3.up,normal)*heading;
            if(part.Deck){
                // Level the parking surface. Fit the access end below both
                // verges, then check every pier and the underside of the ramp.
                var back=heading*Vector3.back;var side=heading*Vector3.right;
                var toe=mid+back*Viaduct.Toe;
                if(!Land(toe-side*3,out var left)||!Land(toe+side*3,out var right)||!Land(toe,out var middle)){
                    Reject(i,"ramp reaches water");continue;
                }
                float lowEnd=Mathf.Min(middle.y,Mathf.Min(left.y,right.y));
                if(Mathf.Max(middle.y,Mathf.Max(left.y,right.y))-lowEnd>.37f)Reject(i,"ramp cross-slope too steep");
                var stand=mid;stand.y=lowEnd+Viaduct.Foot-.085f;
                Points[i]=stand;Rotations[i]=heading;
                foreach(var corner in new[]{a,b1,c,d,mid})
                    if(corner.y<stand.y-2.5f || corner.y>stand.y+1.4f)Reject(i,"slope too steep for platform");
                for(int segment=0;segment<7;segment++){
                    var station=stand+back*(8+segment*3.25f);
                    float limitY=stand.y+Viaduct.Top-(Viaduct.Top+Viaduct.Foot)*(1+segment*3.25f)/(Viaduct.Toe-7);
                    for(int edge=-1;edge<=1;edge++)
                        if(!Land(station+side*(edge*3f),out var land)||land.y<stand.y-2.5f||land.y>limitY-(segment==6?.045f:.19f))
                            Reject(i,"uneven ramp approach");
                }
                var centerRun=mid+back*18;
                // The map lists trunk centres. At tree height the crown can
                // cover the raised scanner even if the deck itself is clear.
                if(trees!=null&&(trees.Blocked(centerRun,-back,12,20,canopy)||trees.Blocked(mid,-back,17,18,canopy)))
                    Reject(i,"trees beside radar or ramp");
                if(Obstructed(mid,heading,x,z,true,own)||Obstructed(centerRun,heading,3.2f,11.5f,true,own))Reject(i,"platform obstructed");
                continue;
            }
            if(part.Building)q=heading;
            if(part.Fence)q=Quaternion.LookRotation((c-a)+(d-b1),Vector3.up);
            Rotations[i]=q;
            // A pallet has a live rigidbody. Use its authored spawn clearance,
            // never the buried scenery skirt offset.
            float sink=part.Vehicle||part.Building||part.Supply?0:Mathf.Max(-limit*.6f,Mathf.Min(0,low)-.022f);
            float height=part.House?part.Foundation:def.spawnOffset.y;
            if(part.Fence)mid.y=(a.y+b1.y+c.y+d.y)*.25f;
            Points[i]=part.Fence?mid+Vector3.up*Fencing.Seat:mid+(q*Vector3.up)*(height+sink);
            if(Obstructed(mid,q,part.Bay?13:x,part.Bay?13:z,part.Bay,own))Reject(i,"object in the way");
        }
        Roads=Plan.Routes(origin,yaw,Points,Rotations);
        if(Bad>=0)return;
        foreach(var line in Roads){
            for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];
                int steps=Mathf.Max(1,Mathf.CeilToInt((b-a).magnitude/(commit?2.5f:6f)));
                for(int k=0;k<=steps;k++){
                    var v=Vector3.Lerp(a,b,k/(float)steps);
                    if(!Land(v,out _)){Reject(Plan.Anchor,"lane crosses water");return;}
                    float clearance=Plan.Id=="97P"||Plan.District||Plan.Infrastructure?6.5f:4.2f;
                    if(trees!=null&&trees.Blocked(v,Vector3.forward,clearance,clearance,canopy)){Reject(Plan.Anchor,"trees across lane");return;}
                }
            }
        }
    }
}
