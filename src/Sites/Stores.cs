using UnityEngine;

namespace Pala.Sites;

internal static partial class Catalog {
    internal const string SectionReserve="Section reserve ammunition";
    internal const float SectionKg=10000f;
    // Preserve the manually placeable pallet pair and the first supply pass
    // verbatim. Older saves use these names and positions to identify groups.
    static void Pallet(Plan p,string name,float x,float z,float yaw) =>
        p.Add("MunitionsPallet1",name+" ammunition",x,z,yaw);

    static Plan Munitions(){
        var p=new Plan("MP","Munitions pallets");
        p.Anchor=p.Wall("Stores screen",-3,0,0);
        Pallet(p,"Inner",-.75f,0,0);
        Pallet(p,"Outer",1.45f,0,0);
        return p;
    }

    // Place one pair inside the entrance of each service loop. The court's
    // end bay defines its local frame, including standalone rotated copies.
    static void CourtStores(Plan p,string name){
        var bay=p.Pieces.Find(v=>v.Name==name+" end bank");
        float yaw=bay.Yaw-4;
        var q=Quaternion.Euler(0,yaw,0);
        void Store(string label,float x){
            var point=bay.Offset+q*new Vector3(x,0,-72);
            Pallet(p,name+" "+label,point.x,point.z,yaw+90);
        }
        Store("inner",-3);Store("outer",3);
    }
    internal static Plan LegacyStock(Plan plan){
        if(!plan.Complete && plan.Id!="LG")return plan;
        var p=plan.WithSupplies();
        switch(p.Id){
        case "97X":
            CourtStores(p,"West");CourtStores(p,"North");CourtStores(p,"East");
            Pallet(p,"West shelter",-133,-36,82);
            Pallet(p,"East spur",129,-68,117);
            break;
        case "LG":
            CourtStores(p,"Court");
            break;
        case "97R":case "97E":
            Pallet(p,"Northwest",-75,24,33);
            Pallet(p,"Southwest",-88,-22,168);
            Pallet(p,"Northeast",70,37,146);
            Pallet(p,"Southeast",83,-22,130);
            break;
        case "97A":
            Pallet(p,"West",-39,14,134);
            Pallet(p,"East",39,28,64);
            break;
        case "97B":
            Pallet(p,"West",-8,7,170);
            Pallet(p,"East",8,7,10);
            break;
        case "42A":
            Pallet(p,"West",-8,-24,170);
            Pallet(p,"East",17,-22,96);
            break;
        case "42B":
            Pallet(p,"Section",0,7,90);
            break;
        }
        return p;
    }
    // The MSV has a 10 t stock Rearmer. Hold Position keeps it parked while
    // the normal faction rearm controller serves nearby units. The screen
    // sits on the outside of the lay-by so the driving side stays open.
    static int ServiceTruck(Plan p,string label,float x,float z,float yaw,int side){
        var wall=new Vector3(x,0,z)+Quaternion.Euler(0,yaw,0)*new Vector3(side*4.2f,0,0);
        int screen=p.Wall(label+" screen",wall.x,wall.z,yaw);
        p.Add("Truck2-M",label+" munitions truck",x,z,yaw);
        return screen;
    }

    static Plan FormerPair(){
        var p=Small().WithSupplies();
        ServiceTruck(p,"Section service",0,7,90,-1);
        return p;
    }

    static Plan ServiceBay(){
        var p=new Plan("SV","MSV resupply bay");
        p.Anchor=ServiceTruck(p,"Service",0,0,0,-1);
        p.Route(Road.Spur,At(7,-21),At(7,7));
        return p;
    }

    static Plan FieldMagazine(){
        var p=new Plan("AM","Field magazine");
        p.Anchor=p.Wall("Magazine screen",-15.5f,0,0);
        p.Wall("Magazine return",-6.5f,9.4f,90);
        p.Add("ammoDump","Ammunition stockpile",-6.5f,0,0);
        ServiceTruck(p,"Issue",10.5f,-3,180,-1);
        p.Route(Road.Spur,At(4,-24),At(4,7));
        return p;
    }

