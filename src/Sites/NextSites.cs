using System;
using System.Collections.Generic;
using UnityEngine;

namespace Pala.Sites;

// Third edition of the complete sites ("C "). Editions without a marker and
// with "B " stay exactly as they were, only to read existing missions.
internal static partial class Catalog {
    internal const string NextRevision="C ";

    // Menu text only. Saved missions use the ID, never the title.
    static readonly Dictionary<string,string> titles=new(StringComparer.Ordinal){
        ["42B"]="[Field] [Small] Stormguard pair",
        ["42C"]="[Field] [Small] Stormguard and Thunderclap",
        ["45C"]="[Field] [Small] Point defence section",
        ["97C"]="[Field] [Small] RAM-97 light section",
        ["97B"]="[Field] [Small] RAM-97 section",
        ["42D"]="[Field] [Medium] Stormguard section",
        ["42A"]="[Field] [Medium] Stormguard battery",
        ["97D"]="[Field] [Medium] RAM-97 defended section",
        ["97A"]="[Field] [Large] RAM-97 battery",
        ["97M"]="[Field] [Large] Mixed battery",
        ["42R"]="[Permanent] [Medium] Stormguard base",
        ["97R"]="[Permanent] [Large] RAM-97 base",
        ["97E"]="[Permanent] [Large] RAM-97 base +",
        ["97X"]="[Permanent] [Extra large] RAM-97 base",
        ["43C"]="[Support] [Small] Radar post",
    };
    internal static string MenuTitle(Plan p)=>
        titles.TryGetValue(p.Id,out var name)?name:"[Part] "+p.Title;

    // The fifteen sites in menu order, then the single pieces unchanged.
    static Plan[] MenuPlans(){
        Plan Old(string id)=>Revise(Array.Find(All,p=>p.Id==id));
        Plan New(Plan p){p.Revision=NextRevision;return p;}
        var list=new List<Plan>{
            Old("42B"),New(StormAndGun()),New(PointDefence()),New(LightSection()),Old("97B"),
            New(StormSection()),Old("42A"),New(DefendedSection()),
            Old("97A"),New(MixedBattery()),
            New(StormBase()),Old("97R"),Old("97E"),Old("97X"),
            New(RadarPost())
        };
        foreach(var p in All)if(!p.Complete)list.Add(p);
        return list.ToArray();
    }

    static int Find(Plan p,string name){
        int i=p.Pieces.FindIndex(v=>v.Name==name);
        if(i<0)throw new InvalidOperationException(p.Id+" has no piece named "+name);
        return i;
    }
    static void Move(Plan p,string name,float x,float z,float yaw){
        int i=Find(p,name);var old=p.Pieces[i];
        p.Pieces[i]=new Piece(old.Key,old.Name,x,z,yaw,old.Seat);
    }
    // Three walls, open on the side that faces the road. "side" is the local x
    // direction of the back wall. The existing screen becomes that back wall.
    static void Enclose(Plan p,string label,string screen,int side=1){
        var load=p.Pieces[Find(p,label+" ammunition")];
        float back=load.Key=="MunitionsContainer1"?3.4f:2.75f;
        var q=Quaternion.Euler(0,load.Yaw,0);
        Vector3 Spot(float x,float z)=>load.Offset+q*new Vector3(side*x,0,z);
        var b=Spot(back,0);
        Move(p,screen,b.x,b.z,load.Yaw);
        EndWalls(p,label,load.Offset,load.Yaw,back,side);
    }
    static void EndWalls(Plan p,string label,Vector3 at,float yaw,float back,int side){
        var q=Quaternion.Euler(0,yaw,0);
        var l=at+q*new Vector3(side*(back-4.1f),0,5.9f);
        var r=at+q*new Vector3(side*(back-4.1f),0,-5.9f);
        p.Wall(label+" left screen",l.x,l.z,yaw+90);
        p.Wall(label+" right screen",r.x,r.z,yaw+90);
    }
    // A new store: ammunition with a back wall at local +x and two end walls.
    static void Store(Plan p,string label,float x,float z,float yaw,bool container=false){
        float back=container?3.4f:2.75f;
        var at=new Vector3(x,0,z);
        p.Add(container?"MunitionsContainer1":"MunitionsPallet1",label+" ammunition",x,z,yaw);
        var b=at+Quaternion.Euler(0,yaw,0)*new Vector3(back,0,0);
        p.Wall(label+" screen",b.x,b.z,yaw);
        EndWalls(p,label,at,yaw,back,1);
    }
    static void SpurTo(Plan p,int bay,params Knot[] lead){
        var k=new List<Knot>(lead){Entry(bay,-23),Entry(bay,-10)};
        p.Route(Road.Spur,k.ToArray());
    }
    // Same workshop as the current 42A and 97A, with its covered container.
    static int StockedYard(Plan p,float x,float z){
        int net=Yard(p,x,z);
        p.Add("MunitionsContainer1","Workshop canopy ammunition",x-5,z+1,0);
        return net;
    }

