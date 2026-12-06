using System;
using System.IO;

public enum SoundId { Gunshot, Melee, ZombieGroan, Explosion, Beep }

/// <summary>Pure in-memory sound synthesis. No Raylib calls, so it is testable headless.</summary>
public static class SoundSynth
{
    const int SampleRate = 44100;
    const int NoiseSeed = 1337;

    public static short[] Tone(float frequency, float duration, float volume)
    {
        int count = (int)(SampleRate * duration);
        var samples = new short[count];
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            float fade = Math.Min(1f, Math.Min(t / 0.05f, (duration - t) / 0.05f)); // fade in/out
            float s = MathF.Sin(2f * MathF.PI * frequency * t) * fade * volume;
            samples[i] = (short)(s * 32767);
        }
        return samples;
    }

    public static short[] Noise(float duration, float volume, int seed)
    {
        int count = (int)(SampleRate * duration);
        var samples = new short[count];
        var rng = new Random(seed);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            float fade = Math.Max(0f, Math.Min(1f, (duration - t) / 0.1f)); // fade out
            float s = ((rng.NextSingle() * 2f) - 1f) * fade * volume;
            samples[i] = (short)(s * 32767);
        }
        return samples;
    }

    public static byte[] ToWav(short[] samples, int sampleRate = 44100)
    {
        int dataLen = samples.Length * 2;
        using var ms = new MemoryStream(44 + dataLen);
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            bw.Write(new[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataLen);
            bw.Write(new[] { 'W', 'A', 'V', 'E' });
            bw.Write(new[] { 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((ushort)1);          // PCM
            bw.Write((ushort)1);          // mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);     // byte rate
            bw.Write((ushort)2);          // block align
            bw.Write((ushort)16);         // bits per sample
            bw.Write(new[] { 'd', 'a', 't', 'a' });
            bw.Write(dataLen);
            foreach (short s in samples) bw.Write(s);
        }
        return ms.ToArray();
    }

    public static byte[] Wav(SoundId id) => id switch
    {
        SoundId.Gunshot     => ToWav(Tone(800f, 0.15f, 0.7f)),
        SoundId.Melee       => ToWav(Tone(400f, 0.1f, 0.5f)),
        SoundId.ZombieGroan => ToWav(Tone(120f, 0.5f, 0.4f)),
        SoundId.Explosion   => ToWav(Noise(0.4f, 0.8f, NoiseSeed)),
        SoundId.Beep        => ToWav(Tone(1000f, 0.1f, 0.6f)),
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };
}
