using System;
using UnityEngine;

namespace LocalStormguard;

// Only invoked on the private, inactive PALA templates. All clocks, launch
// transforms and release authority stay on the game's launcher and Motor.
internal static class RoundPlumes
{
    // The TEL's native launch transform is the centre of a stowed round.
    internal const float Lip = 3.93f;

    // Native detonation reparents these systems to Datum.origin for 20 s.
    // emitLifetime is the time the nozzle writes points, not the life of a point.
    internal static void Trail(TrailEmitter writer, float burn, float width,
        float step, int capacity, bool heavy = false)
    {
        if(!writer) return;
        var ps=(ParticleSystem)NativeAccess.Get(writer,"trailSystem");
        if(!ps || ps.trails.mode!=ParticleSystemTrailMode.Ribbon || !ps.trails.enabled)return;
        var main=ps.main;
        main.stopAction=ParticleSystemStopAction.None;
        main.maxParticles=Math.Max(main.maxParticles,capacity);
        main.startLifetime=heavy ? 19.6f : 19f;
        main.startSize=width>0f ? width : (heavy ? 24f : 15f);
        var clock=ps.GetComponent<RibbonClock>();
        if(!clock)clock=ps.gameObject.AddComponent<RibbonClock>();
        clock.outlet=NativeAccess.Get(writer,"emitTransform") as Transform;
        if(!clock.outlet)clock.outlet=writer.transform;
        // The donor adds full carrier velocity to each point. In a rising
        // launch that compresses the sheet at the head and drags it off the
        // pad. The launch cloud already has a separate downward velocity.
        main.startSpeed=.7f;
        var motion=ps.velocityOverLifetime;
        motion.enabled=true;
        motion.speedModifier=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
            new Keyframe(0,.16f),new Keyframe(.004f,.035f),new Keyframe(.012f,.005f),
            new Keyframe(.03f,0f),new Keyframe(1f,0f)));
        NativeAccess.Set(writer,"segmentLength",step);
        NativeAccess.Set(writer,"opacity",heavy?.98f:.89f);
        NativeAccess.Set(writer,"opacityVariation",.13f);
        NativeAccess.Set(writer,"scaleVariation",.073f);
        if(burn>0f)NativeAccess.Set(writer,"emitLifetime",burn);
        // Stock smokeRibbonScatter has a soft centre about 40% of the
        // texture width. Let the narrow neck open quickly, then let the
        // cloud spread slowly. Keeping the donor curve over 19 s left the
        // bright centre under a pixel wide on the distant climb.
        bool tel=width>0f;
        var size=ps.sizeOverLifetime;
        size.enabled=true;
        size.separateAxes=false;
        size.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
            new Keyframe(0f,tel?.024f:.045f,0f,3.5f),
            new Keyframe(.017f,tel?.076f:.116f,3.4f,3.4f),
            new Keyframe(.055f,tel?.195f:.24f,3.35f,3.35f),
            new Keyframe(.14f,tel?.48f:.45f,2.95f,2.95f),
            new Keyframe(.23f,tel?.665f:.585f,.64f,.64f),
            new Keyframe(1f,1.08f)));
        // The donor also fades both ends as a fraction of total ribbon
        // length. That hides hundreds of metres once the missile is fast.
        // Fade by point age below, keeping only a short soft edge here.
        var trails=ps.trails;
        // Points use Datum's coordinate system. Unity's automatic ribbon
        // attachment draws a line to the wrong origin after a world shift.
        trails.attachRibbonsToTransform=false;
        trails.widthOverTrail=1f;
        trails.sizeAffectsWidth=true;
        var edge=new Gradient();
        edge.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
            new[]{new GradientAlphaKey(.79f,0f),new GradientAlphaKey(1f,.002f),
                  new GradientAlphaKey(.95f,.90f),new GradientAlphaKey(.44f,1f)});
        trails.colorOverTrail=edge;
        var tint=ps.colorOverLifetime;
        var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
            new[]{new GradientAlphaKey(.27f,0f),new GradientAlphaKey(.76f,.009f),new GradientAlphaKey(1f,.037f),
                  new GradientAlphaKey(heavy?.70f:.57f,.46f),new GradientAlphaKey(.17f,.84f),new GradientAlphaKey(0f,1f)});
        tint.enabled=true;
        tint.color=gradient;
    }

    // Set up a timed, finite vent using the game's soft smoke sprite. The
    // particle simulation stays in datum space when the carrier changes cell.
    static ParticleSystem Burst(Transform parent,string name,float delay,float duration,
        float count,float minSize,float maxSize,float speed,float angle,float age,float alpha)
    {
        var ps=WardNativeSmoke.Clone("smokeParticles/smokeParticlesStart",parent);
        ps.name=name;
        ps.transform.localRotation=Quaternion.identity;
        var main=ps.main;
        main.loop=false;
        main.stopAction=ParticleSystemStopAction.None;
        main.duration=duration;
        main.startDelay=delay;
        main.startLifetime=new ParticleSystem.MinMaxCurve(age*.66f,age);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.42f*speed,speed);
        main.startSize=new ParticleSystem.MinMaxCurve(minSize,maxSize);
        main.startColor=new Color(.91f,.925f,.94f,alpha);
        main.maxParticles=96;
        var inherit=ps.inheritVelocity;
        inherit.enabled=false;
        var shape=ps.shape;
        shape.enabled=true;
        shape.shapeType=ParticleSystemShapeType.Cone;
        shape.rotation=Vector3.zero;
        shape.position=Vector3.zero;
        shape.randomDirectionAmount=0;
        shape.angle=angle;
        shape.radius=.23f;
        var em=ps.emission;
        em.enabled=true;
        em.SetBursts(Array.Empty<ParticleSystem.Burst>());
        em.rateOverTime=count/duration;
        em.rateOverDistance=0f;
        return ps;
    }

    // Drive a fast, connected stream into a slower rolling bank. In particular
    // the donor's speed limit and its very small initial sprites cannot be
    // inherited here. All offsets and drift are rendered in datum space.
    static void Expand(ParticleSystem ps, float ramp, float spread, float drift, bool impact)
    {
        var limit=ps.limitVelocityOverLifetime;
        limit.enabled=false;
        var v=ps.velocityOverLifetime;
        v.enabled=true;
        v.x=v.y=v.z=new ParticleSystem.MinMaxCurve(0f);
        v.speedModifier=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
            new Keyframe(0,1),new Keyframe(.016f,.84f),new Keyframe(.037f,.27f),
            new Keyframe(.074f,.047f),new Keyframe(.16f,.014f),new Keyframe(1,0)));
        var sizes=ps.sizeOverLifetime;
        sizes.enabled=true;
        sizes.separateAxes=false;
        sizes.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
            new Keyframe(0,ramp),new Keyframe(.041f,.84f),new Keyframe(.24f,1.21f),
            new Keyframe(1,spread)));
        var grad=new Gradient();
        grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(.72f,0),new GradientAlphaKey(1,.037f),
                new GradientAlphaKey(.56f,.32f),new GradientAlphaKey(.13f,.71f),new GradientAlphaKey(0,1)});
        var tint=ps.colorOverLifetime;
        tint.enabled=true;
        tint.color=grad;
        var noise=ps.noise;
        noise.strength=new ParticleSystem.MinMaxCurve(drift,AnimationCurve.EaseInOut(0,0,.28f,1));
        noise.frequency=.055f;
        if(!impact)return;
        WardNativeSmoke.GroundCollision(ps);
        var hit=ps.collision;
        hit.bounce=.04f;
        hit.radiusScale=.085f;
        hit.dampen=.32f;
    }

    internal static void Tube(MissileLauncher launcher,Transform root)
    {
        // MissileLauncher.Fire moves this origin to the selected cell and
        // plays its children once. The gas stays on the launcher, with no
        // fire, light or rear jet while the missile is inside its tube.
        var mount=new GameObject("RAM-97 gas release"){layer=root.gameObject.layer};
        mount.transform.SetParent(root,false);
        mount.transform.localRotation=Quaternion.Euler(-90,0,0);
        var trigger=mount.AddComponent<ParticleSystem>();
        trigger.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=trigger.main;
        main.loop=false;
        main.duration=.37f;
        main.playOnAwake=false;
        var emission=trigger.emission;
        emission.enabled=false;
        trigger.GetComponent<ParticleSystemRenderer>().enabled=false;
        var first=Burst(mount.transform,"RAM-97 ejection",0f,.125f,15f,1.7f,2.45f,12f,29f,2.4f,.22f);
        first.transform.localPosition=Vector3.forward*Lip;
        Expand(first,.55f,1.8f,.68f,false);
        var gas=Burst(mount.transform,"RAM-97 vent",.235f,.21f,29f,2.5f,4.35f,16f,74f,5.3f,.24f);
        gas.transform.localPosition=Vector3.forward*Lip;
        Expand(gas,.65f,1.94f,.98f,false);
        var mist=gas.main;
        mist.startColor=new Color(.58f,.58f,.57f,.32f);
        NativeAccess.Set(launcher,"launchParticles",trigger);
    }

    internal static void Heavy(Transform root,Array motors)
    {
        TrailEmitter shared=null;
        for(int index=0;index<2;index++)
        {
            var motor=motors.GetValue(index);
            var particles=(ParticleSystem[])NativeAccess.Get(motor,"particleSystems");
            var flame=particles[0];
            var writer=((TrailEmitter[])NativeAccess.Get(motor,"trailEmitters"))[0];
            if(!flame || !writer || !flame.transform.IsChildOf(root) || !writer.transform.IsChildOf(root))
                throw new InvalidOperationException("RAM-97 clone lost its local motor effects");
            bool boost=index==0;
            if(boost)
            {
                // Native Burnout(false) stops looping roots recursively but
                // leaves the writer running. Play a single non-looping ribbon
                // beside the flame under Effects so it survives that stop.
                // Both motors still stop this writer on Destruct.
                shared=writer;
                var ps=writer.GetComponent<ParticleSystem>();
                ps.transform.SetParent(flame.transform.parent,true);
                float handoff=(float)NativeAccess.Get(motor,"burnTime");
                float total=handoff+(float)NativeAccess.Get(motors.GetValue(1),"burnTime");
                // One point per physics tick at most, 19.6 s at up to 120 Hz.
                Trail(writer,total,52f,7f,2560,true);
                var ribbon=ps.main;
                ribbon.loop=false;
                ribbon.duration=total;
                // Vary fresh points only. Existing smoke keeps its size as
                // the output narrows through the booster-to-sustainer change.
                ribbon.startSize=new ParticleSystem.MinMaxCurve(52f,new AnimationCurve(
                    new Keyframe(0f,1f),new Keyframe((handoff-.65f)/total,1f),
                    new Keyframe((handoff+1.6f)/total,.83f),new Keyframe(1f,.78f)));
                NativeAccess.Set(writer,"emitDelay",0f);
                NativeAccess.Set(writer,"emitCounter",1f);
                Array.Resize(ref particles,particles.Length+1);
                particles[particles.Length-1]=ps;
                NativeAccess.Set(motor,"particleSystems",particles);
            }
            else
            {
                writer.enabled=false;
                NativeAccess.Set(motor,"trailEmitters",new[]{shared});
            }
            // Motor.Burnout stops looping roots and their children. The
            // original two-second non-looping booster ended during boost.
            var jet=flame.main;
            jet.loop=true;
            jet.startSizeMultiplier*=boost?1.45f:1.32f;
            if(!boost)continue;
            var smoke=flame.transform.Find("smokeParticles").GetComponent<ParticleSystem>();
            var cloud=smoke.main;
            cloud.loop=true;
            cloud.maxParticles=256;
            cloud.startLifetime=new ParticleSystem.MinMaxCurve(1.25f,1.9f);
            cloud.startSize=new ParticleSystem.MinMaxCurve(5.8f,9.3f);
            var em=smoke.emission;
            em.rateOverTime=76f;
            // The motor itself starts this short wash above the TEL, at its
            // actual ignition. No synthetic timer or sustained ground effect.
            // Use the actual round aft axis. The donor flame has its own art
            // rotation, and the tube motion is finished before this fires.
            var aft=flame.transform.InverseTransformDirection(-root.forward);
            var wash=Burst(flame.transform,"RAM-97 ignition",0f,.465f,85f,6.8f,10.5f,118f,16f,9.2f,.225f);
            wash.transform.localRotation=Quaternion.LookRotation(aft);
            wash.transform.localPosition=aft*.45f;
            Expand(wash,.31f,2.1f,1.55f,true);
            // Broader edges hit and roll along the terrain. No terrain decal
            // or flat ground assumption, even on a raised pad.
            var skirt=Burst(flame.transform,"RAM-97 ground roll",.012f,.26f,86f,10.4f,16.8f,137f,48f,14.4f,.155f);
            skirt.transform.localRotation=wash.transform.localRotation;
            skirt.transform.localPosition=aft*1.15f;
            Expand(skirt,.29f,2.12f,1.4f,true);
            var dust=skirt.main;
            dust.startColor=new Color(.47f,.435f,.38f,.18f);
            var ground=skirt.collision;
            ground.dampen=.19f;
            // Feather the rising column into the ribbon. Taper the opacity
            // of new puffs, not their frequency, as the launcher falls away.
            var stem=Burst(flame.transform,"RAM-97 rising column",.16f,3.65f,252f,8.7f,13.6f,6f,24f,12.1f,.215f);
            stem.transform.localRotation=wash.transform.localRotation;
            stem.transform.localPosition=aft*.7f;
            var retained=stem.main;
            retained.maxParticles=264;
            var white=new Color(.91f,.925f,.94f);
            var output=new Gradient();
            output.SetKeys(new[]{new GradientColorKey(white,0),new GradientColorKey(white,1)},
                new[]{new GradientAlphaKey(.215f,0),new GradientAlphaKey(.215f,.39f),
                    new GradientAlphaKey(.12f,.69f),new GradientAlphaKey(.036f,.88f),new GradientAlphaKey(0,1)});
            retained.startColor=output;
            Expand(stem,.45f,2.24f,1.6f,false);
            var fade=stem.colorOverLifetime;
            var shape=new Gradient();
            shape.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.1f,0),new GradientAlphaKey(.82f,.088f),
                    new GradientAlphaKey(.46f,.31f),new GradientAlphaKey(.1f,.77f),new GradientAlphaKey(0,1)});
            fade.color=shape;
        }
    }
}
