using System.Collections.Generic;
using Godot;

namespace LittleAcre;

/// <summary>
/// Pooled sound effects + looping music with fade (port of the Unity AudioManager / MusicManager).
/// </summary>
public partial class Audio : Node
{
    public static Audio I { get; private set; }
    readonly List<AudioStreamPlayer> _pool = new();
    readonly Dictionary<string, AudioStream> _streams = new();
    AudioStreamPlayer _music;
    public bool Muted { get; private set; }

    public override void _Ready()
    {
        I = this;
        for (int i = 0; i < 8; i++)
        {
            var p = new AudioStreamPlayer { VolumeDb = -4 };
            AddChild(p); _pool.Add(p);
        }
        _music = new AudioStreamPlayer { VolumeDb = -10 };
        AddChild(_music);
    }

    AudioStream Get(string name)
    {
        if (_streams.TryGetValue(name, out var s)) return s;
        foreach (var ext in new[] { ".ogg", ".mp3" })
        {
            var path = $"res://assets/audio/{name}{ext}";
            if (ResourceLoader.Exists(path)) { s = GD.Load<AudioStream>(path); break; }
        }
        _streams[name] = s;
        return s;
    }

    public void Play(string name, float pitchJitter = 0.06f)
    {
        var s = Get(name);
        if (s == null) return;
        AudioStreamPlayer free = _pool[0];
        foreach (var p in _pool) if (!p.Playing) { free = p; break; }
        free.Stream = s;
        free.PitchScale = 1f + (float)GD.RandRange(-pitchJitter, pitchJitter);
        free.Play();
    }

    public void PlayMusic(string name)
    {
        var s = Get(name);
        if (s is AudioStreamOggVorbis ogg) ogg.Loop = true;
        if (_music.Stream == s && _music.Playing) return;
        _music.Stream = s;
        _music.VolumeDb = -40;
        _music.Play();
        CreateTween().TweenProperty(_music, "volume_db", -10f, 2.0);
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        AudioServer.SetBusMute(0, Muted);
    }
}
