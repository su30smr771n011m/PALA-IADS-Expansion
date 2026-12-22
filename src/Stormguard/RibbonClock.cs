using UnityEngine;

namespace LocalStormguard;

// TrailEmitter samples once per fixed tick. Unity sorts a ribbon by particle
// age, but batches those ticks into one particle clock update at render time.
// Equal ages made the sheet double back at 30 fps. Give just the new ties a
// sub-frame order. Keep already emitted smoke in Datum space.
internal sealed class RibbonClock : MonoBehaviour
{
    static ParticleSystem.Particle[] buffer;
    ParticleSystem ribbon;
    [SerializeField] internal Transform outlet;
    [SerializeField] internal Missile launchRound;
    int ticks,prior;
    void OnEnable() { ribbon=GetComponent<ParticleSystem>(); ticks=prior=0; }
    void FixedUpdate() { ++ticks; }
    void LateUpdate()
    {
        int steps=ticks;
        ticks=0;
        if(!ribbon || steps==0 || !ribbon.isPlaying)return;
        int count=ribbon.particleCount;
        int before=prior;
        bool newTip=count>before && outlet;
        prior=count;
        if(count==0 || (steps<2 && !newTip))return;
        // One shared main-thread buffer for the family, no per-salvo lists.
        if(buffer==null || buffer.Length<count)
            buffer=new ParticleSystem.Particle[Mathf.Max(2560,count)];
        count=ribbon.GetParticles(buffer);
        bool edit=false;
        // The first Stormguard samples are still very close together.
        // Size each once at birth so the plume opens above the launch cloud.
        if(newTip && launchRound && launchRound.timeSinceSpawn<1.45f+Time.deltaTime)
        {
            float now=launchRound.timeSinceSpawn;
            for(int i=before;i<count;i++)
            {
                float born=now-(buffer[i].startLifetime-buffer[i].remainingLifetime);
                buffer[i].startSize*=Mathf.SmoothStep(.16f,1f,Mathf.InverseLerp(.12f,1.45f,born));
                edit=true;
            }
        }
        float gap=Mathf.Min(.001f,Time.fixedDeltaTime*.25f);
        float window=Time.deltaTime+.001f;
        // A single sample of latency leaves an obvious hole in a fast flyby.
        // Seat only the fresh tip at the back of the visible flame, in the
        // actual simulation space. Never tow it on coast or after separation.
        int tip=count-1;
        if(newTip && tip>=0 && buffer[tip].startLifetime-buffer[tip].remainingLifetime<=window)
        {
            Transform space=ribbon.main.customSimulationSpace;
            if(space && ribbon.main.simulationSpace==ParticleSystemSimulationSpace.Custom)
            {
                Vector3 mouth=space.InverseTransformPoint(outlet.position);
                Vector3 delta=buffer[tip].position-mouth;
                float dist=delta.magnitude;
                if(dist>1.35f && dist<160f)
                {
                    buffer[tip].position=mouth+delta*(1.35f/dist);
                    buffer[tip].velocity=Vector3.zero;
                    edit=true;
                }
            }
        }
        // Walk back from the youngest point. Earlier samples age slightly
        // faster for this one frame and fade out within the same budget.
        for(int i=count-2;i>=0;--i)
        {
            float life=buffer[i].remainingLifetime;
            if(buffer[i].startLifetime-life>window)break;
            float next=buffer[i+1].remainingLifetime;
            if(life<next || life-next>gap*steps)continue;
            buffer[i].remainingLifetime=next-gap;
            edit=true;
        }
        if(edit)ribbon.SetParticles(buffer,count);
    }
}