    static Plan Stock(Plan plan){
        switch(plan.Id){
        case "97X":case "97R":case "97E":case "97A":case "97B":
        case "42A":case "42B":case "LG":case "S":break;
        default:return plan;
        }
        var p=plan.WithSupplies();
        switch(p.Id){
        case "97X":
            // A second stock bunker faces the inside bend of the north road.
            // Only this new permanent anchor contributes the extra driveway.
            int magazine=p.Add("ammunitionBunker","North magazine",-36,95,90);
            p.Route(Road.Spur,At(-1,95),Entry(magazine,17));
            ServiceTruck(p,"West service",-118,15,2,-1);
            ServiceTruck(p,"North service",40,133,11,1);
            ServiceTruck(p,"East service",129,-68,113,1);
            break;
        case "97R":case "97E":
            // Keep the original workshop and east magazine. Both reserves
            // can serve the complete site if the magazine is lost.
            ServiceTruck(p,"West service",-75,24,30,-1);
            ServiceTruck(p,"East service",70,37,147,-1);
            break;
        case "97A":
            ServiceTruck(p,"West service",-45,15,122,1);
            ServiceTruck(p,"East service",37,31,57,1);
            ServiceTruck(p,"Gate service",-15,-61,12,-1);
            break;
        case "97B":
            ServiceTruck(p,"West service",-12,10,-79,1);
            ServiceTruck(p,"East service",12,10,77,-1);
            break;
        case "42A":
            ServiceTruck(p,"Command service",-8,5,0,-1);
            ServiceTruck(p,"East service",17,-22,85,1);
            break;
        case "42B":
            // Same screen as the truck edition. Leave a clear gap to the wall.
            p.Wall("Section service screen",0,11.2f,90);
            p.Add("MunitionsPallet1",SectionReserve,0,8.85f,90);
            break;
        case "LG":
            ServiceTruck(p,"Left service",-16,7,-35,1);
            ServiceTruck(p,"Right service",18,13,171,1);
            break;
        case "S":
            // The stock net has a solid core. Park clear of its entire skirt.
            ServiceTruck(p,"Yard service",-10,-25,0,-1);
            break;
        }
        return p;
    }
    // Retain the three earlier layouts above solely to read existing missions.
    // Current placements use native SavedContainers and ordinary finite Rearmers.
    static Plan Issue(Plan bare){
        Plan p;
        switch(bare.Id){
        case "97X":case "97R":case "97E":case "97A":case "97B":
        case "42A":case "LG":case "S":p=bare.WithSupplies();break;
        case "42B":return System.Array.Find(Prior,item=>item.Id=="42B");
        case "SV":
            p=new Plan("SV","Covered ammunition bay");
            p.Anchor=p.Add("camoNet1","Issue shelter",0,0);
            p.Wall("Issue screen",-10,0,0);
            p.Route(Road.Spur,At(2,-24),At(2,-4));
            break;
        case "AM":
            p=new Plan("AM","Field magazine");
            p.Anchor=p.Wall("Magazine screen",-15.5f,0,0);
            p.Wall("Magazine return",-6.5f,9.4f,90);
            p.Add("ammoDump","Ammunition stockpile",-6.5f,0,0);
            p.Route(Road.Spur,At(4,-24),At(4,7));
            break;
        default:return bare;
        }
        p.Revision=StoreRevision;
        void Box(string name,float x,float z,float yaw=0){
            p.Add("MunitionsContainer1",name+" ammunition",x,z,yaw);
        }
        void Canopy(string name,float dx,float dz){
            int index=p.Pieces.FindIndex(s=>s.Key=="camoNet1" && s.Name==name);
            var net=p.Pieces[index];
            // End the delivery lane where it meets the apron. Earlier plans
            // share their knot arrays with this plan, so build a new array.
            for(int i=0;i<p.Paths.Count;i++){
                var path=p.Paths[i];
                if(path[path.Length-1].Relative!=index)continue;
                int start=System.Array.FindIndex(path,k=>k.Relative==index);
                if(start<1)continue;
                var lead=new Knot[start+1];
                System.Array.Copy(path,lead,start);
                lead[start]=Entry(index,-8f,path[start].Offset.x);
                p.Paths[i]=lead;
            }
            var at=net.Offset+Quaternion.Euler(0,net.Yaw,0)*new Vector3(dx,0,dz);
            Box(name,at.x,at.z,net.Yaw);
        }
        void Depot(string label,float x,float z,float angle){
            var wall=new Vector3(x,0,z)+Quaternion.Euler(0,angle,0)*new Vector3(2.75f,0,0);
            p.Wall(label+" screen",wall.x,wall.z,angle);
            Pallet(p,label,x,z,angle);
        }
        switch(p.Id){
        case "97X":
            int mag=p.Add("ammunitionBunker","North magazine",-36,95,90);
            p.Route(Road.Spur,At(-1,95),Entry(mag,17));
            // Both branches enter through the rear cut in the bank. The
            // first knot lies on the broad part of the north court loop.
            int left=p.Bay(Gun,"Northwest Thunderclap",-78,187,-59,true);
            int right=p.Bay(Gun,"Northeast Thunderclap",151,172,64,true);
            // Tie into the midpoints of the straight spans of the court.
            var turn=Quaternion.Euler(0,8,0);
            Knot Join(float x,float z){
                var v=new Vector3(36,0,163)+turn*new Vector3(x,0,z);
                return At(v.x,v.z);
            }
            p.Route(Road.Spur,Join(-25.5f,1),At(-14,160),At(-38,163),Entry(left,-24),Entry(left,-10));
            p.Route(Road.Spur,Join(26.5f,2.5f),At(87,150),At(109,151),Entry(right,-24),Entry(right,-10));
            Depot("West court",-172,102,-53);
            Depot("North court",37,173,8);
            Depot("East court",177,56,71);
            Canopy("West shelter",1,1);
            Canopy("Service bay",.8f,1);
            break;
        case "97R":case "97E":
            Depot("Western issue",-75,24,210);
            Depot("Eastern issue",70,37,327);
            Canopy("Repair shelter",1.25f,1.5f);
            break;
        case "97A":
            Depot("Western issue",-45,15,122);
            Depot("Eastern issue",37,31,57);
            Canopy("Workshop canopy",-5,1);
            break;
        case "97B":
            Box("Section",-12,10,-79);
            p.Wall("Section screen",-12,14,101);
            break;
        case "42A":
            Canopy("Workshop canopy",-5,1);
            Depot("East issue",17,-22,85);
            break;
        case "S":Canopy("Workshop canopy",-5,1);break;
        case "SV":Canopy("Issue shelter",-4,1);break;
        case "AM":
            Box("Issue",10.5f,-3,180);
            p.Wall("Issue screen",14.7f,-3,180);
            break;
        case "LG":Box("Court",0,10,90);break;
        }
        return p;
    }
}
