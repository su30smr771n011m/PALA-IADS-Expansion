using UnityEngine;
namespace Pala.Sites;

internal static partial class Catalog {
    static int SupportPost(Plan p,bool lookout,float x,float z){
        var name=lookout?"Lookout":"Static";
        var anchor=p.Add(lookout?Lookout:Static,name,x,z);
        p.Wall(name+" screen",x,z+9,90);
        p.Wall(name+" return",x+(lookout?-10:10),z+1,lookout?7:-7);
        return anchor;
    }
    static Plan SupportModule(bool lookout){
        var p=new Plan(lookout?"LO":"EW",lookout?"Lookout post":"Static post");
        // A persistent scenery anchor so manoeuvring the vehicle never drags a road.
        SupportPost(p,lookout,0,0);
        p.Anchor=1;
        p.Route(Road.Spur,At(0,-27),At(0,-6));
        return p;
    }
    // Three differently oriented courts. Coordinates in each court's local frame
    // let the service loop and the traffic lanes turn together as a module.
    static Knot Court(Plan p,string name,float x,float z,float yaw,float bend){
        var q=Quaternion.Euler(0,yaw,0);
        Vector3 Center(float u,float v)=>new Vector3(x,0,z)+q*new Vector3(u,0,v);
        Knot K(float u,float v){var c=Center(u,v);return At(c.x,c.z);}
        int Bay(string side,float u,float v,float angle){
            var c=Center(u,v);
            return p.Bay(Tel,name+" "+side,c.x,c.z,yaw+angle);
        }
        int left=Bay("left",-51,32+bend,-47);
        int center=Bay("end",0,64,4);
        int right=Bay("right",52,38-bend,45);
        // One closed drive. Give its access road a separate line so the
        // terrain trim can see and interrupt the verge at the junction.
        var throat=K(0,-15);
        p.Route(Road.Service,throat,K(-8,-15),K(-22,-4),
            K(-29,6),K(-27,18),K(-12,29),K(0,32),K(16,29),
            K(28,21),K(30,8),K(23,-3),K(8,-15),throat);
        p.Route(Road.Spur,K(-28,10),Entry(left,-22),Entry(left,-10));
        p.Route(Road.Spur,K(0,31),Entry(center,-22),Entry(center,-10));
        p.Route(Road.Spur,K(29,14),Entry(right,-22),Entry(right,-10));
        return throat;
    }
    static Plan LauncherGroup(){
        var p=new Plan("LG","Launcher group");
        var throat=Court(p,"Court",0,0,0,0);
        p.Route(Road.Service,At(0,-39),throat);
        p.Anchor=0;
        return p;
    }
    static Plan LargeBase(){
        var p=new Plan("97X","RAM-97 large base");
        p.Anchor=p.Wall("West gate",-9,-112,83);
        p.Wall("East gate",8,-111,94);
        var westMouth=Court(p,"West",-165,96,-53,3);
        var northMouth=Court(p,"North",36,163,8,-4);
        var eastMouth=Court(p,"East",168,53,71,0);
        int fcr=Raised(p,Fcr,"Turntable",28,80,4);
        int radar=Raised(p,Watch,"Watchtower",-6,33);
        int west=p.Bay(Fcr,"West Turntable",-101,90,-22);
        int relay=Post(p,-23,-9,false);
        int lookout=Raised(p,Lookout,"Lookout",-48,56);
        SupportPost(p,false,64,-32);
        int bolt=p.Bay(Short,"Boltstrike-M",-178,-39,-95,true);
        int hail=p.Bay(Gun,"Thunderclap",169,-74,108,true);

        // A single paved spine with two bypasses. The terminal branches meet
        // the three service loops at the exact unrounded ends of their throats.
        p.Route(Road.Avenue,At(5,-228),At(5,-204),At(0,-176),At(0,-110),At(0,-66));
        p.Route(Road.Approach,At(-8,-257),At(1,-245),At(5,-236),At(5,-224));
        p.Route(Road.Service,At(0,-67),At(0,-36),At(13,-7),At(16,21),At(0,65),
            At(-4,96),At(16,110),At(30.57f,124.38f),northMouth);
        p.Route(Road.Service,At(0,-64),At(-53,-64),At(-106,-43),
            At(-118,-16),At(-107,13),At(-108,42),At(-133.85f,72.53f),westMouth);
        p.Route(Road.Service,At(0,-64),At(79,-64),At(110,-53),At(119,-27),
            At(106,7),At(117,23),At(131.12f,40.30f),eastMouth);
        p.Route(Road.Service,At(-109,42),At(-74,24),At(-33,19),At(-14,13),At(-14,-7),At(-6,-7),At(13,-7));
        p.Route(Road.Service,At(15,18),At(49,26),At(85,19),At(106,7));
        p.Route(Road.Spur,At(-99,-46),At(-132,-44),Entry(bolt,-23),Entry(bolt,-10));
        p.Route(Road.Spur,At(111,-51),At(128,-59),Entry(hail,-23),Entry(hail,-10));
        p.Route(Road.Spur,At(-108,41),At(-91,48),Entry(west,-24),Entry(west,-10));
        p.Route(Road.Spur,At(11,32),At(24,41),Entry(fcr,-29));
        p.Route(Road.Spur,At(-6,-7),Entry(radar,-29));
        p.Route(Road.Spur,At(2,-28),At(-12,-28),Entry(relay,0,10));
        p.Route(Road.Spur,At(-48,21),Entry(lookout,-29));
        p.Route(Road.Spur,At(64,-64),At(64,-38));
        ServiceYards(p);
        LargePerimeter(p);
        return p;
    }
    static void ServiceYards(Plan p){
        // Offices and quarters share an inner court. The separate workshop
        // district is reached from a truck loop, outside the pedestrian paths.
        var office=House(p,"Headquarters",-42,-131);
        var payroll=House(p,"Personnel",-42,-163);
        var mess=House(p,"Canteen",-74,-136,180);
        var kitchen=House(p,"Kitchen",-74,-159,180);
        var beds=House(p,"Quarters",-103,-136);
        var dorm=House(p,"Barracks",-103,-159);
        p.Route(Road.Service,At(4,-192),At(-22,-192),At(-111,-192),At(-124,-176),
            At(-124,-118),At(-104,-103),At(-70,-103),At(-36,-98),At(0,-98));
        p.Route(Road.Spur,At(-56,-192),At(-56,-145),At(-56,-101));
        p.Route(Road.Walk,At(-29,-192),At(-29,-147),At(-29,-99));
        p.Route(Road.Walk,At(-89,-192),At(-89,-103));
        p.Route(Road.Walk,At(-124,-147),At(-56,-147),At(0,-147));
        p.Route(Road.Walk,Entry(office,0,3.5f),At(-29,-131),At(0,-131));
        p.Route(Road.Walk,Entry(payroll,-4.88f,3.5f),At(-29,-168));
        p.Route(Road.Walk,Entry(mess,4.06f,3.5f),At(-89,-140),Entry(beds,-4.88f,3.5f));
        p.Route(Road.Walk,Entry(dorm,-4.88f,3.5f),At(-89,-164),At(-89,-154),Entry(kitchen,-4.88f,3.5f));
        p.Route(Road.Walk,At(-12,-207),At(-9,-202),At(5,-202),At(11,-202));

        int shop=Yard(p,97,-151);
        int garage=p.Add("camoNet1","Service bay",117,-151);
        p.Add("Container4","Vehicle supplies",122,-151);
        p.Add("Container2","Workshop spares",112,-148);
        p.Add("Container4","Workshop office",98,-130,90);
        p.Add("Container4","Tool store",117,-130,90);
        int bunker=p.Add("ammunitionBunker","Magazine",187,-135,-90);
        p.Route(Road.Service,At(4,-194),At(44,-194),At(80,-183),At(139,-183),At(150,-167),
            At(150,-117),At(137,-100),At(102,-96),At(76,-64));
        p.Route(Road.Service,At(0,-126),At(50,-126),At(79,-111),At(113,-111),At(150,-115));
        p.Route(Road.Service,At(79,-111),At(79,-158),At(90,-168),At(150,-168));
        p.Route(Road.Spur,At(150,-135),Entry(bunker,17));
        p.Route(Road.Spur,At(95,-168),Entry(shop,-4,-2));
        p.Route(Road.Spur,At(115,-168),Entry(garage,-4,-2));
        int field=p.Add("camoNet1","West shelter",-141,-11);
        p.Add("Container4","West stores",-136,-11);
        p.Add("Container2","Recovery spares",-146,-7);
        p.Route(Road.Spur,At(-112,-27),At(-134,-27),Entry(field,-4,-2));
    }
    static void LargePerimeter(Plan p){
        void Run(string edge,int x,int z,int dx,int dz,int gap=-1){
            int steps=Mathf.RoundToInt(Mathf.Sqrt(dx*dx+dz*dz));
            float angle=Mathf.Atan2(dx,dz)*Mathf.Rad2Deg;
            for(int i=0;i<steps;i++)if(i!=gap)
                Fence(p,edge+" fence "+i,Span*(x+dx*((i+.5f)/steps)),Span*(z+dz*((i+.5f)/steps)),angle);
        }
        Run("South",-20,-22,40,0,20);
        Run("Southeast",20,-22,8,6);
        Run("East",28,-16,0,30);
        Run("Northeast",28,14,-9,12);
        Run("North",19,26,-41,0);
        Run("Northwest",-22,26,-6,-8);
        Run("West",-28,18,0,-34);
        Run("Southwest",-28,-16,8,-6);
        p.Add("guardTower1","Northwest tower",-214,244,320);
        p.Add("guardTower1","Northeast tower",183,244,45);
        p.Add("guardTower1","East tower",264,12,90);
        p.Add("guardTower1","West tower",-264,-26,270);
        p.Add("guardTower1","Southeast tower",195,-206,135);
        p.Add("guardTower1","Gate tower",-12,-207,180);
        Checkpoint(p,-22*Span);
    }
}
