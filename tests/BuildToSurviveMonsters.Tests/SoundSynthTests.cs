using System;
using System.Linq;
using System.Text;

namespace BuildToSurviveMonsters.Tests;

public class SoundSynthTests
{
    static string Ascii(byte[] b, int off, int len) => Encoding.ASCII.GetString(b, off, len);

    [Fact]
    public void ToWav_WritesCorrectHeader()
    {
        var samples = new short[] { 1, -2, 3, -4, 5 };
        byte[] w = SoundSynth.ToWav(samples);

        Assert.Equal("RIFF", Ascii(w, 0, 4));
        Assert.Equal(36 + samples.Length * 2, BitConverter.ToInt32(w, 4));
        Assert.Equal("WAVE", Ascii(w, 8, 4));
        Assert.Equal("fmt ", Ascii(w, 12, 4));
        Assert.Equal(16, BitConverter.ToInt32(w, 16));
        Assert.Equal(1, BitConverter.ToUInt16(w, 20));
        Assert.Equal(1, BitConverter.ToUInt16(w, 22));
        Assert.Equal(44100, BitConverter.ToInt32(w, 24));
        Assert.Equal(88200, BitConverter.ToInt32(w, 28));
        Assert.Equal(2, BitConverter.ToUInt16(w, 32));
        Assert.Equal(16, BitConverter.ToUInt16(w, 34));
        Assert.Equal("data", Ascii(w, 36, 4));
        Assert.Equal(samples.Length * 2, BitConverter.ToInt32(w, 40));
        Assert.Equal(44 + samples.Length * 2, w.Length);
        Assert.Equal(-2, BitConverter.ToInt16(w, 46));
    }

    [Theory]
    [InlineData(800f, 0.15f, 0.7f)]
    [InlineData(120f, 0.5f, 0.4f)]
    public void Tone_HasExpectedLengthPeakAndFades(float freq, float dur, float vol)
    {
        short[] s = SoundSynth.Tone(freq, dur, vol);
        Assert.Equal((int)(44100 * dur), s.Length);

        int peak = s.Max(x => Math.Abs((int)x));
        float max = vol * 32767;
        Assert.True(peak <= max, $"peak {peak} > {max}");
        Assert.True(peak > max / 2, $"peak {peak} <= {max / 2}");

        Assert.True(Math.Abs((int)s[0]) < 100);
        Assert.True(Math.Abs((int)s[^1]) < max * 0.05f);
    }

    [Fact]
    public void Noise_IsDeterministicPerSeed()
    {
        var a = SoundSynth.Noise(0.4f, 0.8f, 1);
        var b = SoundSynth.Noise(0.4f, 0.8f, 1);
        var c = SoundSynth.Noise(0.4f, 0.8f, 2);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Theory]
    [InlineData(SoundId.Gunshot)]
    [InlineData(SoundId.Melee)]
    [InlineData(SoundId.ZombieGroan)]
    [InlineData(SoundId.Explosion)]
    [InlineData(SoundId.Beep)]
    public void Wav_ForEverySound_IsValidAndNonEmpty(SoundId id)
    {
        byte[] w = SoundSynth.Wav(id);
        Assert.Equal("RIFF", Ascii(w, 0, 4));
        Assert.True(BitConverter.ToInt32(w, 40) > 0);
        Assert.Equal(44 + BitConverter.ToInt32(w, 40), w.Length);
    }
}
