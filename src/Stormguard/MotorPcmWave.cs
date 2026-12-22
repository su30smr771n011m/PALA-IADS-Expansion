using System.IO;
using System.Text;

namespace LocalStormguard;

internal sealed class MotorPcmWave
{
	internal int Channels;

	internal int Frequency;

	internal float[] Samples;

	internal static MotorPcmWave Read(byte[] bytes)
	{
		if (bytes == null || bytes.Length < 44 || bytes.Length > 33554432)
		{
			throw new InvalidDataException("Invalid motor WAV size.");
		}
		using BinaryReader binaryReader = new BinaryReader(new MemoryStream(bytes), Encoding.ASCII);
		if (new string(binaryReader.ReadChars(4)) != "RIFF")
		{
			throw new InvalidDataException("Motor WAV is not RIFF.");
		}
		long num = 8L + (long)binaryReader.ReadUInt32();
		if (num > bytes.Length || num < 44 || new string(binaryReader.ReadChars(4)) != "WAVE")
		{
			throw new InvalidDataException("Invalid motor WAV header.");
		}
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = -1;
		int num6 = 0;
		bool flag = false;
		while (binaryReader.BaseStream.Position + 8 <= num)
		{
			string text = new string(binaryReader.ReadChars(4));
			uint num7 = binaryReader.ReadUInt32();
			long position = binaryReader.BaseStream.Position;
			long num8 = position + num7 + (num7 & 1);
			if (num8 > num)
			{
				throw new InvalidDataException("Truncated motor WAV chunk.");
			}
			if (text == "fmt ")
			{
				if (flag || num7 < 16 || binaryReader.ReadUInt16() != 1)
				{
					throw new InvalidDataException("Motor WAV must be PCM16.");
				}
				num2 = binaryReader.ReadUInt16();
				num3 = binaryReader.ReadInt32();
				int num9 = binaryReader.ReadInt32();
				num4 = binaryReader.ReadUInt16();
				int num10 = binaryReader.ReadUInt16();
				if ((num2 != 1 && num2 != 2) || num3 < 8000 || num3 > 96000 || num10 != 16 || num4 != num2 * 2 || num9 != num3 * num4)
				{
					throw new InvalidDataException("Invalid motor WAV sample format.");
				}
				flag = true;
			}
			else if (text == "data")
			{
				if (num5 >= 0)
				{
					throw new InvalidDataException("Duplicate motor WAV data.");
				}
				num5 = (int)position;
				num6 = (int)num7;
			}
			binaryReader.BaseStream.Position = num8;
		}
		if (!flag || num5 < 0 || num6 == 0 || num6 % num4 != 0)
		{
			throw new InvalidDataException("Missing or incomplete motor WAV samples.");
		}
		float[] array = new float[num6 / 2];
		binaryReader.BaseStream.Position = num5;
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)binaryReader.ReadInt16() / 32768f;
		}
		return new MotorPcmWave
		{
			Channels = num2,
			Frequency = num3,
			Samples = array
		};
	}
}
