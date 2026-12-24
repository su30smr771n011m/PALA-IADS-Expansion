using System;
using System.Collections.Generic;
using System.Linq;
using LocalStormguard;
using R=LocalStormguard.Roster.Result;

class NetTests {
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static readonly uint current=Roster.VersionNumber("0.9.7");
    static PackStamp Table(IEnumerable<string> order,int skip=-1,int change=-1,int offset=0,int hash=-1){
        var present=new HashSet<string>(order,StringComparer.Ordinal);
        var b=new Roster.Summary();
        int i=0;
        foreach(var key in Roster.Keys){
            if(present.Contains(key)&&i!=skip)b.Add(key+(i==change?"!":""),400+i+offset,new[]{i==hash?1:990+i,~i});
            i++;
        }
        return b.Finish(current,Roster.All);
    }
    public static int Main(){
        var keys=Roster.Keys;
        Check(keys.Count==14 && keys.Distinct().Count()==14 && keys[0]=="vks_ward_er" && keys[13]=="local_t9k45","canonical order");
        var h=Table(keys);
        Check(Roster.Compare(h,Table(keys.Reverse()))==R.Ok,"arrival order");
        var c=h;
        c.Version=Roster.VersionNumber("0.9.1");
        Check(Roster.Compare(h,c)==R.Version,"version");
        string reason=Roster.Reason(R.Version,h.Version,c.Version);
        Check(reason.Contains("0.9.1") && reason.Contains("0.9.7"),"diagnostic");
        Check(Roster.Compare(h,default)==R.Missing,"absent client");
        Check(Roster.Compare(default,h)==R.Missing,"absent host");
        for(int i=0;i<keys.Count;i++){
            Check(Roster.Compare(h,Table(keys,skip:i))==R.Roster,"missing row");
            Check(Roster.Compare(h,Table(keys,change:i))==R.Roster,"wrong key");
            Check(Roster.Compare(h,Table(keys,hash:i))==R.Ids,"prefab");
        }
        Check(Roster.Compare(h,Table(keys,offset:1))==R.Ids,"other mod shifted IDs");
        c=h;c.Parts=7;
        Check(Roster.Compare(h,c)==R.Roster,"plugin absent");
        c=h;c.Count=uint.MaxValue;
        Check(Roster.Compare(h,c)==R.Malformed,"unbounded count");
        c=h;c.Version=0x11111111;
        Check(Roster.Compare(h,c)==R.Malformed,"bad version");
        var window=new JoinWindow(3,7,h);
        Check(!window.WaitingRoom,"fresh map join queued for lobby");
        window.WaitingRoom=true;
        var m=new PackMessage{Stamp=h,Kind=PackMessage.Reply,Ticket=7};
        Check(window.Validate(m,PackMessage.Reply,4)==R.Ok,"normal join");
        Check(JoinWindow.Seconds==30 && window.Validate(m,PackMessage.Reply,32.99)==R.Ok,"slow matching join");
        var bad=m;bad.Stamp=Table(keys,offset:1);
        Check(window.Validate(bad,PackMessage.Reply,3)==R.Ids,"mismatch must be immediate");
        Check(window.WaitingRoom,"lost lobby destination during validation");
        Check(window.Validate(m,PackMessage.Offer,4)==R.Malformed,"direction");
        Check(window.Validate(m,PackMessage.Reply,3+JoinWindow.Seconds)==R.Timeout,"expired");
        Check(window.Validate(default,PackMessage.Reply,4)==R.Malformed,"empty");
        window.Rejecting=true;
        Check(window.Validate(m,PackMessage.Reply,4)==R.Malformed,"rejected cannot resume");
        Check(new JoinWindow(4,8,h).Validate(m,PackMessage.Reply,6)==R.Malformed,"stale retry");
        Check(PackMessage.Bits==7*32,"wire size");
        Console.WriteLine("Net OK. 14 ordered keys, versions, omissions, ID and prefab mismatches, malformed data, expiry and reconnect.");
        return 0;
    }
}
