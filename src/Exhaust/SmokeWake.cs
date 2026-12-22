using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pala.Visual;

// Each exhaust distance is sampled just once. Within every eight samples,
// alternate marks thin out as their neighbours expand. No camera-facing
// ribbon, no old and new strips, and no per-frame walk of an entire trail.
internal sealed class SmokeWake : MonoBehaviour
{
    internal const string Title = "PALA smoke wake";
    static Material cloud;
    static readonly float[] times = {0,.09f,.32f,.83f,1.8f,3.8f,6.5f,12f,19.4f};
    static readonly float[] diameters = {1.78f,2.28f,3.22f,4.44f,6.4f,9.75f,13.1f,17.6f,23.6f};
    static readonly float[] lives = {19.4f,6.35f,2.3f,.82f};
    static readonly float[] thin = {15f,3.65f,1.25f,.38f};
    static readonly int[] order = {0,3,2,3,1,3,2,3};
    static readonly ParticleSystem.MinMaxCurve[] sizes = new ParticleSystem.MinMaxCurve[4];
    static readonly ParticleSystem.MinMaxGradient[] fades = new ParticleSystem.MinMaxGradient[4];
    static readonly int[] limit = {15100,5100,3820,2890};
    static bool curves;
    static readonly ParticleSystem.MinMaxCurve[] jets = new ParticleSystem.MinMaxCurve[4];
    readonly ParticleSystem[] mist = new ParticleSystem[4];
    Transform space;
    Vector3 previous,lip,axis,prevAft;
    float jet;
    const float Drag = 13f;
    float last,scale,spacing,untilNext,ignition,previousFeed,arc,light;
    int sample;
    bool feeding,first,inside,wasLit;
    const float Glide=.083f;
    float lastValue;
    static float Afterglow(float t){
        // The thick core recedes first. Residual exhaust thins into a very
        // light condensation trail. Neither interval changes simulation state.
        float residual=1-Mathf.SmoothStep(0,1,t/1.58f);
        float core=1-Mathf.SmoothStep(0,1,t/.47f);
        return .74f*core+.26f*residual;
    }
    uint noise;

    // All four emitters share the actual in-game RAM-45 cloud material,
    // including its normal texture, lighting and depth fade. Never edit it.
    static Material Stock()
    {
        if(cloud)return cloud;
        foreach(var d in Encyclopedia.i.missiles){
            if(!d || d.jsonKey!="SAM_Radar1" || !d.unitPrefab)continue;
            var source=d.unitPrefab.transform.Find("smokeParticles/smokeParticlesStart");
            if(source)cloud=source.GetComponent<ParticleSystemRenderer>()?.sharedMaterial;
            break;
        }
        if(!cloud || !cloud.shader || !cloud.shader.isSupported)
            throw new InvalidOperationException("Stock RAM-45 cloud unavailable");
        // A narrow trail stacks the lit edges of many clouds in the same
        // view. Use the game's billow and a gentler normal on our copy.
        cloud=new Material(cloud){name="PALA diffuse exhaust",hideFlags=HideFlags.HideAndDontSave};
        if(cloud.HasProperty("_BumpScale"))cloud.SetFloat("_BumpScale",.23f);
        // Stock midground smoke has an emission texture but the keyword
        // is off. Use the lit exhaust variant on the copy to lift the underside.
        if(cloud.HasProperty("_EmissionColor") && cloud.HasProperty("_EmissionMap") &&
            cloud.GetTexture("_EmissionMap")){
            cloud.EnableKeyword("_EMISSION");
            cloud.SetColor("_EmissionColor",new Color(.69f,.69f,.69f,1));
        }
        return cloud;
    }

