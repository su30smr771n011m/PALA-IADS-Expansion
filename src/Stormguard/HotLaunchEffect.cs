using UnityEngine;
using Pala.Visual;

namespace LocalStormguard;

internal sealed class HotLaunchEffect : MonoBehaviour
{
	private Renderer envelope;

	private Renderer core;
	private MotorFlame flame;
	private bool fallback;

	private ParticleSystem smoke;

	private ParticleSystem residual;

	private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

	private float firedAt = -100f;

	private bool emitting;

	private float residualUntil = -1f;

	internal static HotLaunchEffect Create(Transform rack)
	{
		GameObject gameObject = new GameObject("Ward-ER rear backblast");
		gameObject.layer = rack.gameObject.layer;
		gameObject.transform.SetParent(rack, worldPositionStays: false);
		HotLaunchEffect hotLaunchEffect = gameObject.AddComponent<HotLaunchEffect>();
		hotLaunchEffect.smoke = WardNativeSmoke.Clone("smokeParticles/smokeParticlesStart", gameObject.transform);
		ParticleSystem.MainModule main = hotLaunchEffect.smoke.main;
		main.loop = true;
		main.maxParticles = 384;
		WardNativeSmoke.GroundWash(hotLaunchEffect.smoke,32f,6.6f,3.9f,.22f);
		ParticleSystem.EmissionModule emission = hotLaunchEffect.smoke.emission;
		emission.rateOverTime = 115f;
		hotLaunchEffect.residual = WardNativeSmoke.Clone("smokeParticles/smokeParticlesStart", gameObject.transform);
		ParticleSystem.MainModule main2 = hotLaunchEffect.residual.main;
		main2.loop = true;
		main2.maxParticles = 160;
		WardNativeSmoke.GroundWash(hotLaunchEffect.residual,6f,5.4f,5.5f,.14f);
		ParticleSystem.EmissionModule emission2 = hotLaunchEffect.residual.emission;
		emission2.rateOverTime = 35f;
		return hotLaunchEffect;
	}

	internal void Fire(Vector3 rear)
	{
		base.transform.localPosition = rear - Vector3.forward * 0.04f;
		SmokeWake.Ground(transform,1f);
		firedAt = Time.time;
		residual.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
		residualUntil = -1f;
		smoke.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
		smoke.Play(withChildren: false);
		smoke.Emit(14);
		emitting = true;
	}

	internal void StopEmission()
	{
		if (emitting)
		{
			emitting = false;
			smoke.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
			residual.Play(withChildren: false);
			residualUntil = Time.time + 1.2f;
		}
	}

	private void LateUpdate()
	{
		if (residualUntil >= 0f)
		{
			float num = residualUntil - Time.time;
			ParticleSystem.EmissionModule emission = residual.emission;
			emission.rateOverTime = 35f * Mathf.Clamp01(num / 1.2f);
			if (num <= 0f)
			{
				residual.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmitting);
				residualUntil = -1f;
			}
		}
		float num2 = Time.time - firedAt;
		float num3 = Mathf.Clamp01(num2 / 0.025f) * (1f - Mathf.SmoothStep(0f, 1f, (num2 - 0.12f) / 0.18f));
		if(!fallback) {
			if(num3<=0f) {
				if(flame!=null && flame.Visible)flame.Hide();
				return;
			}
			try {
				// A brief flare at the open end of the rail. The rear plate
				// remains clear once the nozzle has moved out of the tube.
				if(flame==null) {
					MotorPresentation.Prepare(null);
					flame = new MotorFlame(transform,.125f);
				}
				flame.Update(num3,1f,MotorPresentation.Expansion(transform.position.GlobalY()));
				return;
			} catch(System.Exception ex) {
				flame?.Dispose();
				flame=null;
				MotorPresentation.Warn(ex);
				fallback=true;
				envelope=WardEffects.Render(transform,false);
				core=WardEffects.Render(transform,true);
				core.transform.localScale=envelope.transform.localScale=Vector3.one*(45f/58f);
			}
		}
		Set(envelope,num3*4.2f);
		Set(core,num3*6f);
	}

	private void OnDisable(){flame?.Hide();firedAt=-100f;}
	private void OnDestroy(){flame?.Dispose();}

	private void Set(Renderer r, float amount)
	{
		r.enabled = amount > 0.001f;
		if (r.enabled)
		{
			block.Clear();
			block.SetColor("_BaseColor", new Color(amount, amount, amount, 1f));
			r.SetPropertyBlock(block);
		}
	}
}
