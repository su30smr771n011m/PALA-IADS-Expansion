using System;
using System.Collections;
using System.Collections.Generic;
using NuclearOption.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pala.Sites;

// Visual only. No road nodes, player colliders or changes to stock materials.
internal static class Tracks {
    static RaycastHit[] column = new RaycastHit[24];

    internal static bool TryGround(Vector3 at, out RaycastHit hit) {
        Collider last = null;
        return Probe(at, ref last, out hit);
    }

    static bool Probe(Vector3 at, ref Collider last, out RaycastHit hit) {
        hit = default;
        at.y = Datum.LocalSeaY + 10000f;
        int count;
        while ((count = Physics.RaycastNonAlloc(at, Vector3.down, column, 20000f,
                  PhysicsLayers.StaticsMask, QueryTriggerInteraction.Ignore)) == column.Length) {
            // An overflowing NonAlloc result can omit the uppermost surface.
            Array.Resize(ref column, column.Length * 2);
        }
        bool found = false;
        for (int i = 0; i < count; i++) {
            ref var h = ref column[i];
            if (found && h.distance >= hit.distance) continue;
            var c = h.collider;
            if (!c) continue;
            // Only cache within this build. Adjacent vertices usually share a tile.
            if (c != last) {
                if (!(c is TerrainCollider) && (!(c is MeshCollider) || !Soil(c.sharedMaterial))) continue;
                // Ammunition bunkers share the Terrain physics material.
                if (c.GetComponentInParent<Unit>()) continue;
                last = c;
            }
            hit = h;
            found = true;
        }
        return found;
    }

    static bool Soil(PhysicsMaterial mat) {
        if (!mat) return false; // Roads, bridges and town blocks have no material on some maps.
        var map = TerrainHeightMap.i;
        if (map && map.terrainPhysicMaterials != null && map.terrainPhysicMaterials.Length > 0)
            return Array.IndexOf(map.terrainPhysicMaterials, mat) >= 0;
        return mat.name == "Terrain";
    }

    // The pad border fades out below U=.17. Stay wholly on its soil side, before
    // the pavement starts. Two compacted strips remain solid at distance while
    // the shoulders and the crown intermittently reveal the underlying terrain.
    static readonly float[] Across = {-2.42f,-1.62f,-1.18f,-.76f,0,.76f,1.18f,1.62f,2.42f};
    static readonly float[] Profile = {.08f,.184f,.286f,.193f,.141f,.189f,.284f,.18f,.08f};
    const int Center = 4;
    const float Repeat = 24.35f;

