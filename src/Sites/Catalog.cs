using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pala.Sites;

// Native objects are the only things saved. A path node can reference an
// actual piece so moving a bay moves the end of its approach too.
internal sealed class Piece {
    internal readonly string Key, Name;
    internal readonly Vector3 Offset;
    internal readonly float Yaw;
    internal readonly int Seat;
    internal Piece(string key,string name,float x,float z,float yaw,int seat) {
        Key=key; Name=name; Offset=new Vector3(x,0,z); Yaw=yaw; Seat=seat;
    }
    internal bool Bay=>Key=="Hulldown1" || Key=="Hulldown2";
    internal bool Building=>Key=="guardTower1"||Key=="ammunitionBunker"||Key=="ammoDump";
    internal bool Magazine=>Key=="ammoDump"||Key=="ammunitionBunker"||Key=="Truck2-M";
    internal bool Supply=>Key=="MunitionsPallet1"||Key=="MunitionsContainer1";
    internal bool Deck=>Key=="ContainerStack1"&&Name.EndsWith(" platform",StringComparison.Ordinal);
    internal bool House=>Key=="ContainerStack1"&&!Deck || (Key=="Container4"&&Name=="Checkpoint");
    internal bool Fence=>Key=="ConcreteWall1x5";
    internal float Foundation=>Name=="Checkpoint" ? 1.25f : Name=="Headquarters" || Name=="Personnel" ? 3.03f : -.08f;
    internal bool Vehicle=>Key=="Truck2-M"||Key.StartsWith("local_",StringComparison.Ordinal)||Key.StartsWith("vks_",StringComparison.Ordinal);
}
internal readonly struct Knot {
    internal readonly int Relative;
    internal readonly Vector3 Offset;
    internal Knot(float x,float z,int relative=-1) { Offset=new Vector3(x,0,z); Relative=relative; }
}
internal enum Road { Local, Avenue, Service, Spur, Walk, Approach, Field }
internal sealed class Plan {
    internal readonly string Id, Title;
    internal readonly List<Piece> Pieces=new();
    internal readonly List<Knot[]> Paths=new();
    internal readonly List<Road> Finishes=new();
    internal int Vehicles {get; private set;}
    internal int Buildings {get; private set;}
    internal int Pallets {get; private set;}
    // A short native name marker makes each member independently readable,
    // even after copy/paste, partial deletion, or a player moving the store.
    internal string Revision="";
    internal bool NeedsSide=>Vehicles+Buildings+Pallets>0;
    // The site ID and all old piece indices stay stable. The shorter version
    // remains a complete selection for moving or copying a pre-supply site.
    internal Plan BeforeSupply {get; private set;}
    internal Plan WithSupplies(){
        var p=new Plan(Id,Title){Anchor=Anchor,Vehicles=Vehicles,Buildings=Buildings,Pallets=Pallets,BeforeSupply=this};
        p.Pieces.AddRange(Pieces);p.Paths.AddRange(Paths);p.Finishes.AddRange(Finishes);
        return p;
    }
    // The truck pair and screened pallet pair have the same 10 pieces.
    // Let the actual supplier choose between them, regardless of order.
    internal Plan PalletEdition => BeforeSupply!=null ? Catalog.Pallets(Id) : null;
    internal bool DefinesEdition(int i)=>Pieces[i].Supply || this==Catalog.TruckPair;
    internal Plan ForSelection(int count){
        if(Pieces.Count==count)return this;
        if(Revision.Length!=0)return this;
        if(BeforeSupply?.Pieces.Count==count)return BeforeSupply;
        var former=PalletEdition;
        return former?.Pieces.Count==count?former:this;
    }
    internal int Anchor;
    internal bool District=>Id=="97R"||Id=="97E"||Id=="97X"||Id=="42R";
    internal bool Complete=>District||Id=="97P"||Id=="97A"||Id=="97B"||Id=="42A"||Id=="42B"||
        Id=="42C"||Id=="42D"||Id=="43C"||Id=="45C"||Id=="97C"||Id=="97D"||Id=="97M";
    internal bool Infrastructure=>Id=="H"||Id=="A"||Id=="K"||Id=="W"||Id=="Q"||Id=="VP"||Id=="FP"||Id=="LP";
    internal Plan(string id,string title) {Id=id; Title=title;}
    internal int Add(string key,string label,float x,float z,float yaw=0,int seat=-1) {
        var item=new Piece(key,label,x,z,yaw,seat);
        if(item.Vehicle) Vehicles++;
        if(item.Building) Buildings++;
        if(item.Supply) Pallets++;
        Pieces.Add(item); return Pieces.Count-1;
    }
    internal void Lane(params Knot[] k)=>Route(Road.Local,k);
    internal void Route(Road type,params Knot[] k){Paths.Add(k);Finishes.Add(type);}
    internal int Bay(string key,string label,float x,float z,float yaw=0,bool round=false) {
        int bay=Add(round?"Hulldown2":"Hulldown1",label+" bank",x,z,yaw);
        Add(key,label,x,z,yaw,bay);
        return bay;
    }
    internal int Wall(string label,float x,float z,float yaw)=>Add("hesco5",label,x,z,yaw);