    static Plan Revise(Plan issued){
        var p=issued.WithSupplies();
        p.Revision=NextRevision;
        switch(p.Id){
        case "42B":
            Enclose(p,"Section reserve","Section service screen",-1);
            break;
        case "97B":
            Enclose(p,"Section","Section screen");
            break;
        case "42A":{
            // The end walls would stand on the east lane, so step back 4 m.
            Move(p,"East issue ammunition",17.4f,-26,85);
            Enclose(p,"East issue","East issue screen");
            // The workshop lane brushed the west gate wall.
            for(int i=0;i<p.Paths.Count;i++){
                var path=p.Paths[i];
                if(path.Length<4||path[1].Relative>=0||path[1].Offset!=new Vector3(-10,0,-52))continue;
                p.Paths[i]=new[]{At(0,-40),At(-12,-46),At(-30,-50),path[path.Length-1]};
            }
            break;
        }
        case "97A":{
            Enclose(p,"Western issue","Western issue screen");
            Enclose(p,"Eastern issue","Eastern issue screen");
            int gun=p.Bay(Gun,"North Thunderclap",-48,112,-22,true);
            p.Lane(At(-1.5f,31),At(-24,40),At(-36,72),Entry(gun,-22),Entry(gun));
            break;
        }
        case "97R":case "97E":{
            Enclose(p,"Western issue","Western issue screen");
            Enclose(p,"Eastern issue","Eastern issue screen");
            int gun=p.Bay(Gun,"North Thunderclap",-62,118,-28,true);
            SpurTo(p,gun,At(-34,49),At(-45,72));
            break;
        }
        case "97X":{
            Enclose(p,"West court","West court screen");
            Enclose(p,"North court","North court screen");
            Enclose(p,"East court","East court screen");
            // Clear of the west tower, and room for the new gun beside it.
            Move(p,"Boltstrike-M bank",-185,-118,-115);
            Move(p,"Boltstrike-M",-185,-118,-115);
            int bolt=Find(p,"Boltstrike-M bank");
            for(int i=0;i<p.Paths.Count;i++){
                var path=p.Paths[i];
                if(path[path.Length-1].Relative!=bolt)continue;
                p.Paths[i]=new[]{At(-124,-132),At(-144,-116),Entry(bolt,-23),Entry(bolt,-10)};
            }
            int gun=p.Bay(Gun,"West Thunderclap",-230,2,-68,true);
            SpurTo(p,gun,At(-107,13),At(-150,24),At(-185,8));
            break;
        }
        default:throw new InvalidOperationException("No third edition for "+p.Id);
        }
        return p;
    }

