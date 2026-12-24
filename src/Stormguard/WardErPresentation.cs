using System;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

internal sealed class WardErPresentation : MonoBehaviour
{
	public GameObject Folded;

	public GameObject Extended;

	public Transform Nozzle;

	public Renderer Envelope;

	public Renderer Core;

	private Missile missile;

	private WardErGuidance guidance;

	private bool opened;

	private bool wasBurning;

	private float ignition = -1f;

	private float extinguished = -1f;

	private float lastBrightness = -1f;

	private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

	private static readonly AccessTools.FieldRef<Missile, Vector3> Inputs = AccessTools.FieldRefAccess<Missile, Vector3>("inputs");

	internal static void Fit(WardErPresentation presentation, Missile missile)
	{
		float num = -2.4f;
		float num2 = WardEffects.MeasureNozzle(presentation.Extended, missile.transform, num);
		if (!(num2 > 0.01f) || !(num2 < 0.4f))
		{
			throw new InvalidOperationException("Ward-ER nozzle aperture was not measured.");
		}
		Transform transform = new GameObject("Ward exhaust origin").transform;
		transform.SetParent(missile.transform, worldPositionStays: false);
		transform.localPosition = new Vector3(0f, 0f, num);
		presentation.Nozzle = transform;
		// The inner edge sits 2.77 mm inside the larger outer ring. Keep the
		// original steering pivot for the smoke, flame and terminal pulse.
		var throat = new GameObject("RAM-68 aperture"){layer=missile.gameObject.layer}.transform;
		throat.SetParent(transform,false);
		throat.localPosition=Vector3.forward*.00277f;
		if(Pala.Visual.MotorPresentation.Fit(missile,throat,.085f,missile.transform.Find("Effects")))
		{
			missile.GetComponent<Pala.Visual.MotorPresentation>().flameGain=1.18f;
			return;
		}
		float scale = num2 / 0.464f;
		presentation.Envelope = Plume(transform, core: false, scale);
		presentation.Core = Plume(transform, core: true, scale);
	}

	private static Renderer Plume(Transform nozzle, bool core, float scale)
	{
		Renderer renderer = WardEffects.Render(nozzle, core);
		renderer.transform.localScale = Vector3.one * (scale * 1.12f);
		renderer.enabled = false;
		return renderer;
	}

	private void Awake()
	{
		missile = GetComponent<Missile>();
		guidance = GetComponent<WardErGuidance>();
	}

	private void LateUpdate()
	{
		if (!(missile == null))
		{
			if (!opened && ((guidance != null && guidance.Cleared) || (!missile.LocalSim && missile.timeSinceSpawn > 0.32f)))
			{
				opened = true;
				Folded.SetActive(value: false);
				Extended.SetActive(value: true);
			}
			bool flag = !missile.disabled && missile.EngineOn();
			if (flag && !wasBurning)
			{
				ignition = Time.time;
				extinguished = -1f;
			}
			if (!flag && wasBurning)
			{
				extinguished = Time.time;
			}
			wasBurning = flag;
			float num = ((ignition < 0f) ? 0f : Mathf.SmoothStep(0f, 1f, (Time.time - ignition) / 0.08f));
			if (extinguished >= 0f)
			{
				num *= 1f - Mathf.SmoothStep(0f, 1f, (Time.time - extinguished) / 0.18f);
			}
			if (Nozzle != null)
			{
				Vector3 vector = Inputs(missile);
				float num2 = ((guidance != null) ? (8f * guidance.TvcAuthority) : 0f);
				Nozzle.localRotation = (flag ? Quaternion.Euler(vector.x * num2, (0f - vector.y) * num2, 0f) : Quaternion.identity);
			}
			if (Envelope && num != lastBrightness)
			{
				lastBrightness = num;
				Set(Envelope, num * 4.2f);
				Set(Core, num * 6f);
			}
		}
	}

	private void Set(Renderer renderer, float brightness)
	{
		if (!(renderer == null))
		{
			renderer.enabled = brightness > 0.001f;
			block.Clear();
			block.SetColor("_BaseColor", new Color(brightness, brightness, brightness, 1f));
			renderer.SetPropertyBlock(block);
		}
	}
}