    // First and last control points are exact. Round only the intermediate
    // corners, retaining shared junctions and the last straight into a bay.
    internal List<Vector3[]> Routes(Vector3 origin,Quaternion yaw,IList<Vector3> points,IList<Quaternion> poses,bool[] found=null,List<Road> types=null) {
        var roads=new List<Vector3[]>(Paths.Count);
        for(int path=0;path<Paths.Count;path++) {
            var route=Paths[path];
            var guide=new List<Vector3>(route.Length); bool valid=true;
            foreach(var k in route){
                int i=k.Relative;
                if(i>=0 && found!=null && !found[i]){valid=false;break;}
                var p=i<0?origin+yaw*k.Offset:points[i]+poses[i]*k.Offset;
                if(guide.Count!=0 && (p-guide[guide.Count-1]).sqrMagnitude>90f*90f){valid=false;break;}
                guide.Add(p);
            }
            if(!valid || guide.Count<2)continue;
            var line=new List<Vector3>{guide[0]};
            for(int n=1;n<guide.Count-1;++n){
                var a=guide[n-1];var b=guide[n];var c=guide[n+1];
                float radius=Finishes[path]==Road.Walk?1.25f:Finishes[path]==Road.Service?15f:9f;
                float tangent=Finishes[path]==Road.Local?.42f:.44f;
                var start=b+Vector3.ClampMagnitude((a-b)*tangent,radius);
                var end=b+Vector3.ClampMagnitude((c-b)*tangent,radius);
                line.Add(start);
                for(int j=1;j<=6;j++){
                    float t=j/6f;
                    line.Add(Vector3.Lerp(Vector3.Lerp(start,b,t),Vector3.Lerp(b,end,t),t));
                }
            }
            line.Add(guide[guide.Count-1]);roads.Add(line.ToArray());
            types?.Add(Finishes[path]);
        }
        return roads;
    }
}