    // Same expansion in seconds at every spacing. Each successive thinning
    // is an interleaved fade, with a soft envelope through the remaining life.
    static float Value(float[] time,float[] values,float t){
        for(int i=1;i<time.Length;i++)
            if(t<=time[i])return Mathf.Lerp(values[i-1],values[i],Mathf.InverseLerp(time[i-1],time[i],t));
        return values[values.Length-1];
    }
    static void BuildCurves(){
        if(curves)return;
        var age=new[]{0,.13f,.48f,1.1f,1.95f,3.75f,5.4f,8f,12f,15.4f,19.4f};
        var alpha=new[]{.13f,.38f,.327f,.31f,.26f,.21f,.186f,.126f,.074f,.035f,0};
        for(int k=0;k<4;k++){
            var size=new AnimationCurve();
            float life=lives[k];
            jets[k]=Flow(Drag,life);
            for(int i=0;i<times.Length && times[i]<life;i++){
                float slope=(diameters[i+1]-diameters[i])/(times[i+1]-times[i]);
                size.AddKey(new Keyframe(times[i]/life,diameters[i],slope*life,slope*life));
            }
            size.AddKey(new Keyframe(1,Value(times,diameters,life)));
            sizes[k]=new ParticleSystem.MinMaxCurve(1f,size);
            var tint=new Gradient();
            var keys=new GradientAlphaKey[8];
            var stops=k==0?new[]{0f,.13f,.55f,2.15f,5.4f,9.2f,14.3f,life}
                          :new[]{0f,.13f,Mathf.Min(.51f,life*.45f),life*.49f,
                                 life*.61f,life*.75f,life*.89f,life};
            for(int i=0;i<keys.Length;i++){
                float t=stops[i];
                float f=Value(age,alpha,t);
                if(k>0)f*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(thin[k],life,t));
                keys[i]=new GradientAlphaKey(f,t/life);
            }
            tint.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},keys);
            fades[k]=new ParticleSystem.MinMaxGradient(tint);
        }
        curves=true;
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
    static ParticleSystem Cloud(Transform parent,int k,Material material,int cap=0){
        var obj=new GameObject("Smoke "+(1<<(3-k))){layer=parent.gameObject.layer};
        obj.transform.SetParent(parent,false);
        var p=obj.AddComponent<ParticleSystem>();
        p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=p.main;
        main.playOnAwake=false;
        main.startSpeed=0;
        main.startLifetime=lives[k];
        main.maxParticles=cap>0 ? cap:limit[k];
        main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        main.simulationSpace=ParticleSystemSimulationSpace.Local;
        main.scalingMode=ParticleSystemScalingMode.Local;
        var emission=p.emission;
        emission.enabled=false;
        var shape=p.shape;
        shape.enabled=false;
        var size=p.sizeOverLifetime;
        size.enabled=true;
        size.size=sizes[k];
        // Use a time curve for deceleration. Multiplying drag by speed can
        // arrest a fast particle in the first game tick, even at 60 Hz.
        var flow=p.velocityOverLifetime;
        flow.enabled=true;
        flow.speedModifier=jets[k];
        var fade=p.colorOverLifetime;
        fade.enabled=true;
        fade.color=fades[k];
        var r=obj.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial=material;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.renderMode=ParticleSystemRenderMode.Billboard;
        r.alignment=ParticleSystemRenderSpace.Facing;
        r.normalDirection=1f;
        r.maxParticleSize=2.5f;
        r.minParticleSize=0f;
        r.allowRoll=true;
        p.Play(false);
        return p;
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
            BuildCurves();
            var ps=Cloud(Datum.origin,0,Stock(),72);
            obj=ps.gameObject;
            obj.name="PALA launch wash";
            obj.layer=outlet.gameObject.layer;
            obj.transform.SetPositionAndRotation(at,Quaternion.identity);
            ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=false;
            main.duration=1f;
            main.stopAction=ParticleSystemStopAction.Destroy;
            const float duration=21.6f;
            float drag=Mathf.Clamp(65f/(height+7f),2.3f,3.8f);
            var flow=ps.velocityOverLifetime;
            flow.speedModifier=Flow(drag,duration);
            var noise=ps.noise;
            noise.enabled=true;
            noise.strength=.36f;
            noise.frequency=.135f;
            noise.scrollSpeed=.14f;
            noise.quality=ParticleSystemNoiseQuality.Low;
            var growth=ps.sizeOverLifetime;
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
                ep.startLifetime=duration+3.65f*Mathf.Sin(i*2.014f);
                ep.velocity=(end-at)*drag*(duration/ep.startLifetime);
                ep.startSize=(12.75f+2.1f*Mathf.Cos(i*1.37f))*scale;
                ep.rotation=i*137f;
                ep.angularVelocity=12f*Mathf.Sin(a);
                ep.startColor=new Color(1f,1f,1f,scale>1.2f?.102f:.139f);
                ps.Emit(ep,1);
            }
            Destroy(obj,27f);
        }
        catch(Exception ex){
            if(obj)Destroy(obj);
            MotorPresentation.Warn(ex);
        }
    }

    internal static SmokeWake Begin(Transform outlet,float radius, bool hasLip, Vector3 mouth,Vector3 direction)
    {
        var material=Stock();
        BuildCurves();
        var obj=new GameObject(Title){layer=outlet.gameObject.layer};
        try{
            // Keep the emitter anchored to this launch in the floating origin.
            // A spent or destroyed round can no longer move or clear old smoke.
            var datum=Datum.origin;
            if(!datum)throw new InvalidOperationException("Game origin unavailable");
            obj.transform.SetParent(datum,false);
            obj.transform.localPosition=datum.InverseTransformPoint(outlet.position);
            var wake=obj.AddComponent<SmokeWake>();
            wake.space=obj.transform;
            wake.scale=radius>.13f?1.67f:radius>.07f?1f:.68f;
            wake.spacing=.48f*wake.scale;
            wake.jet=radius>.13f?98f:radius>.07f?82f:68f;
            wake.noise=(uint)outlet.GetInstanceID()^0x6559ab27u;
            wake.last=Time.time;
            for(int i=0;i<4;i++)wake.mist[i]=Cloud(obj.transform,i,material);
            wake.first=true;
            // Stormguard uses its separate rear tube opening. Other rounds
            // produce wash only on first actual ignition, including the cold TEL.
            if(!hasLip && (radius>.13f || radius<.07f))Ground(outlet,radius>.13f ? 1.5f:.72f);
            if(hasLip){
                wake.inside=true;
                wake.lip=mouth-obj.transform.localPosition;
                wake.axis=direction;
            }
            return wake;
        }
        catch{Destroy(obj);throw;}
    }

    float Next(){
        noise=unchecked(1664525u*noise+1013904223u);
        return ((noise>>8)*(2f/16777216f))-1f;
    }
    void Mark(Vector3 center,Vector3 aft,float lag,float gain,float density){
        int slot=order[sample++ & 7];
        // Slowly changing offsets give a soft twisted edge. Fine variation
        // goes into the same plume. Don't borrow the game's random stream.
        float w=arc/scale;
        float wave=Mathf.Sin(w*.093f)+.45f*Mathf.Sin(w*.242f);
        float breeze=1.45f*scale;
        var offset=new Vector3(Next(),Next(),Next());
        var crosswind=new Vector3(wave,.8f+.68f*Mathf.Sin(w*.12f),Mathf.Sin(w*.073f))*breeze;
        // Sample the jet's motion inside this frame as well, otherwise
        // low frame rates stamp a separate clump every render tick.
        float v=jet*(.986f+.014f*Next())*Mathf.Clamp(.075f+2.1f*(gain-Glide),.075f,1f);
        float remaining=Mathf.Exp(-lag*Drag);
        var velocity=aft*v+crosswind+offset*(scale*1.6f);
        center+=velocity*((1f-remaining)/Drag);
        var parameters=new ParticleSystem.EmitParams();
        parameters.position=center+(offset*.145f+new Vector3(wave,.45f*wave,-wave)*.061f)*scale;
        parameters.velocity=velocity*remaining;
        parameters.rotation=180f*Next();
        parameters.angularVelocity=Next()*12f;
        parameters.startSize=scale*(1f+wave*.031f+Next()*.125f)*(.84f+.16f*gain);
        parameters.startColor=new Color(.97f,.975f,.985f,density*gain*(.9f+.1f*Next()));
        mist[slot].Emit(parameters,1);
        arc+=spacing;
    }
    internal void Break(){
        if(feeding || inside){feeding=false;inside=false;first=false;}
    }
    internal void Feed(Vector3 world,Vector3 rear,float now,float strength,bool lit){
        if(!space)return;
        last=now;
        var point=space.InverseTransformPoint(world);
        var aft=space.InverseTransformDirection(rear);
        if(!feeding){
            if(inside && Vector3.Dot(point-lip,axis)<0f)return;
            previous=inside ? lip:point;
            prevAft=aft;
            ignition=previousFeed=now;
            untilNext=0;
            sample=0;
            arc=0;
            light=lastValue=first ? .43f : Glide;
            wasLit=true;
            feeding=true;
            inside=false;
        }
        if(lit!=wasLit){
            ignition=previousFeed;
            light=lastValue;
            first=false;
            wasLit=lit;
        }
        float s=now-ignition;
        float next=lit?Mathf.SmoothStep(light,strength,s/(first ? .29f : .56f))
                      :Mathf.Lerp(Glide,light,Afterglow(s));
        var delta=point-previous;
        float distance=delta.magnitude;
        float dt=Mathf.Max(0,now-previousFeed);
        // Maintain coverage while the launcher is still moving slowly.
        // Little fuel is represented by each mark in the first few metres.
        float stream=distance+jet*dt*Mathf.Clamp(.075f+2.1f*(next-Glide),.075f,1f);
        if(stream>.0001f){
            // Do not draw a bridge through a discontinuity, a teleport or
            // between real powered intervals. Interpolate along measured travel.
            if(distance>Mathf.Min(1400f,60f+4000f*(now-previousFeed))){
                Break();
                return;
            }
            float step=untilNext;
            float density=Mathf.Lerp(.24f,1f,Mathf.Clamp01(distance/stream*1.28f));
            while(step<=stream){
                float u=step/stream;
                float power=Mathf.Lerp(lastValue,next,u);
                Mark(previous+delta*u,Vector3.Lerp(prevAft,aft,u),dt*(1-u),power,density);
                // Thinner and cheaper in glide. Keep the same distance phase on restart.
                step+=spacing*Mathf.Lerp(1.62f,1f,Mathf.InverseLerp(Glide,.35f,power));
            }
            untilNext=step-stream;
        }
        previous=point;
        prevAft=aft;
        previousFeed=now;
        lastValue=next;
    }
    void Update(){
        if(Time.time-last>20f)Destroy(gameObject);
    }
}
