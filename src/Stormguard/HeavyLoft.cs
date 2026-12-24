using UnityEngine;

namespace LocalStormguard;

// One component per RAM-97. Use only the point the seeker already has, which
// can be the extrapolated last observation when its channel is interrupted.
internal sealed class HeavyLoft : MonoBehaviour
{
    GlobalPosition origin;
    float lastAge;
    bool started,finished;
    internal float Offset { get; private set; }
    internal float LeadLimit { get; private set; }

    void OnEnable()
    {
        lastAge=Offset=0f;
        LeadLimit=1f;
        started=finished=false;
    }

    internal void Advance(float age,GlobalPosition here,Vector3 delta,Vector3 track,float speed)
    {
        if(age<lastAge)OnEnable();
        lastAge=age;
        Offset=0f;
        LeadLimit=1f;
        if(finished || age<=HeavyRound.Ignition)return;
        if(!started){origin=here;started=true;}
        if(delta.sqrMagnitude<=HeavyRecovery.Terminal*HeavyRecovery.Terminal){
            finished=true;
            return;
        }
        float ground=Mathf.Sqrt(delta.x*delta.x+delta.z*delta.z);
        if(!(ground>HeavyRecovery.Terminal))return;
        var moved=here-origin;
        float travelled=Mathf.Sqrt(moved.x*moved.x+moved.z*moved.z);
        float outward=(delta.x*track.x+delta.z*track.z)/ground;
        LeadLimit=HeavyCurve.Window(ground,speed,age);
        Offset=HeavyCurve.Lift(ground,travelled,outward,speed,here.y,here.y+delta.y);
    }
}