    static Plan StormAndGun(){
        var p=new Plan("42C","Stormguard and Thunderclap");
        Gate(p,-24);
        int a=p.Bay(Storm,"Launcher",-29,14,-40,true), b=p.Bay(Gun,"Thunderclap",29,14,55,true);
        p.Lane(At(0,-39),At(0,-8));
        Fork(p,a,0,-11,-7,-4);Fork(p,b,0,-11,7,-4);
        Store(p,"Section",0,13,-90);
        return p;
    }
    static Plan PointDefence(){
        var p=new Plan("45C","Point defence section");
        Gate(p,-24);
        int a=p.Bay(Gun,"West Thunderclap",-37,6,-80,true), b=p.Bay(Gun,"East Thunderclap",37,6,80,true);
        int c=p.Bay(Short,"Boltstrike-M",0,40,0,true);
        p.Lane(At(0,-39),At(0,-8),Entry(c,-22),Entry(c));
        Fork(p,a,0,-11,-9,-2);Fork(p,b,0,-11,9,-2);
        Store(p,"Section",13,16,0);
        return p;
    }
    static Plan LightSection(){
        var p=new Plan("97C","RAM-97 light section");
        Gate(p,-33);
        int a=p.Bay(Tel,"Quad launcher",-40,8,-70), b=p.Bay(Gun,"Thunderclap",40,8,70,true);
        SupportPost(p,true,0,31);
        p.Lane(At(0,-47),At(0,-8),At(0,10),At(0,25));
        Fork(p,a,0,-14,-10,-3);Fork(p,b,0,-14,10,-3);
        Store(p,"Section",13,15,0,true);
        return p;
    }
    static Plan StormSection(){
        var p=new Plan("42D","Stormguard section");
        Gate(p,-49);
        int a=p.Bay(Storm,"West launcher",-27,45,-25,true), b=p.Bay(Storm,"East launcher",27,45,25,true);
        int w=p.Bay(Gun,"West Thunderclap",-61,-4,-95,true), e=p.Bay(Gun,"East Thunderclap",61,-4,95,true);
        int command=Post(p,-21,3,false);
        p.Lane(At(0,-64),At(0,-30),At(0,2),At(0,14));
        Fork(p,a,0,8,-9,16);Fork(p,b,0,8,9,16);
        Fork(p,w,0,-20,-30,-16);Fork(p,e,0,-20,30,-16);
        p.Lane(At(-21,-17),At(-21,-10),Entry(command,0,10));
        Store(p,"Section",15,0,0,true);
        return p;
    }
    static Plan DefendedSection(){
        var p=new Plan("97D","RAM-97 defended section");
        Gate(p,-61);
        int r=p.Bay(Fcr,"Turntable",0,66);
        int a=p.Bay(Tel,"West launcher",-55,36,-55), b=p.Bay(Tel,"East launcher",55,36,55);
        int w=p.Bay(Gun,"West Thunderclap",-64,-26,-110,true), e=p.Bay(Gun,"East Thunderclap",64,-26,110,true);
        int command=Post(p,-23,-2,false);
        p.Lane(At(0,-76),At(0,-40),At(0,0),At(0,26),Entry(r,-22),Entry(r));
        Fork(p,a,0,14,-24,22);Fork(p,b,0,14,24,22);
        Fork(p,w,0,-40,-28,-38);Fork(p,e,0,-40,28,-38);
        p.Lane(At(-14,-39.5f),At(-23,-27),At(-23,-15),Entry(command,0,10));
        Store(p,"South",14,-12,0,true);Store(p,"North",14,40,0);
        return p;
    }
    static Plan MixedBattery(){
        var p=new Plan("97M","Mixed battery");
        Gate(p,-71);
        int r=p.Bay(Fcr,"Turntable",0,56);
        int n=p.Bay(Gun,"North Thunderclap",0,114,0,true), e=p.Bay(Gun,"East Thunderclap",66,-38,115,true);
        int a=p.Bay(Storm,"West Stormguard",-58,80,-35,true), b=p.Bay(Storm,"East Stormguard",58,80,35,true);
        int c=p.Bay(Tel,"West launcher",-82,20,-72), d=p.Bay(Tel,"East launcher",82,20,72);
        int command=Post(p,-27,2,false), shop=StockedYard(p,-30,-48);
        p.Lane(At(0,-88),At(0,-56),At(0,-24),At(0,14),Entry(r,-22),Entry(r));
        p.Lane(At(0,10),At(18,24),At(24,56),At(17,82),Entry(n,-20),Entry(n));
        p.Lane(At(0,14),At(-24,26),At(-36,46),Entry(a,-22),Entry(a));
        Fork(p,b,23,48,36,54);
        Fork(p,c,0,-24,-46,-20);Fork(p,d,0,-24,46,-8);Fork(p,e,0,-24,28,-24);
        p.Lane(At(-14,-22),At(-27,-20),Entry(command,0,10));
        p.Lane(At(0,-62),At(-12,-66),At(-29,-64),Entry(shop,-8,-2));
        Store(p,"East",38,31,205,true);Store(p,"West",-46,20,-10);
        return p;
    }
    static Plan RadarPost(){
        var p=new Plan("43C","Radar post");
        Gate(p,-24);
        int gun=p.Bay(Gun,"Thunderclap",0,56,0,true);
        int sensor=Post(p,-27,6,true), command=Post(p,27,6,false);
        p.Lane(At(0,-39),At(0,-8),At(0,20),Entry(gun,-22),Entry(gun));
        CommandApproach(p,sensor,0,-18,-24,-17);CommandApproach(p,command,0,-18,24,-17);
        Store(p,"Section",13,24,0);
        return p;
    }
    // Permanent. Add "42R" to Plan.District so it gets paved roads, the wide
    // tree clearance, the base checkpoint and the 12 t magazine.
    static Plan StormBase(){
        var p=new Plan("42R","Stormguard base");
        p.Anchor=p.Wall("West gate",-9,-62,83);
        p.Wall("East gate",9.6f,-61,92);
        int n=p.Bay(Storm,"North launcher",0,86,0,true);
        int w=p.Bay(Storm,"West launcher",-74,20,-75,true), e=p.Bay(Storm,"East launcher",74,20,75,true);
        int g=p.Bay(Gun,"North Thunderclap",-56,78,-35,true), h=p.Bay(Gun,"East Thunderclap",76,-36,112,true);
        int watch=Raised(p,Watch,"Watchtower",22,24), command=Post(p,-22,12,false);
        int magazine=p.Add("ammunitionBunker","Magazine",74,-90,-90), shop=StockedYard(p,29,-65);
        p.Route(Road.Approach,At(-6,-172),At(1,-163),At(5,-154),At(5,-143));
        p.Route(Road.Avenue,At(5,-147),At(5,-129),At(4,-112),At(0,-88),At(0,-48));
        p.Route(Road.Service,At(0,-48),At(-38,-43),At(-49,-8),At(-40,32),At(0,50),
            At(40,34),At(49,-6),At(38,-43),At(0,-48));
        p.Route(Road.Service,At(0,-48),At(0,2),At(0,50),Entry(n,-23),Entry(n,-10));
        SpurTo(p,g,At(-24,42),At(-36,50));
        SpurTo(p,w,At(-47,6),At(-50,12));
        SpurTo(p,e,At(47,6),At(50,12));
        SpurTo(p,h,At(44,-24),At(48,-26));
        p.Route(Road.Spur,At(0,-22),At(14,-21),At(22,-16),Entry(watch,-29));
        p.Route(Road.Spur,At(0,-14),At(-22,-12),Entry(command,0,10));
        p.Route(Road.Spur,At(0,-86),At(34,-88),Entry(magazine,16));
        p.Route(Road.Spur,At(26,-87.5f),At(27,-80),Entry(shop,-8,-2));
        p.Route(Road.Service,At(4,-112),At(-72,-112),At(-72,-70),At(-1,-70));
        int office=House(p,"Headquarters",-20,-91), mess=House(p,"Canteen",-39,-91,180), beds=House(p,"Barracks",-57,-91);
        p.Route(Road.Walk,Entry(office,0,3.5f),At(-10,-91),At(-1,-91));
        p.Route(Road.Walk,Entry(mess,4.06f,3.5f),At(-48,-95),Entry(beds,-4.88f,3.5f));
        p.Route(Road.Walk,At(-48,-112),At(-48,-95),At(-48,-70));
        Store(p,"Loop",-20,-26,180);
        void Run(string edge,int x,int z,int dx,int dz,int gap=-1){
            int steps=Mathf.RoundToInt(Mathf.Sqrt(dx*dx+dz*dz));
            float angle=Mathf.Atan2(dx,dz)*Mathf.Rad2Deg;
            for(int j=0;j<steps;j++)if(j!=gap)
                Fence(p,edge+" fence "+j,Span*(x+dx*((j+.5f)/steps)),Span*(z+dz*((j+.5f)/steps)),angle);
        }
        Run("South",-11,-13,22,0,11);
        Run("East",11,-13,0,20);
        Run("Northeast",11,7,-3,4);
        Run("North",8,11,-16,0);
        Run("Northwest",-8,11,-3,-4);
        Run("West",-11,7,0,-20);
        p.Add("guardTower1","Northwest tower",-84,82,315);
        p.Add("guardTower1","Northeast tower",84,82,45);
        p.Add("guardTower1","Southeast tower",99,-120,135);
        p.Add("guardTower1","Gate tower",-12,-120,180);
        Checkpoint(p,-13*Span);
        return p;
    }
}