    static Material StockMaterial(string key,string prefix){
        if(Encyclopedia.Lookup.TryGetValue(key,out var def)&&def&&def.unitPrefab&&def.unitPrefab.TryGetComponent<MeshRenderer>(out var r))
            foreach(var m in r.sharedMaterials)if(m && m.name.StartsWith(prefix,StringComparison.Ordinal))return m;
        return null;
    }
    internal static void Build(GameObject owner, IReadOnlyList<Vector3[]> polylines, Plan plan,Quaternion yaw,Vector3[] points,Quaternion[] poses,bool[] found,IReadOnlyList<Road> types) {
        if (!owner || polylines == null || polylines.Count == 0) return;
        var edge = EdgeMaterial();
        if (!edge) {
            Debug.LogWarning("[PALA Sites] No stock asphalt_dirtedge material. Skipping service paths.");
            return;
        }
        var origin=owner.transform.position;
        bool oldBase=plan.Id=="97P", district=plan.District;
        bool infrastructure=oldBase||district||plan.Id=="EW"||plan.Id=="LO"||plan.Id=="LG"||plan.Id=="H"||plan.Id=="K"||plan.Id=="A"||plan.Id=="Q"||plan.Id=="VP"||plan.Id=="FP"||plan.Id=="LP";
        Material asphalt=infrastructure?StockMaterial("VehicleDepot1","asphalt"):null;
        Material paving=infrastructure?StockMaterial("fuelTank1","concrete_paving"):null;
        var toPlan=Quaternion.Inverse(yaw);
        var finishes=new Road[polylines.Count];
        for(int i=0;i<finishes.Length;i++){
            var line=polylines[i];
            var style=types[i];
            if(style==Road.Local){
                bool access=asphalt&&(!oldBase||Array.TrueForAll(line,v=>(toPlan*(v-origin)).z > -182))&&
                    (plan.Id!="K"||Array.TrueForAll(line,v=>Mathf.Abs((toPlan*(v-origin)).z-7)<19));
                style=access?Road.Spur:Road.Field;
            }
            if((style==Road.Walk&&!paving)||!asphalt)style=Road.Field;
            finishes[i]=style;
        }
        var strip = new Ribbon(origin,toPlan,polylines,finishes,MapDirt());
        for(int i=0;i<polylines.Count;i++)strip.Add(polylines[i],i,finishes[i]);
        if(paving){
            for(int i=0;i<found.Length;i++){
                if(!found[i]) continue;
                var item=plan.Pieces[i];
                var pose=Quaternion.Euler(0,poses[i].eulerAngles.y,0);
                var pos=points[i];
                // Surfaces are rebuilt from saved scenery. Vehicles can move or
                // leave, so locate the slab nine metres back from its rear wall.
                if(item.Name=="Lookout screen" || item.Name=="Static screen")
                    strip.Apron(pos+pose*Vector3.right*9f,pose,7.45f,7.45f,7f);
                else if(item.House){
                    if(item.Name=="Checkpoint")strip.Apron(pos,pose,1.4f,2.95f,6.78f);
                    else if(!district)strip.Apron(pos,pose,5.15f,9.15f,7.85f);
                    else{
                        // Courtyards stop at the facing walk. Keep grass between blocks.
                        bool office=item.Name=="Headquarters"||item.Name=="Personnel";
                        float forward=office?10.5f:item.Name=="Canteen"?14.2f:7.2f;
                        strip.Apron(pos,pose,4.5f,forward,office?7.7f:7f);
                    }
                } else if(item.Deck)
                    strip.Apron(pos-poses[i]*Vector3.forward*29.6f,poses[i],4.2f,4.2f,3.5f);
                else if(district){
                    // Each slab belongs to an editable item, even where two meet.
                    if(item.Key=="camoNet1")strip.Apron(pos-pose*Vector3.forward*.9f,pose,8.5f,8.5f,13.3f);
                    if(item.Key=="ammunitionBunker")strip.Apron(pos+pose*Vector3.forward*20,pose,8.2f,8.2f,8.4f);
                    if(item.Name=="Command screen")strip.Apron(pos+pose*Vector3.right*9,pose,7.8f,7.8f,7f);
                    if(item.Name=="Gate tower")strip.Apron(pos,pose,5f,5f,4.75f);
                }
            }
        }
        strip.Attach(owner,edge,asphalt,paving);
    }

    static Material EdgeMaterial() {
        if (Encyclopedia.Lookup != null && Encyclopedia.Lookup.TryGetValue("ConcretePad1", out var pad)
            && pad && pad.unitPrefab && pad.unitPrefab.TryGetComponent<MeshRenderer>(out var renderer)) {
            foreach (var mat in renderer.sharedMaterials)
                if (mat && mat.name == "asphalt_dirtedge") return mat;
        }
        return null;
    }

