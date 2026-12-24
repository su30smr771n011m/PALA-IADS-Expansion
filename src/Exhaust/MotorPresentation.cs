// A visual adapter only. Read the local motor and stock atmosphere, never change either.
using System;
using HarmonyLib;
using UnityEngine;

namespace Pala.Visual;

[DisallowMultipleComponent]
public sealed class MotorPresentation : MonoBehaviour
{
    // Serialized on inactive templates. No Unity materials or runtime listeners
    // belong to a stored missile, its encyclopedia entry or a spent booster.
    [SerializeField] Missile missile;
    [SerializeField] Transform nozzle;
    [SerializeField] float radius;
    // Flame-only gain on the cloned motor. Do not brighten the smoke material.
    [SerializeField] internal float flameGain=1f;
    [SerializeField] int cool, first;
    [SerializeField] Renderer[] replaced;
    static readonly AccessTools.FieldRef<Missile,int> Stage=AccessTools.FieldRefAccess<Missile,int>("motorStage");
    MotorFlame flame;
    SmokeWake wake;
    LocalStormguard.RibbonClock[] strips;
    // Keep only the native writers actually interrupted on the current stage.
    int stoppedStage=-1;
    System.Collections.Generic.List<TrailEmitter> stopped;
    Vector3 lip,lipAxis;
    bool hasLip,noCloud,hadWake;
    int writerStage=-1;
    float brightness,hot,priorHot,priorLight,changed,offAt;
    bool lit,fading,failed;
    int current=-1;
    static bool warned;
    // The single-burning Thunderclap drops its complete nozzle with the rear casing.
    public const int SeparatingBooster=-2;
    public static void Smoke(TrailEmitter writer) =>
        LocalStormguard.RoundPlumes.Trail(writer,0f,0f,5f,1024);

    internal static void Warn(Exception ex){
        if(warned)return;
        warned=true;
        Debug.LogWarning("[PALA exhaust] Using original rendering. "+ex.Message);
    }

    internal static void Prepare(Transform effects){
        if(!effects || !effects.Find("FireParticlesBooster")){
            foreach(var def in Encyclopedia.i.missiles)
                if(def && def.jsonKey=="AAM2" && def.unitPrefab){
                    effects=def.unitPrefab.transform.Find("Effects");
                    break;
                }
        }
        MotorFlame.Prepare(effects);
    }

    public static bool Fit(Missile missile,Transform nozzle,float apertureRadius,Transform stockEffects,
        int coolStage=1,int firstStage=0,params Renderer[] original)
    {
        if(!missile || !nozzle || !nozzle.IsChildOf(missile.transform) || !(apertureRadius>0f))return false;
        try{
            Prepare(stockEffects);
            var instance=missile.gameObject.AddComponent<MotorPresentation>();
            instance.missile=missile;
            instance.nozzle=nozzle;
            instance.radius=apertureRadius;
            instance.cool=coolStage;
            instance.first=firstStage;
            instance.replaced=original;
            // The original small SAM sprites relied on a strong point light.
            // Let the volume light its own core. Preserve some spill on the
            // rail and fuselage, once per actual light on the cloned motor.
            if(apertureRadius<.06f && LocalStormguard.NativeAccess.Get(missile,"motors") is Array motors){
                var seen=new System.Collections.Generic.HashSet<Light>();
                foreach(var motor in motors){
                    if(!(LocalStormguard.NativeAccess.Get(motor,"lights") is Light[] lights))continue;
                    foreach(var light in lights)if(light && light.transform.IsChildOf(missile.transform) && seen.Add(light)){
                        light.intensity*=.24f;
                        light.color=Color.Lerp(light.color,new Color(1f,.77f,.52f),.35f);
                    }
                }
            }
            foreach(var r in original)if(r)r.enabled=false;
            return true;
        }
        catch(Exception e){Warn(e);return false;}
    }

    internal static float Expansion(float metres){
        var curve=GameAssets.i.airDensityAltitude;
        float fraction=curve.Evaluate(Mathf.Max(0f,metres*.001f))/Mathf.Max(.001f,curve.Evaluate(0f));
        return 1f-Mathf.Sqrt(Mathf.Clamp01(fraction));
    }

