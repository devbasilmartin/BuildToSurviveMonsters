using System;
using System.Collections.Generic;
using Raylib_cs;
using static Raylib_cs.Raylib;

public sealed class GameAudio : IDisposable
{
    readonly Dictionary<SoundId, Sound> _sounds = new();
    readonly bool _openedDevice;
    readonly bool _enabled;

    public GameAudio()
    {
        if (!IsAudioDeviceReady())
        {
            InitAudioDevice();
            _openedDevice = true;
        }
        if (!IsAudioDeviceReady()) return; // stay disabled; Play is a no-op

        foreach (SoundId id in Enum.GetValues<SoundId>())
        {
            Wave wave = LoadWaveFromMemory(".wav", SoundSynth.Wav(id));
            _sounds[id] = LoadSoundFromWave(wave);
            UnloadWave(wave);
        }
        _enabled = true;
    }

    public void Play(SoundId id)
    {
        if (!_enabled) return;
        if (_sounds.TryGetValue(id, out var s)) PlaySound(s);
    }

    public void Dispose()
    {
        foreach (var s in _sounds.Values) UnloadSound(s);
        _sounds.Clear();
        if (_openedDevice && IsAudioDeviceReady()) CloseAudioDevice();
    }
}