    // The dirt road is baked into two of the maps. Keep a read-only reference
    // for this scene. Unavailable maps use the stock pad's exposed earth strip.
    static MapSettings roadMap;
    static Material dirt;
    static void DropRoad(){
        if(roadMap)roadMap.BeforeDestroy-=DropRoad;
        dirt=null;
        roadMap=null;
    }
    static Material MapDirt(){
        var map=LevelInfo.i?LevelInfo.i.LoadedMapSettings:null;
        if(!map)return null;
        if(roadMap==map)return dirt;
        DropRoad();
        roadMap=map;
        roadMap.BeforeDestroy+=DropRoad;
        var slots=new List<Material>();
        foreach(var r in map.GetComponentsInChildren<MeshRenderer>(true)){
            if(!r)continue;
            r.GetSharedMaterials(slots);
            foreach(var m in slots){
                if(!m || !m.shader || !m.shader.isSupported || !m.name.StartsWith("road_dirt",StringComparison.Ordinal)
                    || !m.HasProperty("_BaseMap") || !m.IsKeywordEnabled("_ALPHATEST_ON"))continue;
                var tex=m.GetTexture("_BaseMap");
                if(tex && tex.name=="road_dirt_b" && tex.width==128 && tex.height==2048)return dirt=m;
            }
        }
        return null;
    }

    // Both intact stock banks have a dedicated root collision mesh. Restrict
    // projection to a saved PALA bank whose mouth contains this route's tip.
    static MeshCollider RampAt(Vector3 tip) {
        var mission = MissionManager.CurrentMission;
        if (mission?.scenery == null) return null;
        foreach (var saved in mission.scenery) {
            if (saved == null || (saved.type != "Hulldown1" && saved.type != "Hulldown2") ||
                saved.UniqueName == null || !saved.UniqueName.StartsWith("PALA ", StringComparison.Ordinal) ||
                !saved.Unit) continue;
            var tr = saved.Unit.transform;
            tip.y = tr.position.y;
            var local = tr.InverseTransformPoint(tip);
            if (Mathf.Abs(local.x) < 2f && local.z < -6f && local.z > -16f &&
                tr.TryGetComponent<MeshCollider>(out var collider) && collider.enabled) return collider;
        }
        return null;
    }

    sealed class Ribbon {
        readonly Vector3 origin;
        readonly List<Vector3> vertices = new(), normals = new(), grass = new(), stations = new();
        readonly List<Vector2> uv = new();
        readonly List<int> triangles = new(), masks = new(), sealedRoad = new(), paving = new();
        readonly RaycastHit[] row = new RaycastHit[Across.Length];
        Collider last;

        readonly Quaternion toPlan;
        readonly IReadOnlyList<Vector3[]> lines;
        readonly Road[] types;
        readonly Material dirtRoad;
        readonly List<int> ruts=new();
        internal Ribbon(Vector3 origin,Quaternion toPlan,IReadOnlyList<Vector3[]> lines,Road[] types,Material dirtRoad) {
            this.dirtRoad=dirtRoad;
            this.origin=origin;this.toPlan=toPlan;this.lines=lines;this.types=types;
        }
        static float Radius(Road t)=>t==Road.Avenue?3.36f:t==Road.Service?2.54f:t==Road.Walk?.89f:2.05f;
        static bool Paved(Road t)=>t!=Road.Field&&t!=Road.Approach;
        Vector2 PlanUV(Vector3 point,bool concrete){
            var p=toPlan*(point-origin);
            return concrete?new Vector2(p.x,p.z)/30.707f:new Vector2(.45f+p.x/17.123f,p.z/137.17f);
        }
        // Signed horizontal clearance to an adjoining lane. A narrow branch
        // widens toward a junction, and the verge stops outside its mouth.
        float NextRoad(Vector3 p,int self,bool includeWalk=false){
            float gap=30;
            for(int k=0;k<lines.Count;k++){
                if(self==k || !Paved(types[k]) || (!includeWalk && types[k]==Road.Walk))continue;
                var line=lines[k];float r=Radius(types[k]);
                for(int i=1;i<line.Length;i++){
                    var a=line[i-1];var d=line[i]-a;var v=p-a;d.y=0;v.y=0;
                    if(d.sqrMagnitude<.005f) continue;
                    float t=Mathf.Clamp01(Vector3.Dot(v,d)/d.sqrMagnitude);
                    var delta=v-t*d;
                    if(delta.sqrMagnitude > 196)continue;
                    gap=Mathf.Min(gap,delta.magnitude-r);
                }
            }
            return gap;
        }
        static float Bell(float t){t=Mathf.Clamp01(t);return t*t*(3-2*t);}
        void Verge(int index,int side,int from,int to,float s,float distance,float phase){
            var u=vertices[from];var v=vertices[to];
            float near=NextRoad(origin+.5f*(u+v),index,true);
            if(near<.45f)return;
            int band=vertices.Count;
            for(int k=0;k<2;k++){
                int j=k==0?from:to;
                Vector3 outward=vertices[j]-vertices[j+(side==0?1:-1)];
                outward.y=0;outward.Normalize();
                float along=s-(k==0?distance:0);
                float wander=.05f*Mathf.Sin(.79f*along+phase+side)+.046f*Mathf.Sin(1.14f*along+side);
                for(int m=0;m<2;m++){
                    bool outer=m==side;
                    float x=outer?.5303f:-.6238f;
                    // Retain the continuous texture phase at the ends of adjacent spans.
                    vertices.Add(vertices[j]+outward*(x+wander)+Vector3.up*.012f);
                    normals.Add(normals[j]);
                    uv.Add(new Vector2(outer?.1208f:.8792f,along/Repeat+phase+side*.37f));
                }
            }
            Link(triangles,band+2,2);
        }
        // Cross the last asphalt row with the same feathered material as the
        // lengthwise edge, staggering the cut to merge into the two wheel prints.
        void EndCap(int start,Vector3 axis,bool first){
            int band=vertices.Count;
            for(int k=0;k<2;k++){
                bool outside=k==(first?0:1);
                for(int j=1;j<8;j++){
                    float along=(first?-1:1)*((outside?.68f:-.64f)+.135f*Mathf.Sin(1.9f*j));
                    vertices.Add(vertices[start+j]+axis*along+Vector3.up*.014f);
                    normals.Add(normals[start+j]);
                    uv.Add(new Vector2(outside?.081f:.89f,(vertices[start+j]-vertices[start+1]).magnitude/Repeat+.17f));
                }
            }
            Link(triangles,band+7,7);
        }


