using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pala.Visual;

// One floating-origin anchor per continuous segment. The motor only supplies
// samples. Smoke already in the air outlives its motor, target and launcher.
[DefaultExecutionOrder(100)]
internal sealed class SmokeWake : MonoBehaviour
{
    internal const string Title = "PALA smoke wake";
    static ParticleSystemRenderer puffSource, trailSource;
    static readonly List<ParticleSystemVertexStream> Streams=new List<ParticleSystemVertexStream>{
        ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Normal,
        ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV,
        ParticleSystemVertexStream.Tangent
    };

    static void LoadStock(){
        if(puffSource && trailSource)return;
        foreach(var d in Encyclopedia.i.missiles){
            if(!d || d.jsonKey!="SAM_Radar1" || !d.unitPrefab)continue;
            var root=d.unitPrefab.transform;
            puffSource=root.Find("smokeParticles/smokeParticlesStart")?.GetComponent<ParticleSystemRenderer>();
            trailSource=root.Find("smokeParticles/smokeTrail")?.GetComponent<ParticleSystemRenderer>();
            break;
        }
        if(!puffSource || !puffSource.sharedMaterial || !trailSource || !trailSource.trailMaterial){
            puffSource=trailSource=null;
            throw new InvalidOperationException("Stock RAM-45 exhaust unavailable");
        }
    }

    static Color Tint(ParticleSystemRenderer renderer){
        var start=renderer.GetComponent<ParticleSystem>().main.startColor;
        var c=start.mode==ParticleSystemGradientMode.Color ? start.color :
            start.mode==ParticleSystemGradientMode.TwoColors ? Color.Lerp(start.colorMin,start.colorMax,.5f) : Color.white;
        return c.maxColorComponent>.05f ? c : Color.white;
    }

    // No copies or changes to smoke_midground. Its normal map needs the
    // tangent stream even on a billboard. The same rule applies on the pad.
    internal static void Shade(ParticleSystemRenderer r){
        LoadStock();
        r.sharedMaterial=puffSource.sharedMaterial;
        r.renderMode=ParticleSystemRenderMode.Billboard;
        r.alignment=puffSource.alignment;
        r.normalDirection=puffSource.normalDirection;
        r.sortMode=puffSource.sortMode;
        r.maxParticleSize=2.5f;
        r.minParticleSize=0f;
        r.allowRoll=true;
        r.SetActiveVertexStreams(Streams);
    }

    static ParticleSystem SystemFor(Transform parent,bool ribbon,int capacity){
        var obj=new GameObject(ribbon?"Smoke ribbon":"Smoke puffs"){layer=parent.gameObject.layer};
        obj.transform.SetParent(parent,false);
        var p=obj.AddComponent<ParticleSystem>();
        p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=p.main;
        main.playOnAwake=false;
        main.startSpeed=0f;
        main.maxParticles=capacity;
        main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        main.simulationSpace=ParticleSystemSimulationSpace.Local;
        main.scalingMode=ParticleSystemScalingMode.Local;
        var emission=p.emission;
        emission.enabled=false;
        var shape=p.shape;
        shape.enabled=false;
        var r=obj.GetComponent<ParticleSystemRenderer>();
        r.shadowCastingMode=ShadowCastingMode.Off;
        if(!ribbon)Shade(r);
        else{
            var source=trailSource.GetComponent<ParticleSystem>().trails;
            var trails=p.trails;
            trails.enabled=true;
            trails.mode=ParticleSystemTrailMode.Ribbon;
            trails.ribbonCount=1;
            trails.splitSubEmitterRibbons=false;
            trails.attachRibbonsToTransform=false;
            trails.textureMode=ParticleSystemTrailTextureMode.RepeatPerSegment;
            trails.textureScale=source.textureScale;
            trails.generateLightingData=source.generateLightingData;
            trails.inheritParticleColor=true;
            trails.sizeAffectsWidth=true;
            trails.widthOverTrail=1f;
            trails.colorOverLifetime=Color.white;
            trails.colorOverTrail=Color.white;
            r.renderMode=ParticleSystemRenderMode.None;
            r.sharedMaterial=trailSource.sharedMaterial;
            r.trailMaterial=trailSource.trailMaterial;
            r.normalDirection=trailSource.normalDirection;
        }
        return p;
    }
    static ParticleSystem.MinMaxCurve Flow(float rate,float life){
        var arc=new AnimationCurve();
        float decay=rate*life;
        foreach(float t in new[]{0f,.4f,1f,1.8f,3f,4.5f,6.5f}){
            float speed=Mathf.Exp(-t);
            arc.AddKey(new Keyframe(t/decay,speed,-decay*speed,-decay*speed));
        }
        // A horizontal tangent at rest prevents a long negative Hermite tail
        // from drawing the older smoke back towards the launcher.
        arc.AddKey(new Keyframe(9f/decay,0,0,0));
        arc.AddKey(new Keyframe(1,0));
        return new ParticleSystem.MinMaxCurve(1f,arc);
    }

