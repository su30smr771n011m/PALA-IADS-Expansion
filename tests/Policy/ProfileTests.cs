using System;
using LocalStormguard;
using LocalT9K45;

internal static class ProfileTests
{
    static void Require(bool success,string message)
    {
        if(!success)throw new Exception(message);
    }

    internal static void Run()
    {
        const float terminal=HeavyRecovery.Terminal;
        Require(HeavyCurve.Lift(terminal,0,200,1800,3000,3500)==0f,"RAM-97 final bias");
        Require(HeavyCurve.Window(terminal,1600,63)==1f,"RAM-97 final lead");
        Require(HeavyCurve.Window(90000,1600,.4f)==1f,"RAM-97 before arming");
        Require(HeavyCurve.Window(80000,1600,20)>HeavyCurve.Window(24000,1600,20),"RAM-97 handover");
        float lifting=HeavyCurve.Lift(62000,35000,350,1320,11500,1600);
        Require(lifting>HeavyCurve.Lift(62000,35000,-350,1320,11500,1600),"RAM-97 updated course");
        Require(lifting>HeavyCurve.Lift(62000,65000,350,1320,11500,1600),"RAM-97 progress");
        Require(lifting>HeavyCurve.Lift(62000,35000,350,1320,22000,1600),"RAM-97 crest");
        for(int d=0;d<=175000;d+=125)
        {
            float lift=HeavyCurve.Lift(d,80000,250,1100,8200,2700);
            float lead=HeavyCurve.Window(d,1400,35);
            Require(lift>=0 && lift<=d && lead>=1 && lead<=43,"RAM-97 bounds");
            Require(d>terminal || (lift==0f && lead==1f),"RAM-97 close");
        }
        Require(CommandCurve.Preview(9000,1)==.75f,"RAM-57 short");
        Require(CommandCurve.Weight(0,1)==0 && CommandCurve.Weight(310,0)==0,"RAM-57 direct");
        Require(CommandCurve.Weight(270,1)==CommandCurve.Weight(-270,1),"RAM-57 symmetric");
        Require(CommandCurve.Confidence(1,20,.6f)==0,"RAM-57 no forecast across gap");
        float confidence=1;
        for(int n=0;n<60;n++)confidence=CommandCurve.Confidence(confidence,1,1f/60f);
        Require(confidence<.1f,"RAM-57 reduce forecast in turn");
        for(int n=0;n<240;n++)confidence=CommandCurve.Confidence(confidence,0,1f/60f);
        Require(confidence>.94f && confidence<=1,"RAM-57 restore steady forecast");
        for(int d=0;d<=40000;d+=1000)
        for(int q=0;q<=100;q++)
        {
            CommandCurve.Shape(d,500,q*.01f,40,1,out var rise,out var advance);
            Require(rise>=0 && rise<1100 && advance>=0 && advance<24,"RAM-57 bounds");
            if(d<=10000 || q==0 || q==100)Require(rise==0 && advance==0,"RAM-57 endpoints");
        }
        Console.WriteLine("Profile checks passed for RAM-57 and RAM-97.");
    }
}
