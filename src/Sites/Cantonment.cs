using UnityEngine;
namespace Pala.Sites;

internal static partial class Catalog {
    static Plan Cantonment(bool enhanced=false){
        var p=enhanced?new Plan("97E","RAM-97 permanent +"):new Plan("97R","RAM-97 permanent base");
        // The vehicle loop has two exits into the cantonment. Its large-radius
        // bends clear the fixed ramp toes. A six-metre throat connects the gate.
        p.Anchor=p.Wall("West gate",-9,-89,83);
        p.Wall("East gate",8,-88,94);
        int fire=Raised(p,Fcr,"Turntable",-10,91,-8);
        int watch=Raised(p,Watch,"Watchtower",39,25);
        int a=p.Bay(Tel,"West 1",-92,64,-61);
        int b=p.Bay(Tel,"East 1",53,95,26);
        int c=p.Bay(Tel,"West 2",-119,-9,-101);
        int d=p.Bay(Tel,"East 2",109,30,74);
        int w=p.Bay(Short,"Boltstrike-M",-81,-66,-117,true);
        int e=p.Bay(Gun,"Thunderclap",104,-45,118,true);
        int relay=Post(p,-30,8,false);
        int shop=Yard(p,37,-124);
        int annex=p.Add("camoNet1","Repair shelter",54,-124);
        p.Add("Container2","Workshop spares",59,-124);
        p.Add("Container4","Tool store",48,-111,90);
        p.Add("Container4","Workshop office",35,-111,90);
        // The stock shutter is on the +Z face, set back into the berm.
        int magazine=p.Add("ammunitionBunker","Magazine",100,-125,-90);

        p.Route(Road.Avenue,At(5,-198),At(5,-175),At(5,-158),At(0,-132),At(0,-90),At(1,-57));
        p.Route(Road.Approach,At(-9,-227),At(1,-216),At(5,-205),At(5,-194));
        p.Route(Road.Service,At(1,-57),At(-37,-60),At(-80,-32),At(-70,12),At(-54,35),
            At(-26,53),At(2,54),At(47,50),At(72,12),At(75,-21),At(45,-51),At(29,-57),At(1,-57));
        p.Route(Road.Service,At(1,-57),At(-2,-32),At(0,-6),At(9,22),At(-5,54),Entry(fire,-29));
        p.Route(Road.Service,At(-1,-19),At(28,-17),At(39,-14),Entry(watch,-29));
        p.Route(Road.Spur,At(0,-12),At(-19,-12),At(-29,-7),Entry(relay,0,10));
        void Branch(int bay,float x,float z)=>p.Route(Road.Spur,At(x,z),Entry(bay,-23),Entry(bay,-10));
        Branch(a,-47,39);Branch(b,35,47);Branch(c,-73,0);Branch(d,68,16);
        Branch(w,-55,-48);Branch(e,72,-23);
        // The eastern service road serves the bunker and the workshop yard.
        p.Route(Road.Service,At(4,-151),At(26,-151),At(63,-151),At(70,-143),At(70,-125),At(70,-94),At(53,-64),At(30,-57));
        p.Route(Road.Spur,At(70,-125),Entry(magazine,16));
        p.Route(Road.Spur,At(0,-101),At(31,-101),At(70,-101));
        p.Route(Road.Service,At(23,-151),At(23,-138),At(48,-138),At(70,-138));
        p.Route(Road.Spur,At(37,-138),Entry(shop,-3,-2));
        p.Route(Road.Spur,At(54,-138),Entry(annex,-3,-2));

        // A separate pedestrian court runs between the mess and the quarters.
        // Kitchen access is on the cross street. Administration faces the gate.
        int office=House(p,"Headquarters",-29,-116);
        int payroll=House(p,"Personnel",-29,-139);
        int mess=House(p,"Canteen",-53,-119,180);
        int kitchen=House(p,"Kitchen",-53,-143,180);
        int beds=House(p,"Quarters",-81,-119);
        int dorm=House(p,"Barracks",-81,-143);
        p.Route(Road.Service,At(5,-160),At(-29,-160),At(-68,-160),At(-96,-160),
            At(-96,-130),At(-96,-99),At(-65,-99),At(-23,-99),At(0,-99));
        p.Route(Road.Spur,At(-41,-160),At(-41,-126),At(-41,-99));
        p.Route(Road.Walk,At(-67,-160),At(-67,-130),At(-67,-99));
        p.Route(Road.Walk,At(-16,-160),At(-16,-128),At(-16,-99));
        p.Route(Road.Walk,At(-96,-131),At(-67,-131),At(-41,-131),At(-16,-131),At(0,-131));
        p.Route(Road.Walk,Entry(office,0,3.5f),At(-16,-116),At(0,-116));
        p.Route(Road.Walk,Entry(payroll,-4.88f,3.5f),At(-16,-144));
        p.Route(Road.Walk,Entry(mess,4.06f,3.5f),At(-67,-123),Entry(beds,-4.88f,3.5f));
        p.Route(Road.Walk,Entry(dorm,-4.88f,3.5f),At(-67,-148),At(-67,-138),Entry(kitchen,-4.88f,3.5f));
        p.Route(Road.Walk,At(-12,-178),At(-9,-173),At(5,-173),At(11,-173));

        // The section lengths form 3:4:5 corners. Each adjoining endpoint
        // is shared by two independently placed stock 10 m sections.
        void Run(string edge,int x,int z,int dx,int dz,int gap=-1){
            int steps=Mathf.RoundToInt(Mathf.Sqrt(dx*dx+dz*dz));
            float angle=Mathf.Atan2(dx,dz)*Mathf.Rad2Deg;
            for(int j=0;j<steps;j++)if(j!=gap)
                Fence(p,edge+" fence "+j,Span*(x+dx*((j+.5f)/steps)),Span*(z+dz*((j+.5f)/steps)),angle);
        }
        Run("South",-12,-19,24,0,12);
        Run("Southeast",12,-19,3,4);
        Run("East",15,-15,0,21);
        Run("Northeast",15,6,-6,8);
        Run("North",9,14,-16,0);
        Run("Northwest",-7,14,-8,-6);
        Run("West",-15,8,0,-23);
        Run("Southwest",-15,-15,3,-4);
        p.Add("guardTower1","Northwest tower",-135,78,315);
        p.Add("guardTower1","Northeast tower",86,124,45);
        p.Add("guardTower1","Southeast tower",132,-148,135);
        p.Add("guardTower1","Gate tower",-12,-178,180);
        Checkpoint(p,-19*Span);
        if(enhanced){
            int lookout=Raised(p,Lookout,"Lookout",-38,31,-90);
            SupportPost(p,false,38,-33);
            p.Route(Road.Spur,At(4,31),Entry(lookout,-29));
            p.Route(Road.Spur,At(38,-54),At(38,-46),At(38,-39));
        }
        return p;
    }
}