        internal void Apron(Vector3 center,Quaternion pose,float rear,float front,float side){
            int nx=Mathf.CeilToInt((rear+front)/1.8f), nz=Mathf.CeilToInt(2*side/1.8f);
            int initial=vertices.Count, first=grass.Count;
            for(int iz=0;iz<=nz;iz++){
                float z=Mathf.Lerp(-side,side,(float)iz/nz);
                for(int ix=0;ix<=nx;ix++){
                    float x=Mathf.Lerp(-rear,front,(float)ix/nx);
                    if(!Probe(center+pose*new Vector3(x,0,z),ref last,out var hit)){
                        int n=vertices.Count-initial;
                        vertices.RemoveRange(initial,n);uv.RemoveRange(initial,n);normals.RemoveRange(initial,n);
                        grass.RemoveRange(first,grass.Count-first);
                        return;
                    }
                    vertices.Add(hit.point-origin+Vector3.up*.080f);
                    normals.Add(hit.normal);
                    uv.Add(PlanUV(hit.point,true));
                    if(ix==0||ix==nx)grass.Add(hit.point-origin+pose*new Vector3(ix==0?-.55f:.55f,0,iz==0?-.55f:iz==nz?.55f:0));
                }
            }
            for(int iz=1;iz<=nz;iz++){
                Link(paving,initial+iz*(nx+1),nx+1);
                Link(masks,first+iz*2,2);
            }
        }
        internal void Add(Vector3[] line, int index,Road type) {
            bool paved=Paved(type),walk=type==Road.Walk,approach=type==Road.Approach;
            if (line == null || line.Length < 2) return;
            bool stockDirt=!paved && dirtRoad;
            stations.Clear();
            Vector3 a = line[0]; a.y = 0;
            var tip = line[line.Length-1]; tip.y = 0;
            var ramp = RampAt(tip);
            stations.Add(a);
            float length = 0f;
            for (int i = 1; i < line.Length; i++) {
                Vector3 b = line[i]; b.y = 0;
                float d = Vector3.Distance(a, b);
                if (d < .12f) continue;
                float step = approach || (ramp && (b - tip).sqrMagnitude < 13f * 13f) ? .6f : paved?1.32f:1.65f;
                int count = Mathf.CeilToInt(d / step);
                for (int k = 1; k <= count; k++) stations.Add(Vector3.Lerp(a, b, k / (float)count));
                length += d;
                a = b;
            }
            if (length < 1f) return;
            bool meetsStart=false,meetsEnd=false;
            if(paved&&!walk){
                meetsStart=NextRoad(stations[0],index)<.2f;
                meetsEnd=NextRoad(tip,index)<.2f;
            }
            bool loop=paved && (stations[0]-tip).sqrMagnitude<.01f;
            if(loop)meetsStart=meetsEnd=true;
            bool connected = false;
            int previousStart=0;
            float s = 0f, phase = index * 2.417f;
            int end = stations.Count - 1;
            for (int i = 0; i <= end; i++) {
                Vector3 p = stations[i];
                if (i > 0) s += Vector3.Distance(stations[i-1], p);
                Vector3 prev = i > 0 ? p - stations[i-1] : stations[1] - p;
                Vector3 next = i < end ? stations[i+1] - p : prev;
                Vector3 axis = (prev.normalized + next.normalized).normalized;
                if (axis.sqrMagnitude < .9f) { connected = false; continue; }
                Vector3 right = Vector3.Cross(Vector3.up, axis);
                float miter = 1f / Mathf.Max(.82f, Vector3.Dot(axis, prev.normalized));
                float variation = Mathf.Sin(s * .40f + phase);
                float entry=Mathf.Clamp01(s/(approach?18f:index==0?9f:4f));
                float exit=approach?1:Mathf.Clamp01((length-s)/(ramp?1.7f:6.1f));
                float wear=Bell(Mathf.Min(entry,exit));
                float scale = miter * (.86f + .14f * wear) * (1f + .045f * variation);
                if(paved){
                    float flare=0;
                    if(!walk && !loop && type!=Road.Avenue){
                        float d=Mathf.Min(meetsStart?s:99f,meetsEnd?length-s:99f);
                        flare=(type==Road.Spur?1.82f:2.18f)*Bell(1-(d-1.65f)/6.1f);
                    }
                    float broken=type==Road.Avenue?Bell(1-s/8):0;
                    scale=miter*(Radius(type)+flare-.77f*broken)/1.62f;
                }else {
                    p+=right*(wear*(.13f*Mathf.Sin(.21f*s+phase)+.07f*variation));
                    if(approach)scale*=1.1f+.35f*Bell(1-(length-s)/13);
                    if(stockDirt)scale=miter*(1f+.055f*variation+.16f*(approach?Bell(1-(length-s)/10):0));
                }
                bool mouth = ramp && length - s < 13f;
                bool valid = true;
                for (int j = 0; j < row.Length; j++) {
                    float width=scale*Across[j];
                    if(paved && (j==0 || j==row.Length-1))width*=1.075f+.072f*variation;
                    float offset=0;
                    if(type==Road.Avenue && s<7f){
                        float rut=j==2||j==6?1.6f:j==3||j==5?.82f:0;
                        offset=Bell(1-s/7f)*(.23f*width-rut+.18f*Mathf.Sin(j*2.1f));
                    }
                    if (!Probe(p + right * width+axis*offset, ref last, out row[j]) ||
                        row[j].normal.y < .65f) {
                        valid = false; break;
                    }
                    if (mouth && ramp.Raycast(new Ray(row[j].point + 3f * Vector3.up, Vector3.down), out var bank, 3f)
                        && bank.normal.y > .65f && bank.distance > 1.2f) row[j] = bank;
                    if (j > 0 && Mathf.Abs(row[j].point.y - row[j-1].point.y) > 1f) { valid = false; break; }
                }
                if (!valid || (WaterManager.i && WaterManager.GetHeightAboveWater(row[Center].point, 1f) < 0f)) {
                    connected = false;
                    continue;
                }
                int start = vertices.Count, mask = grass.Count;
                // A slight separation keeps overlapping branches from sharing a depth plane.
                float height = mouth ? .05f : (walk?.040f:paved?.049f:.024f)+.0012f*(index%9);
                if(approach && stockDirt)height=.078f;
                for (int j = 0; j < row.Length; j++) {
                    vertices.Add(row[j].point - origin + Vector3.up * height);
                    normals.Add(row[j].normal);
                    float fringe = .026f * Mathf.Sin(.46f * s + 1.31f * j + phase)
                                 + .020f * Mathf.Sin(.79f * s - 1.83f * j + phase);
                    float u = Profile[j] + fringe;
                    if (j == Center) u += .029f * Mathf.Sin(.23f * s + .69f * phase);
                    // Break up symmetry between the two ruts and feather the ends.
                    float v = s / 10.7f + phase + Across[j] * (.093f + .019f * variation);
                    float fade=wear;
                    if(!paved && wear<1f)fade=Mathf.Clamp01(fade+.21f*wear*(1-wear)*Mathf.Sin(1.64f*j+phase)*4);
                    if(stockDirt){
                        // One narrow trip over the dirt texture for each tire.
                        // The centre strip stays vegetated. Each ridge ends at
                        // its own distance, preserving a constant wheelbase.
                        int band=Mathf.Abs(j-Center);
                        float startFade=Bell((s-(j<Center?1f:2f))/(approach?12f:4f));
                        float close=approach?Bell((length-s-(j>Center?.9f:.2f))/5.5f):exit;
                        float track=band==2?.71f:band==1||band==3?.19f:.026f;
                        float cut=track+.043f*Mathf.Sin(s*1.31f+j*2.73f)+.023f*Mathf.Sin(s*3.31f+phase);
                        if(approach && band!=4)cut+=.12f*Bell(1-(length-s)/10);
                        uv.Add(new Vector2(Mathf.Lerp(.026f,cut,startFade*close),s/22.8f+phase+Across[j]*.018f));
                    }else uv.Add(paved?PlanUV(row[j].point,walk):new Vector2(Mathf.Lerp(.05f,u,fade),v));
                }
                if(paved&&!walk){
                    if(i==0&&!meetsStart)EndCap(start,axis,true);
                    if(i==end&&!meetsEnd&&!mouth)EndCap(start,axis,false);
                }
                float clear = paved?1f+.87f/(scale*1.62f):.22f+1.15f*wear;
                grass.Add(Vector3.LerpUnclamped(row[Center].point, row[1].point, clear) - origin);
                grass.Add(Vector3.LerpUnclamped(row[Center].point, row[row.Length-2].point, clear) - origin);
                if (connected && Mathf.Abs(vertices[start+Center].y - vertices[previousStart+Center].y) < 2.5f) {
                    if(paved){
                        Link(walk?paving:sealedRoad,start,row.Length,1,7,start-previousStart);
                        if(!walk){
                            Verge(index,0,previousStart+1,start+1,s,prev.magnitude,phase);
                            Verge(index,1,previousStart+7,start+7,s,prev.magnitude,phase);
                        }
                    }else Link(stockDirt?ruts:triangles,start,row.Length);
                    Link(masks, mask, 2);
                }
                previousStart=start;
                connected = true;
            }
        }

