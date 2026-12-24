using System;
using LocalStormguard;

internal static class HeavyTests
{
    static void Check(bool condition,string message)
    {
        if(!condition)throw new Exception("RAM-97: "+message);
    }

    internal static void Run()
    {
        var track=new HeavyRecovery();
        Check(track.CanRead(0f),"first report rejected");
        track.Observe(30000f,.95f);
        track.Interference(true,10f);
        for(int i=0;i<12;i++){
            float at=10f+.5f*i;
            track.Interference(true,at);
            Check(!track.CanRead(at),"return used while blinded");
            Check(track.MayChange(at-10f)==(i>=8),"four-second release");
        }
        track.Interference(false,16f);
        Check(!track.CanRead(15.99f)&&!track.CanRead(16f),"pre-clearance report reused");
        Check(track.CanRead(16.001f),"unnecessary delay after fresh return");
        Check(track.AcceptOriginal(.3f)&&!track.AcceptOriginal(-.01f),"interrupted return angle");
        track.Connected();
        Check(!track.Interrupted&&!track.AcceptOriginal(.3f),"angle not restored");
        Check(!track.MayChange(.1f),"transient dropout retasked a live target");
        Check(track.AcceptOther(4f,20000f,1f),"ordinary reassignment failed");
        track.TargetDied();
        Check(track.AcceptOther(0f,20000f,1f),"kill waited for the dropout timeout");
        Check(!track.AcceptOther(0f,20000f,.9f),"kill bypassed the alternate cone");
        track.Change();
        Check(!track.TargetDead && !track.MayChange(10f),"second reassignment allowed");
        track.TargetDied();
        Check(!track.MayChange(0f),"second kill allowed another reassignment");

        var route=new HeavyRecovery();
        route.Interference(false,8f,true);
        Check(!route.CanRead(8.1f)&&!route.CanRead(8f,true)&&route.CanRead(8.1f,true),"only a fresh replacement panel");
        route.Interference(true,9f,true);
        Check(!route.CanRead(9.1f,true),"handoff bypassed receiver jamming");
        route.Interference(false,10f,true);
        Check(!route.CanRead(10f,true)&&route.CanRead(10.1f,true),"report predates receiver recovery");
        route.Connected();
        Check(!route.Blocked&&!route.Interrupted,"handoff did not end interruption");

        var terminal=new HeavyRecovery();
        terminal.Observe(12000f,1f);
        terminal.Interference(true,1f);
        terminal.Interference(false,1.04f);
        Check(terminal.CanRead(1.05f) && terminal.AcceptOriginal(.5f),
            "terminal track not reacquired");
        terminal.TargetDied();
        Check(!terminal.MayChange(10f),"kill bypassed the terminal gate");
        terminal.GiveUp();
        Check(terminal.Released && !terminal.AcceptOriginal(1f),"released missile revived");
    }
}
