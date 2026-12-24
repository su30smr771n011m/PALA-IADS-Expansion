using System;
using LocalStormguard;
using W=LocalStormguard.WardErPolicy;
using B=LocalStormguard.BalanceRules;

static class PolicyTests
{
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Near(double value,double expected,string label,double epsilon=.00005) =>
        Check(Math.Abs(value-expected)<epsilon,label+" "+value+" != "+expected);
    public static void Main(){
        ClearanceTests.Run();
        HeavyTests.Run();
        ProfileTests.Run();
        // Synthetic calibration for the pure tests. Flight tests also read
        // the live SAM_Radar1 value and compare two real components.
        StockMeter.Tolerance=.6f;
        var beam=new StockMeter();
        beam.Chaff(5000,20000,0);
        Near(beam.Level,.46875,"chaff range");
        Check(!beam.OverLimit,"single weak event");
        beam.Chaff(5000,20000,0);
        Check(beam.OverLimit,"successive chaff");
        var nose=new StockMeter();
        nose.Chaff(1,20000,1); nose.Chaff(100,20000,-1); nose.Chaff(20001,20000,0); nose.Jam(0);
        Near(nose.Level,0,"axial, beyond-range and zero-strength controls");
        nose.Chaff(5000,20000,-.5f);
        Near(nose.Level,.234375,"intermediate angle");
        nose.Jam(.12f); Near(nose.Level,.434375,"positive jam");
        nose.Drain(.02f); Near(nose.Level,.4291625,"proportional drain");
        nose.Jam(2); nose.Drain(.02f); Near(nose.Level,1,"clamped after drain");
        for(int n=0;n<400;n++)nose.Drain(.02f);
        Check(!nose.OverLimit && nose.Level==0,"returns to zero");
        StockMeter.Tolerance=.05f;
        var small=new StockMeter();small.Jam(.003f);small.Drain(.02f);
        Near(small.Level,.0296,"stock minimum factors");
        Console.WriteLine("Ideal game ranges in km at signal 0.5 before clutter and ECM");
        Console.WriteLine("RCS      Stormguard   Watchtower   Turntable");
        foreach(float r in new[]{.0015f,.1f,1f,10f,1000f}){
            double factor=Math.Pow(r,.25)/500;
            double s=B.StormScale(r)*factor, w=Math.Min(B.WatchLimit/1000,B.WatchScale(r)*factor);
            double t=B.Turntable*factor;
            Near(s,85*Math.Pow(r,r<1?.18:.25),"Stormguard");
            Near(w,Math.Min(240,120*Math.Pow(r/.1,.12)),"Watchtower");
            Near(t,230*Math.Pow(r,.25),"Turntable",.0002);
            Console.WriteLine("{0,-8:G4} {1,9:F3} {2,12:F3} {3,11:F3}",r,s,w,t);
        }
        Near(B.WatchLimit,240000,"hard cap");
        Near(B.WatchScale(0),0,"invalid radar contact");
        Near(B.Clutter,2.5,"clutter");
        Near(B.ScanSeconds,4,"scan");
        Near(B.StormInterval,4,"cadence");
        Check(B.WatchReservation(4.02f,false) && !B.WatchReservation(4.2f,false) &&
              B.WatchReservation(4.8f,true) && !B.WatchReservation(5.2f,true),"watch update in transit");
        Near(B.Drag57,2,"57"); Near(B.Drag68,1.75,"68"); Near(B.Drag97,1.5,"97");
        foreach(float x in new[]{-1f,1f}){
            Check(B.InPanel(x*1.7320508f,1),"60 included");
            Check(!B.InPanel(x*1.7321f,1),"outside");
        }
        Check(!B.InPanel(0,-1) && B.InPanel(0,1),"front/back");
        Check(!B.Full(true,1) && B.Full(true,2) && B.Full(true,3) && !B.Full(false,3),"aircraft count");
        Check(!W.AboveFloor(9.999f) && W.AboveFloor(10) && !W.AboveFloor(float.NaN),"floor");
        Near(W.LinkError(10,false),150,"10m"); Near(W.LinkError(55,false),75,"55m");
        Near(W.LinkError(100,false),0,"100m"); Near(W.LinkError(8000,false),0,"high");
        Near(W.LinkError(40,true),500,"warning"); Near(W.LinkError(2000,true),500,"warning high");
        bool forward=false;
        Check(!W.Passed(false,ref forward,1) && !forward,"stowed");
        Check(!W.Passed(true,ref forward,-1),"first fix aft");
        Check(!W.Passed(true,ref forward,.7f) && forward,"forward latch");
        Check(!W.Passed(true,ref forward,.01f) && W.Passed(true,ref forward,0),"passed");
        Check(!W.ShouldRetire(2,0,false) && W.ShouldRetire(3,59,false) && !W.ShouldRetire(3,60,false) &&
              !W.ShouldRetire(3,59,true) && W.ShouldRetire(120,500,true),"retirement");
        Check(W.FreshCue(10,7,6) && !W.FreshCue(10,6,5) && !W.FreshCue(10,9,9),"cue freshness");
        Check(!W.CanAssimilateCue(10,9.4f,9,true,9) && W.CanAssimilateCue(10.01f,9.4f,9,true,9),"memory");
        Console.WriteLine("Policy OK. Includes HeavyRecovery and finite clearance capsule tests.");
    }
}