        static void Link(List<int> indices,int start,int width,int from=0,int end=-1,int stride=0) {
            if(stride==0)stride=width;
            for (int i = start+from; i < start + (end<0?width-1:end); i++) {
                indices.Add(i - stride); indices.Add(i); indices.Add(i + 1);
                indices.Add(i - stride); indices.Add(i + 1); indices.Add(i - stride + 1);
            }
        }

        internal void Attach(GameObject owner, Material material,Material asphalt,Material concrete) {
            if (triangles.Count+sealedRoad.Count+paving.Count+ruts.Count == 0) return;
            var mats=new List<Material>();
            var indices=new List<List<int>>();
            if(triangles.Count>0){mats.Add(material);indices.Add(triangles);}
            if(sealedRoad.Count>0){mats.Add(asphalt);indices.Add(sealedRoad);}
            if(paving.Count>0){mats.Add(concrete);indices.Add(paving);}
            if(ruts.Count>0){mats.Add(dirtRoad);indices.Add(ruts);}
            var surface = Create("PALA service tracks", vertices, indices[0]);
            surface.subMeshCount=mats.Count;
            for(int sub=1;sub<mats.Count;sub++)surface.SetTriangles(indices[sub],sub);
            surface.SetUVs(0, uv);
            surface.SetNormals(normals);
            surface.RecalculateTangents();
            var mask = Create("PALA track grass mask", grass, masks);
            var visible = Child(owner, surface, PhysicsLayers.Statics);
            visible.sharedMaterials = mats.ToArray();
            var proxy = Child(owner, mask, PhysicsLayers.GrassBlockerProxy);
            proxy.enabled = false;
            proxy.gameObject.AddComponent<TrackLifetime>().Bind(proxy, surface, mask);
            // Keep some of the stock soil's warmth, at a lower value than the
            // compacted apron. The terrain tint ties it to the surrounding field.
            var baseColor = new Color(.685f, .675f, .682f, 1f);
            var info = LevelInfo.i;
            var map = info ? info.LoadedMapSettings : null;
            var gp = origin.ToGlobalPosition();
            if (map && map.TerrainColorMap && map.TerrainColorMap.isReadable &&
                Mathf.Abs(gp.x) < .5f * map.MapSize.x && Mathf.Abs(gp.z) < .5f * map.MapSize.y &&
                info.TryGetTerrainColorAtCoordinate(gp, out var tint)) {
                baseColor = Color.Lerp(baseColor, tint, .15f);
                baseColor.a = 1f;
            }
            var props = new MaterialPropertyBlock();
            for(int k=0;k<mats.Count;k++){
                props.SetColor("_BaseColor", mats[k]==material?baseColor:mats[k]==concrete?new Color(.54f,.525f,.49f,1):new Color(.88f,.875f,.86f,1));
                if(mats[k]==dirtRoad)props.SetColor("_BaseColor",new Color(.55f,.57f,.53f,1));
                visible.SetPropertyBlock(props,k);
            }
        }