internal static partial class Catalog {
    const string Lookout="local_t9k48", Static="local_t9k49";
    const string Tel="local_t9k47", Fcr="local_t9k46", Relay="local_t9k44", Watch="local_t9k43", Storm="vks_t9k42_stormguard", Gun="local_t9k45", Short="local_t9k41m";
    internal const string StoreRevision="B ";
    static readonly Plan[] core=Layouts();
    internal static readonly Plan[] Prior=Array.ConvertAll(core,Stock);
    internal static readonly Plan[] All=Array.ConvertAll(core,Issue);
    internal static readonly Plan[] Menu=MenuPlans();
    internal static readonly Plan TruckPair=FormerPair();
    static readonly Dictionary<string,Plan> oldLoads=OldLoads();
    internal static bool IsSectionReserve(string id,string type)=>
        type=="MunitionsPallet1" && Read(id,type,out var p,out _,out var i) &&
        p.Id=="42B" && p.Pieces[i].Name==SectionReserve;
    internal static bool Read(string id,string type,out Plan plan,out string group,out int index){
        plan=null;group=null;index=-1;
        if(id==null || !id.StartsWith("PALA ",StringComparison.Ordinal))return false;
        int serialEnd=id.IndexOf(' ',5);
        if(serialEnd<7 || serialEnd>11)return false;
        for(int i=5;i<serialEnd;i++)if(id[i]<'0'||id[i]>'9')return false;
        int end=id.IndexOf(' ',serialEnd+1);if(end<0)return false;
        string key=id.Substring(serialEnd+1,end-serialEnd-1);
        string tail=id.Substring(end+1);
        bool recent=tail.StartsWith(StoreRevision,StringComparison.Ordinal);
        bool next=tail.StartsWith(NextRevision,StringComparison.Ordinal);
        foreach(var item in next?Menu:recent?All:Prior)if(item.Id==key){plan=item;break;}
        if(key=="97P")plan=Catalog.Original;
        if(plan==null)return false;
        if(recent||next){
            // The issued pair reused the unmarked pallet layout. Accept an
            // explicit B marker too, but never reinterpret it as a C pair.
            string marker=next?NextRevision:StoreRevision;
            if(plan.Revision!=marker && !(recent && key=="42B"))return false;
            tail=tail.Substring(marker.Length);
        }
        if(!next && key=="42B" && type=="Truck2-M")plan=TruckPair;
        if(!next && type=="MunitionsPallet1" && (plan.Pallets==0 ||
            (key=="42B" && !tail.StartsWith(SectionReserve,StringComparison.Ordinal)))){
            plan=plan.PalletEdition;
            if(plan==null)return false;
        }
        for(int i=0;i<plan.Pieces.Count;i++){
            var p=plan.Pieces[i];
            if(p.Key!=type || !tail.StartsWith(p.Name,StringComparison.Ordinal))continue;
            string suffix=tail.Substring(p.Name.Length);
            if(suffix.Length!=0){
                if(suffix[0]!='_')continue;
                bool valid=true;
                for(int j=0;j<suffix.Length;j++){
                    char ch=suffix[j];
                    if(ch=='_'?j+1==suffix.Length||suffix[j+1]=='_':ch<'0'||ch>'9'){valid=false;break;}
                }
                if(!valid)continue;
            }
            group=id.Substring(0,end)+suffix;index=i;return true;
        }
        return false;
    }
    static Dictionary<string,Plan> OldLoads(){
        var result=new Dictionary<string,Plan>(StringComparer.Ordinal);
        foreach(var p in Prior){
            if(p.BeforeSupply==null)continue;
            var old=LegacyStock(p.BeforeSupply);
            if(old.Pallets!=0)result.Add(p.Id,old);
        }
        return result;
    }
    internal static Plan Pallets(string id)=>oldLoads.TryGetValue(id,out var old)?old:null;
    // Keep the first installation's anchors and path locations in saved missions.
    internal static readonly Plan Original=Full(true);
    static Knot At(float x,float z)=>new(x,z);
    static Knot Entry(int i,float z=-9,float x=0)=>new(x,z,i);
    static void Fork(Plan p,int bay,float x,float z,float bendX,float bendZ) =>
        p.Lane(At(x,z),At(bendX,bendZ),Entry(bay,-22),Entry(bay));
    static void Gate(Plan p,float z){
        p.Anchor=p.Wall("West gate",-9,z,83);
        p.Wall("East gate",9.6f,z+1,92);
        p.Add("ConcreteBarrier1","Entry marker",-4.8f,z-4,-8);
        p.Add("ConcreteBarrier1","Exit marker",5.4f,z+3,8);
    }
    static int Yard(Plan p,float x,float z){
        int net=p.Add("camoNet1","Workshop canopy",x,z);
        p.Add("Container4","Stores",x+4.9f,z);
        p.Add("Container2","Parts",x+2.1f,z);
        p.Wall("Stores screen",x+10,z-1,2);
        p.Add("ConcreteBarrier1","Workshop bollard",x-6,z-6,-5);
        return net;
    }
    static int Post(Plan p,float x,float z,bool search){
        var bank=p.Wall(search?"Sensor screen":"Command screen",x,z+9,90);
        p.Wall(search?"Sensor return":"Command return",x+(search?10:-10),z+2,search?-9:9);
        p.Add(search?Watch:Relay,search?"Watchtower":"Relay",x,z,0);
        return bank;
    }
    static void CommandApproach(Plan p,int anchor,float x,float z,float bx,float bz) =>
        p.Lane(At(x,z),At(bx,bz),Entry(anchor,0,18),Entry(anchor,0,10));
    static int Raised(Plan p,string key,string label,float x,float z,float yaw=0){
        int deck=p.Add("ContainerStack1",label+" platform",x,z,yaw);
        p.Add(key,label,x,z,yaw,deck);
        return deck;
    }
    static Plan Stand(string id,string key,string label){
        var p=new Plan(id,"Raised "+label);
        p.Anchor=Raised(p,key,label,0,0);
        p.Lane(At(0,-45),Entry(p.Anchor,-27));
        return p;
    }
    static Plan Full(bool permanent=false){
        var p=permanent?new Plan("97P","RAM-97 permanent base"):new Plan("97A","RAM-97 field battery");
        Gate(p,-81);
        int radar=permanent?Raised(p,Fcr,"Turntable",-7,73,-8):p.Bay(Fcr,"Turntable",-7,73,-8);
        int a=p.Bay(Tel,"West 1",-62,49,-43);
        int b=p.Bay(Tel,"East 1",54,60,55);
        int c=p.Bay(Tel,"West 2",-83,-8,-77);
        int d=p.Bay(Tel,"East 2",86,5,96);
        int w=p.Bay(Short,"Boltstrike-M",-54,-61,-142,true);
        int e=p.Bay(Gun,"Thunderclap",72,-49,112,true);
        int search=permanent?Raised(p,Watch,"Watchtower",33,16):Post(p,31,4,true), cabin=Post(p,-29,0,false);
        int shop=Yard(p,23,-50);
        if(permanent)p.Lane(At(0,-100),At(0,-76),At(-5,-50),At(0,-24),At(0,16),Entry(radar,-34),Entry(radar,-27));
        else p.Lane(At(3,-100),At(0,-76),At(-5,-50),At(0,-24),At(0,16),Entry(radar,-23),Entry(radar));
        Fork(p,a,0,16,-29,21);Fork(p,b,-2,36,23,39);
        Fork(p,c,0,-24,-37,-22);Fork(p,d,0,-24,42,-20);
        Fork(p,w,-4,-52,-22,-35);Fork(p,e,41,-20,45,-37);
        if(permanent)p.Lane(At(33,-22),Entry(search,-27));
        else CommandApproach(p,search,31,-21,31,-15);
        CommandApproach(p,cabin,-29,-22,-29,-17);
        p.Lane(At(-1,-67),At(19,-65),Entry(shop,-8,-2),Entry(shop,0,-2));
        if(permanent)Garrison(p);
        return p;
    }
    static int House(Plan p,string label,float x,float z,float yaw=0) =>
        p.Add("ContainerStack1",label,x,z,yaw);
    static void Pair(Plan p,string kind,float x,float z){
        bool food=kind=="H";
        int first=House(p,food?"Canteen":kind=="A"?"Headquarters":"Quarters",x,z,food?180:0);
        int other=House(p,food?"Kitchen":kind=="A"?"Personnel":"Barracks",food?x+14:x,food?z:z-(kind=="A"?14:18),food?180:0);
        if(p.Id!="97P")p.Anchor=first;
        if(food){
            p.Lane(At(x-12,z-18),At(x-12,z-4),Entry(first,-2,5));
            p.Lane(At(x-12,z-13),At(x+22,z-13),At(x+22,z),Entry(other,0,-5));
        }else{
            p.Lane(At(x+11,z-25),At(x+11,z-7),At(x+11,z+1),Entry(first,1,5));
            p.Lane(At(x+11,z-(kind=="A"?14:18)),Entry(other,0,5));
        }
    }
    static void Checkpoint(Plan p,float z){
        p.Add("Container4","Checkpoint",11,z+16,180);
        bool baseSite=p.Id=="97P"||p.District;
        p.Add("ConcreteBarrier1","Gate west",baseSite?.8f:-5,z+4,-8);
        p.Add("ConcreteBarrier1","Gate east",baseSite?9.25f:5,z+8,6);
    }
    const float Span=9.95f;
    static int Fence(Plan p,string name,float x,float z,float yaw)=>
        p.Add("ConcreteWall1x5",name,x,z,yaw);
    static void Garrison(Plan p){
        // A four-sided enclosure of stock panels. Each run has its own local grade.
        float west=-12*Span, south=-17*Span, north=11*Span;
        for(int i=0;i<24;i++){
            var x=west+(i+.5f)*Span;
            Fence(p,"North fence "+i,x,north,90);
            if(i!=12)Fence(p,"South fence "+i,x,south,90);
        }
        for(int i=0;i<28;i++){
            float z=south+(i+.5f)*Span;
            Fence(p,"West fence "+i,west,z,0);
            Fence(p,"East fence "+i,-west,z,0);
        }
        p.Add("guardTower1","Northwest tower",-111,101,315);
        p.Add("guardTower1","Northeast tower",111,101,45);
        p.Add("guardTower1","Southwest tower",-111,-160,225);
        p.Add("guardTower1","Gate tower",-16,-160,180);
        Checkpoint(p,south);
        Pair(p,"A",-31,-103);
        Pair(p,"H",33,-110);
        Pair(p,"Q",-69,-112);
        p.Lane(At(5,south-8),At(5,south+12),At(0,-128),At(0,-86));
        p.Lane(At(9,south-31),At(5,south-20),At(5,south-5));
        p.Lane(At(-58,-137),At(-34,-128),At(0,-128),At(21,-128));
        p.Lane(At(-58,-112),At(-57,-90),At(-21,-89),At(.7f,-92));
        p.Lane(At(4,-154),At(9,-154));
    }
    static Plan Annex(string id,string label){
        var p=new Plan(id,label);
        if(id=="K"){
            Checkpoint(p,0);
            p.Anchor=Fence(p,"Gate panel west",-14.925f,0,90);
            Fence(p,"Gate panel east",14.925f,0,90);
            p.Add("guardTower1","Gate tower",-16,9,180);
            p.Lane(At(0,-9),At(0,24));p.Lane(At(0,15),At(9,15));
            p.Lane(At(0,-22),At(0,-6));p.Lane(At(0,21),At(0,35));
        }else if(id=="W"){
            for(int i=0;i<4;i++)Fence(p,"Fence "+i,(i-1.5f)*Span,0,90);
        }else Pair(p,id,id=="H"?-7:0,id=="A"?7:id=="Q"?9:0);
        return p;
    }
    static Plan Long(){
        var p=new Plan("97B","RAM-97 section");
        Gate(p,-33);
        int r=p.Bay(Fcr,"Turntable",0,38);
        int a=p.Bay(Tel,"West launcher",-47,3,-83);
        int b=p.Bay(Tel,"East launcher",47,1,88);
        p.Lane(At(0,-47),At(0,3),Entry(r));
        Fork(p,a,0,-16,-10,0);Fork(p,b,0,-16,10,-2);
        return p;
    }
    static Plan Medium(){
        var p=new Plan("42A","Stormguard battery");
        Gate(p,-53);
        int a=p.Bay(Storm,"West launcher",-59,10,-70,true);
        int b=p.Bay(Storm,"North launcher",0,57,0,true);
        int c=p.Bay(Storm,"East launcher",61,11,70,true);
        int command=Post(p,-24,7,false), radar=Post(p,25,10,true);
        int supply=Yard(p,-29,-36);
        p.Lane(At(0,-67),At(0,-31),At(-1,-8),At(0,18),Entry(b));
        Fork(p,a,-1,-16,-41,-14);Fork(p,c,-1,-16,41,-12);
        CommandApproach(p,command,-24,-15,-24,-12);
        CommandApproach(p,radar,25,-14,25,-10);
        p.Lane(At(0,-44),At(-10,-52),At(-30,-51),Entry(supply,-7,-2),Entry(supply,0,-2));
        return p;
    }
    static Plan Small(){
        var p=new Plan("42B","Stormguard pair");
        Gate(p,-24);
        int a=p.Bay(Storm,"West launcher",-29,14,-55,true);
        int b=p.Bay(Storm,"East launcher",29,14,55,true);
        p.Lane(At(0,-39),At(0,-8));
        Fork(p,a,0,-11,-7,-4);Fork(p,b,0,-11,7,-4);
        return p;
    }
    static Plan Module(string id,string label,string key){
        var p=new Plan(id,label);
        if(key==Watch || key==Relay) {
            int wall=Post(p,0,0,key==Watch);
            p.Lane(At(0,-22),Entry(wall,0,10));
        }else if(key=="yard"){
            int net=Yard(p,0,0);p.Lane(At(-2,-23),Entry(net,0,-2));
        }else if(key=="gate"){
            Gate(p,0);p.Lane(At(0,-14),At(0,14));
        }else{
            int bay=p.Bay(key,label,0,0,0,key==Storm||key==Gun||key==Short);
            p.Lane(At(0,-29),Entry(bay));
        }
        return p;
    }
    static Plan[] Layouts()=>new[]{
        Cantonment(),Full(),Long(),Medium(),Small(),Cantonment(true),LargeBase(),
        Module("L","RAM-97 bay",Tel),Module("F","Turntable bay",Fcr),
        Module("T","Stormguard bay",Storm),Module("B","Boltstrike-M bay",Short),
        Module("D","Thunderclap bay",Gun),Module("R","Watchtower post",Watch),
        Module("C","Relay post",Relay),Module("S","Covered stores","yard"),Module("G","Gate and lane","gate"),
        SupportModule(true),SupportModule(false),LauncherGroup(),
        Annex("H","Canteen and kitchen"),Annex("A","Administration"),Annex("K","Guarded entrance"),
        Annex("W","Perimeter fence"),Annex("Q","Barracks"),
        Stand("VP",Watch,"Watchtower"),Stand("FP",Fcr,"Turntable"),Stand("LP",Lookout,"Lookout"),
        Munitions(),ServiceBay(),FieldMagazine()
    };
}