    // One local system per launch. The short rack jet is the dense core.
    // The slower cloud starts at that outlet with rearward velocity, rolls
    // across the pad and survives both vehicle motion and missile removal.
    internal static void Ground(Transform outlet,float scale)
    {
        if(!outlet || !Datum.origin)return;
        GameObject obj=null;
        try{
            Vector3 at=outlet.position,back=-outlet.forward;
            float reach=scale>1.2f?50f:18f;
            if(!Physics.Raycast(at+Vector3.up,Vector3.down,out var floor,reach,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return;
            var up=floor.normal;
            if(up.y<.65f)up=Vector3.up;
            var flat=Vector3.ProjectOnPlane(back,up);
            float horizontal=flat.magnitude;
            Vector3 along=horizontal>.04f ? flat.normalized:Vector3.ProjectOnPlane(Vector3.forward,up).normalized;
            Vector3 side=Vector3.Cross(up,along);
            float height=Mathf.Max(0f,Vector3.Dot(at-floor.point,up));
            float travel=Mathf.Min(14f*scale,height*horizontal/Mathf.Max(.36f,-Vector3.Dot(back,up)));
            var basePoint=at+along*travel-up*height;
            if(Physics.Raycast(basePoint+Vector3.up*4,Vector3.down,out var hit,9,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))basePoint=hit.point;
            LoadStock();
            var ps=SystemFor(Datum.origin,false,72);
            obj=ps.gameObject;
            obj.name="PALA launch wash";
            obj.layer=outlet.gameObject.layer;
            obj.transform.SetPositionAndRotation(at,Quaternion.identity);
            ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=false;
            main.duration=1f;
            main.stopAction=ParticleSystemStopAction.Destroy;
            const float duration=SmokeProfile.GroundLife;
            float drag=Mathf.Clamp(65f/(height+7f),2.3f,3.8f);
            var flow=ps.velocityOverLifetime;
            flow.enabled=true;
            flow.speedModifier=Flow(drag,duration);
            var noise=ps.noise;
            noise.enabled=true;
            noise.strength=.36f;
            noise.frequency=.135f;
            noise.scrollSpeed=.14f;
            noise.quality=ParticleSystemNoiseQuality.Low;
            var growth=ps.sizeOverLifetime;
            growth.enabled=true;
            growth.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
                new Keyframe(0,.075f),new Keyframe(.015f,.38f),
                new Keyframe(.058f,.65f),new Keyframe(.26f,1f),new Keyframe(1f,1.72f)));
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(new Color(.91f,.915f,.92f),0),
                    new GradientColorKey(new Color(.84f,.85f,.86f),1)},
                new[]{new GradientAlphaKey(.08f,0),new GradientAlphaKey(1,.016f),
                    new GradientAlphaKey(.81f,.127f),new GradientAlphaKey(.48f,.32f),
                    new GradientAlphaKey(.22f,.56f),new GradientAlphaKey(.066f,.8f),new GradientAlphaKey(0,1)});
            var opacity=ps.colorOverLifetime;
            opacity.enabled=true;
            opacity.color=g;
            ps.Play(false);
            // Sample a compact disc with an extra push down the exhaust axis.
            // Under proportional drag a velocity v travels approximately v/k.
            int count=scale>1.2f ? 68:scale>.8f ? 48:30;
            for(int i=0;i<count;i++){
                float f=(i+.5f)/count, a=i*2.399963f;
                float radial=Mathf.Sqrt(f);
                float forward=horizontal*(2.5f+8.2f*radial)+Mathf.Cos(a)*radial*6f;
                float lateral=Mathf.Sin(a)*radial*6.5f;
                // Keep part of the wash at the point where the jet meets
                // the ground. The outer part opens into a broader fan.
                if(i%5==0){forward=forward*.36f-horizontal*2.2f;lateral*=.72f;}
                var end=basePoint+(along*forward+side*lateral+
                        up*(.97f+.66f*Mathf.Sin(4.36f*i)))*scale;
                var ep=new ParticleSystem.EmitParams();
                ep.position=(side*(.19f*Mathf.Sin(a))+up*(.17f*Mathf.Cos(a)))*scale;
                ep.startLifetime=duration+.5f*Mathf.Sin(i*2.014f);
                ep.velocity=(end-at)*drag*(duration/ep.startLifetime);
                ep.startSize=(12.75f+2.1f*Mathf.Cos(i*1.37f))*scale;
                ep.rotation=i*137f;
                ep.angularVelocity=12f*Mathf.Sin(a);
                ep.startColor=new Color(1f,1f,1f,scale>1.2f?.102f:.139f);
                ps.Emit(ep,1);
            }
            Destroy(obj,duration+2f);
        }
        catch(Exception ex){
            if(obj)Destroy(obj);
            MotorPresentation.Warn(ex);
        }
    }

    // Diameter is specified in real seconds while opacity is specified
    // in fractions of each random lifetime. Evaluate both at the same
    // sub-frame age. One bulk upload per layer avoids per-puff Emit calls.
    struct Mark {
        internal Vector3 origin, offset, scatter;
        internal float born, life, size, gain, spin;
        internal uint seed;
    }
    sealed class Layer {
        static ParticleSystem.Particle[] buffer=new ParticleSystem.Particle[512];
        readonly ParticleSystem ps;
        readonly bool ribbon;
        readonly Color tint;
        readonly int capacity;
        Mark[] points=new Mark[256];
        internal int count;

        internal Layer(Transform anchor,bool trail,int max){
            ribbon=trail;
            capacity=max;
            tint=Tint(trail?trailSource:puffSource);
            ps=SystemFor(anchor,trail,max);
            if(!trail){
                // R9 and RAM-45 both stretch fresh puffs along their velocity.
                // Feed only the residual plume velocity here. As drag settles
                // the puff returns to its ordinary diameter without a swap.
                var r=ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode=puffSource.renderMode;
                r.lengthScale=puffSource.lengthScale;
                r.velocityScale=puffSource.velocityScale;
                r.freeformStretching=puffSource.freeformStretching;
                r.rotateWithStretchDirection=puffSource.rotateWithStretchDirection;
                r.cameraVelocityScale=puffSource.cameraVelocityScale;
                r.pivot=puffSource.pivot;
            }
            // This also keeps Unity from re-integrating our analytic drag.
            ps.Play(false);
            ps.Pause(false);
        }
        internal void Add(Mark m){
            if(count>=capacity)return;
            if(count==points.Length)Array.Resize(ref points,Math.Min(capacity,points.Length*2));
            points[count++]=m;
        }
        internal void Draw(float now,SmokeProfile shape){
            if(count==0)return;
            if(buffer.Length<count)Array.Resize(ref buffer,Mathf.NextPowerOfTwo(count));
            int live=0;
            for(int i=0;i<count;i++){
                ref var m=ref points[i];
                float age=Mathf.Max(0f,now-m.born);
                if(age>=m.life)continue;
                float size=m.size*(ribbon ? shape.Width(age) : SmokeProfile.Diameter(age));
                float fade=ribbon ? shape.TrailAlpha(age) : SmokeProfile.PuffAlpha(age/m.life);
                float decay=SmokeProfile.Remaining(age);
                var c=tint;
                c.a=m.gain*fade;
                ref var p=ref buffer[live];
                p.position=m.origin+m.offset*(1f-decay)+m.scatter*size;
                p.velocity=m.offset*(SmokeProfile.Drag*decay);
                p.startLifetime=m.life;
                p.remainingLifetime=m.life-age;
                p.startSize=size;
                p.rotation=m.spin;
                p.startColor=c;
                p.randomSeed=m.seed;
                if(live!=i)points[live]=m;
                live++;
            }
            count=live;
            // Preserve birth order through compaction. Replacing an expired
            // point with the last one would fold a long ribbon back on itself.
            ps.SetParticles(buffer,count);
        }
    }

    SmokeProfile profile;
    Layer puffs, trail;
    Transform space;
    Vector3 lip,axis,previous,prevAft;
    uint noise;
    float previousTime,changed,initialMist,initialTrail,last;
    float untilMist,untilTrail,patchLeft,patchStrength,previousPath;
    bool inside,lit,feeding,finished;

    internal static SmokeWake Begin(Transform outlet,float radius,bool separating,bool hasLip,
        Vector3 mouth,Vector3 direction,bool firstLight)
    {
        LoadStock();
        var obj=new GameObject(Title){layer=outlet.gameObject.layer};
        try{
            var datum=Datum.origin;
            if(!datum)throw new InvalidOperationException("Game origin unavailable");
            obj.transform.SetParent(datum,false);
            obj.transform.localPosition=datum.InverseTransformPoint(outlet.position);
            var w=obj.AddComponent<SmokeWake>();
            w.profile=SmokeProfile.For(radius,separating);
            w.space=obj.transform;
            w.noise=unchecked((uint)outlet.GetInstanceID()^0x6559ab27u);
            w.last=w.changed=Time.time;
            w.puffs=new Layer(w.space,false,8192);
            w.trail=new Layer(w.space,true,3072);
            w.lit=true;
            w.inside=hasLip;
            w.lip=mouth-obj.transform.localPosition;
            w.axis=direction;
            // Stormguard has its own rear outlet. A restarted motor must
            // never create another pad cloud.
            if(firstLight && (radius>.13f || radius<.07f))
                Ground(outlet,radius>.13f ? 1.5f:.72f);
            return w;
        }
        catch{Destroy(obj);throw;}
    }

    // Local noise never consumes a random number from game simulation.
    float Random01(){
        noise=unchecked(1664525u*noise+1013904223u);
        return (noise>>8)*(1f/16777216f);
    }
    float Strength(float t,bool ribbon) =>
        SmokeProfile.Envelope(lit,t-changed,ribbon?initialTrail:initialMist,ribbon);

    static float FreePath(Vector3 world,Vector3 rear) =>
        Physics.Raycast(world,rear,out var hit,85f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)
            ? hit.distance : 85f;

    void Fill(bool ribbon,float span,float delta,Vector3 point,Vector3 aft,
              float path,float push,ref float next){
        if(span<=0f)return;
        while(next<=span){
            float fraction=next/span;
            float born=previousTime+fraction*delta;
            float envelope=Strength(born,ribbon);
            Vector3 rear=Vector3.LerpUnclamped(prevAft,aft,fraction).normalized;
            float free=Mathf.LerpUnclamped(previousPath,path,fraction);
            var mark=new Mark{
                born=born,origin=Vector3.LerpUnclamped(previous,point,fraction),
                offset=rear*(SmokeProfile.SurfaceLimit(push,free)/SmokeProfile.Drag),
                seed=noise|1u
            };
            if(ribbon){
                mark.life=profile.Life;
                mark.gain=envelope*(.6f+.4f*Random01());
                mark.size=.7f+.3f*Random01();
                // Keep even the transparent first sample as the feathered end.
                trail.Add(mark);
                next+=SmokeProfile.Segment;
            }else{
                if(patchLeft<=0f){
                    patchStrength=Random01()<.24f ? .45f:1f;
                    patchLeft=(18f+78f*Random01())*profile.Scale;
                }
                var side=Vector3.Cross(rear,Mathf.Abs(rear.y)<.9f ? Vector3.up : Vector3.right).normalized;
                float a=Random01()*Mathf.PI*2f;
                mark.scatter=(side*Mathf.Cos(a)+Vector3.Cross(side,rear)*Mathf.Sin(a))*(.16f*Mathf.Sqrt(Random01()));
                mark.life=profile.Lifetime(Random01());
                mark.gain=envelope*patchStrength*.85f*(.4f+.6f*Random01());
                mark.size=profile.Scale*(.65f+.7f*Random01());
                mark.spin=360f*Random01();
                if(mark.gain>0f)puffs.Add(mark);
                float step=profile.SpacingAt(Random01());
                patchLeft-=step;
                next+=step;
            }
        }
        next-=span;
    }

    internal void Break(){ finished=true; }

    internal bool Feed(Vector3 world,Vector3 rear,float now,bool burning,bool sustain){
        if(!space || finished)return false;
        last=now;
        var point=space.InverseTransformPoint(world);
        var aft=space.InverseTransformDirection(rear);
        if(!feeding){
            if(inside && Vector3.Dot(point-lip,axis)<0f)return true;
            previous=inside?lip:point;
            prevAft=aft;
            previousTime=now;
            previousPath=FreePath(world,rear);
            feeding=true;
        }
        float dt=now-previousTime;
        float distance=(point-previous).magnitude;
        if(SmokeProfile.Gap(distance,dt) || (!lit && now-changed>=SmokeProfile.FadeOut+SmokeProfile.TraceSeconds)){
            Break();
            return false;
        }
        if(dt<=0f)return true;
        if(lit!=burning){
            initialMist=Strength(previousTime,false);
            initialTrail=Strength(previousTime,true);
            changed=previousTime;
            lit=burning;
        }
        float path=FreePath(world,rear);
        float push=profile.Push(distance/dt,sustain);
        if(lit || previousTime-changed<SmokeProfile.FadeOut)
            Fill(false,SmokeProfile.Span(distance,dt),dt,point,aft,path,push,ref untilMist);
        Fill(true,distance,dt,point,aft,path,push,ref untilTrail);
        previous=point;
        prevAft=aft;
        previousPath=path;
        previousTime=now;
        return true;
    }
    void LateUpdate(){
        float now=Time.time;
        if(now-last>.4f)finished=true;
        puffs.Draw(now,profile);
        trail.Draw(now,profile);
        if(finished && puffs.count==0 && trail.count==0)Destroy(gameObject);
    }
}