        static Mesh Create(string name, List<Vector3> points, List<int> indices) {
            var mesh = new Mesh { name = name };
            if (points.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        static MeshRenderer Child(GameObject owner, Mesh mesh, int layer) {
            var go = new GameObject(mesh.name) { layer = layer };
            go.transform.SetParent(owner.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.renderingLayerMask |= 2; // stock ground marks
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }
    }
}

// TerrainHeightMap draws the cached mask mesh directly, even with the proxy disabled.
internal sealed class TrackLifetime : MonoBehaviour {
    TerrainHeightMap registered;
    MeshRenderer proxy;
    Mesh surface, mask;

    internal void Bind(MeshRenderer renderer, Mesh visible, Mesh blocker) {
        proxy = renderer;
        surface = visible;
        mask = blocker;
        if (isActiveAndEnabled) StartCoroutine(Register());
    }

    void OnEnable() {
        if (proxy && !registered) StartCoroutine(Register());
    }

    IEnumerator Register() {
        float deadline = Time.realtimeSinceStartup + 10f;
        while (!TerrainHeightMap.i && Time.realtimeSinceStartup < deadline) yield return null;
        if (!TerrainHeightMap.i) yield break;
        registered = TerrainHeightMap.i;
        registered.RegisterObject(new TerrainHeightMap.RenderFilter(proxy,
            TerrainHeightMap.SubmeshFilter.All, TerrainHeightMap.EntryType.Blocker));
    }

    void OnDisable() {
        StopAllCoroutines();
        if (registered) registered.UnregisterObject(proxy);
        registered = null;
    }

    void OnDestroy() {
        if (surface) Destroy(surface);
        if (mask) Destroy(mask);
    }
}
