using Boom.Core;
using Godot;

namespace Boom;

internal sealed class GameAudio
{
    private const float MUSIC_DB = -10, EFFECT_DB = -6, STEP_DB = -16;
    private const int VOICES = 8;
    private const string NORMALIZE = "edit/normalize";
    private readonly Godot.Collections.Dictionary _options = new() { [NORMALIZE] = true };
    private readonly AudioStreamPlayer _music = new() { VolumeDb = MUSIC_DB };
    private readonly AudioStreamPlayer[] _effects = new AudioStreamPlayer[VOICES];
    private readonly Dictionary<(Title, Sound), AudioStreamWav?> _clips = [];
    private Title _game;
    private int _voice;

    public GameAudio(Node parent)
    {
        parent.AddChild(_music);
        Array.ForEach(Enumerable.Range(0, VOICES).ToArray(), index =>
        {
            var player = new AudioStreamPlayer();
            parent.AddChild(player);
            _effects[index] = player;
        });
    }

    public void Display(Session state)
    {
        _game = state.Game;
        var menu = state.Page is Page.Library or Page.Start or Page.Slots or Page.ConfirmDelete;
        var theme = menu ? _Clip(Sound.Theme) : null;
        if (_music.Stream == theme)
            return;

        _music.Stop();
        _music.Stream = theme;
        if (theme == null)
            return;

        _music.Play();
    }

    public void Play(Sound sound)
    {
        if (_Clip(sound) is not { } clip)
            return;

        var player = _effects[_voice];
        _voice = (_voice + 1) % VOICES;
        player.Stream = clip;
        player.VolumeDb = sound == Sound.Step ? STEP_DB : EFFECT_DB;
        player.Play();
    }

    public void Stop()
    {
        _music.Stop();
        Array.ForEach(_effects, player => player.Stop());
    }

    private AudioStreamWav? _Clip(Sound sound)
    {
        const string PATH = "res://Generated/Stages/Audio/{0}/{1}.wav";
        var key = (_game, sound);
        if (_clips.TryGetValue(key, out var cached))
            return cached;

        var path = string.Format(PATH, _game, sound);
        var clip = Godot.FileAccess.FileExists(path) ? AudioStreamWav.LoadFromFile(path, _options) : null;
        if (clip != null && sound == Sound.Theme)
        {
            if (clip.LoopEnd <= clip.LoopBegin)
                clip.LoopEnd = (int)Math.Round(clip.GetLength() * clip.MixRate);

            clip.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        }
        else if (clip != null)
            clip.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;

        _clips[key] = clip;
        return clip;
    }
}
