using System;
using System.Numerics;
using S=Pala.Visual.SmokeProfile;

static class SmokeTests
{
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Near(double value,double expected,string label,double epsilon=.00005) =>
        Check(Math.Abs(value-expected)<epsilon,label+" "+value+" != "+expected);
    static void Profile(float radius,bool booster,float scale,float life,float thrust,float second){
        var p=S.For(radius,booster);
        Near(p.Scale,scale,"scale"); Near(p.Life,life,"life"); Near(p.Boost,thrust,"boost"); Near(p.Sustain,second,"sustain");
        Near(p.Step,2.3*scale,"spacing");
        Near(p.Lifetime(0),2.2*Math.Min(1.2,Math.Max(.4,life/18)),"short life");
        Near(p.Lifetime(1),5.8*Math.Min(1.2,Math.Max(.4,life/18)),"long life");
        Near(p.Push(5000,false),40,"minimum"); Near(p.Push(0,true),second/10,"static");
        Near(p.Width(life),24*scale,"final width");
        Near(p.TrailAlpha(life),0,"trail end");
        var rng=new Random(68);
        int samples=0;
        float step=0;
        for(int i=0;i<300;i++){
            float span=S.Span(1000f/30f,1/30f);
            while(step<=span){
                step+=p.SpacingAt((float)rng.NextDouble());
                samples++;
            }
            step-=span;
        }
        Check(Math.Abs(samples-10600/p.Step)<.015*10600/p.Step,"emission density");
        Check(p.ExpectedCount(2500)<8192,"pool capacity");
        Console.WriteLine("size {0}, life {1}s, puffs per 10s at 1000 m/s {2}, mean alive {3:F0}",scale,life,samples,p.ExpectedCount(1000));
    }
    public static void Main(){
        Profile(.1853f,false,1.4f,20,2530,2825);
        Profile(.085f,false,1,18,2108,2108);
        Profile(.053f,false,.6f,6,2630,2630);
        Profile(.052f,true,.45f,5,2450,2450);
        var ram=S.For(.085f,false);
        var seconds=new[]{0f,.03f,.12f,.35f,1.2f,3f,6.5f};
        var sizes=new[]{.6f,2f,3.6f,5.4f,7.6f,10f,12.5f};
        for(int i=0;i<seconds.Length;i++)Near(S.Diameter(seconds[i]),sizes[i],"diameter");
        var times=new[]{0f,.1f,.4f,1.5f,6f,18f};
        var widths=new[]{.04f,.16f,.25f,.42f,.75f,1};
        for(int i=0;i<times.Length;i++)Near(ram.Width(times[i]),24*widths[i],"width");
        Near(S.PuffAlpha(.004f),1,"near nozzle"); Near(S.PuffAlpha(.025f),1,"rise"); Near(S.PuffAlpha(.5f),.62,"half"); Near(S.PuffAlpha(1),0,"end");
        Near(S.Segment,30,"segment"); Near(S.GroundLife,12,"ground");
        Near(S.Envelope(true,0,0,false),0,"start");
        Near(S.Envelope(true,.175f,0,false),.5,"puff half"); Near(S.Envelope(true,.35f,0,false),1,"puff on");
        Near(S.Envelope(true,.25f,0,true),.5,"ribbon half"); Near(S.Envelope(true,.5f,0,true),1,"ribbon on");
        Near(S.Envelope(false,.9f,1,false),0,"puff off"); Near(S.Envelope(false,.9f,1,true),.035,"glide");
        Near(S.Envelope(false,6.89f,1,true),.035,"trace"); Near(S.Envelope(false,6.9f,1,true),0,"stop");
        Near(ram.Push(1000,false),110.8,"rear"); Near(S.Remaining(1),Math.Exp(-3.4),"drag");
        Near(S.SurfaceLimit(210,2.25f)/3.4,2,"ground");
        var point=new Vector3(2300,300,-2100);
        var shift=new Vector3(5000,0,-7000);
        float step=((point+shift+Vector3.UnitX*20)-shift-point).Length();
        Check(S.Gap(shift.Length(),.02f) && !S.Gap(step,.02f) && S.Gap(1,.4f) && S.Gap(float.NaN,.02f),"gap");
        for(int i=0;i<=180;i++){
            float age=i*.1f;
            double f=age/18, q=Math.Max(0,Math.Min(1,(f-.12)/.88));
            Near(ram.TrailAlpha(age),Math.Min(1,age/.15)*(1-.3*Math.Min(1,f/.12))*Math.Pow(1-q*q*(3-2*q),1.2),"fade");
        }
        Console.WriteLine("Smoke OK. RAM-68 ribbon opacity multiplier at 14/15/18s {0:F3}/{1:F3}/{2:F3}",ram.TrailAlpha(14),ram.TrailAlpha(15),ram.TrailAlpha(18));
    }
}