    internal void SetLip(Vector3 position,Vector3 forward){
        if(!Datum.origin)return;
        lip=Datum.origin.InverseTransformPoint(position);
        lipAxis=Datum.origin.InverseTransformDirection(forward);
        hasLip=true;
    }
    void YieldToNative(int stage,bool powered){
        noCloud=true;
        if(wake)wake.Break();
        wake=null;
        if(strips!=null)foreach(var strip in strips)if(strip){
            strip.enabled=true;
            var renderer=strip.GetComponent<ParticleSystemRenderer>();
            if(renderer)renderer.forceRenderingOff=false;
        }
        if(powered && stoppedStage==stage && stopped!=null)
            foreach(var writer in stopped)if(writer && writer.gameObject.activeInHierarchy)writer.StartTrail();
    }
    void SilenceStrip(int stage){
        if(writerStage==stage)return;
        if(strips==null)strips=missile.GetComponentsInChildren<LocalStormguard.RibbonClock>(true);
        stopped?.Clear();
        stoppedStage=stage;
        foreach(var strip in strips)if(strip){
            strip.enabled=false;
            var renderer=strip.GetComponent<ParticleSystemRenderer>();
            if(renderer)renderer.forceRenderingOff=true;
            var trail=strip.GetComponent<TrailEmitter>();
            if(trail && trail.enabled){
                (stopped??=new System.Collections.Generic.List<TrailEmitter>(1)).Add(trail);
                trail.StopTrail();
            }
        }
        writerStage=stage;
    }
    void Smoke(bool powered,float now,int stage){
        if(noCloud)return;
        try{
            // The vertical rack's ejector starts a stock trail before ignition.
            // Keep the separate ejection cloud. Do not leave a ribbon at the lid.
            if(!powered && !wake){
                // The one-tick motor activates its writer *after* spawn and
                // advances the stage before the main ignition delay.
                if(first>0 && stage==first)SilenceStrip(first-1);
                return;
            }
            if(!wake){
                wake=SmokeWake.Begin(nozzle,radius,cool==SeparatingBooster,hasLip,lip,lipAxis,!hadWake);
                hadWake=true;
                hasLip=false;
            }
            SilenceStrip(stage);
            if(!wake.Feed(nozzle.position,-nozzle.forward,now,powered,stage>=cool && cool>=0))wake=null;
        }catch(Exception ex){
            Warn(ex);
            YieldToNative(stage,powered);
        }
    }

    void OnDisable(){
        flame?.Hide();
        if(wake)wake.Break();
        wake=null;
        hadWake=hasLip=false;
        writerStage=stoppedStage=-1;
        stopped?.Clear();
        brightness=0;
        lit=fading=false;
        current=-1;
    }
    void OnDestroy(){flame?.Dispose();flame=null;}

    void LateUpdate(){
        if(failed)return;
        if(!missile || missile.disabled || !missile.isActiveAndEnabled || !nozzle || !nozzle.gameObject.activeInHierarchy){
            if(current!=-1 || wake)OnDisable();
            return;
        }
        int index=-1;bool powered=false;
        try{
            float now=Time.time;
            index=Stage(missile);
            // RAM-45M stage zero is a one-tick ejection cue, without a burning nozzle.
            powered=index>=first && missile.EngineOn();
            if(powered){
                if(!lit || current!=index){
                    priorHot=brightness<=0 ? (index==cool?0:1) : hot;
                    priorLight=brightness;
                    changed=now;
                    current=index;
                }
                lit=true;fading=false;
                hot=Mathf.SmoothStep(priorHot,index==cool?0f:1f,(now-changed)/.25f);
                brightness=Mathf.SmoothStep(priorLight,1f,(now-changed)/.235f);
                Smoke(true,now,index);
                if(flame==null)flame=new MotorFlame(nozzle,radius);
            }else{
                Smoke(false,now,index);
                if(lit){
                    lit=false;fading=true;
                    // The RAM-57 discards the hot nozzle with its casing.
                    // Airframe condensation remains, with no powered flame.
                    if(cool==SeparatingBooster){
                        flame?.Hide();brightness=0f;fading=false;current=-1;return;
                    }
                    // Allow the following main stage one physics tick to take over.
                    offAt=now+(current==0 && cool==1 ? .04f:0);
                    priorLight=brightness;
                }
                if(!fading)return;
                brightness=Mathf.SmoothStep(priorLight,0f,(now-offAt)/.31f);
                if(brightness<=0f){flame?.Hide();fading=false;current=-1;return;}
            }
            flame?.Update(brightness*flameGain,hot,Expansion(nozzle.position.GlobalY()));
        }
        catch(Exception e){
            failed=true;
            flame?.Hide();
            if(replaced!=null)foreach(var r in replaced)if(r)r.enabled=true;
            Warn(e);
            if(!noCloud)YieldToNative(index,powered);
        }
    }
}
