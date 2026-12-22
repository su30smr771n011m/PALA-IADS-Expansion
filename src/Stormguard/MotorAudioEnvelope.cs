using System;

namespace LocalStormguard;

internal static class MotorAudioEnvelope
{
	internal static float[] Extend(float[] source, int channels, int rate, float pitch, float burnSeconds)
	{
		if (source == null || channels < 1 || rate < 1 || source.Length % channels != 0 || source.Length / channels < 12 * rate || pitch <= 0f || float.IsNaN(pitch) || float.IsInfinity(pitch) || float.IsNaN(burnSeconds) || float.IsInfinity(burnSeconds))
		{
			throw new ArgumentException("Invalid R9 motor audio contract.");
		}
		int num = Math.Max(0, (int)Math.Round(((double)(burnSeconds * pitch) - 11.0) * (double)rate));
		if (num == 0)
		{
			return (float[])source.Clone();
		}
		int num2 = 8 * rate;
		int num3 = 4 * rate;
		int num4 = 4 * rate;
		int num5 = Math.Max(1, Math.Min((int)((double)rate * 0.04), num / 2));
		float[] array = new float[source.Length + num * channels];
		Array.Copy(source, 0, array, 0, num2 * channels);
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < channels; j++)
			{
				int num6 = i % num4;
				float num7 = source[(num3 + num6) * channels + j];
				if (num6 < num5 && i >= num4)
				{
					num7 = Mix(source[(num2 + num6) * channels + j], num7, num6, num5);
				}
				if (i < num5)
				{
					num7 = Mix(source[(num2 + i) * channels + j], num7, i, num5);
				}
				if (i >= num - num5)
				{
					num7 = Mix(num7, source[(num2 - num + i) * channels + j], i - (num - num5), num5);
				}
				array[(num2 + i) * channels + j] = num7;
			}
		}
		Array.Copy(source, num2 * channels, array, (num2 + num) * channels, source.Length - num2 * channels);
		return array;
	}

	private static float Mix(float a, float b, int frame, int length)
	{
		double num = ((length <= 1) ? 1.0 : ((double)frame / (double)(length - 1)));
		return (float)Math.Max(-1.0, Math.Min(1.0, (double)a * Math.Cos(num * Math.PI * 0.5) + (double)b * Math.Sin(num * Math.PI * 0.5)));
	}
}
