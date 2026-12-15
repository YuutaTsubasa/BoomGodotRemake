using Boom.Core;
using Godot;

namespace Boom;

internal sealed class Panorama(Title game)
{
    private const string SHADER = "res://Backdrop.gdshader", CLIP = "res://Generated/{0}.ogv";
    private const string STILL = "res://Generated/{0}.png", MEDIA = "media", HAS_MEDIA = "has_media";
    private const string SIZE = "panel_size", WORLD = "world", TYPE = "page";
    private const float SILENT = -80;
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>(SHADER) };
    private HandheldTitle? _title;
    public Texture2D? Logo => _title?.Logo;
    public void Advance(float delta) => _title?.Advance(delta);
    private VideoStreamPlayer? _player;
    private VideoStreamPlayer? _slots;
    private Texture2D? _poster;
    public Title Game => game;
    public Texture2D? Brand { get; private set; }
    public Texture2D? Tag { get; private set; }
    public Texture2D? Rise { get; private set; }
    public Texture2D? Lyric { get; private set; }
    public Texture2D? Card { get; private set; }
    public Texture2D? Saved { get; private set; }
    public Texture2D? B { get; private set; }
    public Texture2D? FirstO { get; private set; }
    public Texture2D? SecondO { get; private set; }
    public Texture2D? M { get; private set; }
    public Texture2D? Of { get; private set; }
    public ColorRect Surface { get; } = new()
    {
        ShowBehindParent = true,
        MouseFilter = Control.MouseFilterEnum.Ignore
    };

    public void Start(bool noMedia)
    {
        Surface.Material = _material;
        _material.SetShaderParameter(WORLD, (int)game);
        if (noMedia)
            return;

        const string SLOT_CLIP = ".Slots", DOT = ".";
        Texture2D? Load(string part)
        {
            var path = string.Format(STILL, game + DOT + part);
            return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
        }

        if (game != Title.RiseOfLyric)
            _title = HandheldTitle.Open(Surface, game);

        const string STATUES = "Statues", FIRE = "Fire", SNOW = "Snow";
        const string DECOR = "decor", FROST = "frost", HEAT = "heat", ART = "has_art";
        if (Load(STATUES) is { } statues)
        {
            _material.SetShaderParameter(DECOR, statues);
            _material.SetShaderParameter(ART, true);
        }

        if (_title?.Dragon is { } dragon && Load(SNOW) is { } snow && Load(FIRE) is { } fire)
        {
            _material.SetShaderParameter(DECOR, dragon);
            _material.SetShaderParameter(FROST, snow);
            _material.SetShaderParameter(HEAT, fire);
            _material.SetShaderParameter(ART, true);
        }

        Brand = Load(nameof(Brand));
        Tag = Load(nameof(Tag));
        Rise = Load(nameof(Rise));
        Lyric = Load(nameof(Lyric));
        Card = Load(nameof(Card));
        Saved = Load(nameof(Saved));
        B = Load(nameof(B));
        FirstO = Load(nameof(FirstO));
        SecondO = Load(nameof(SecondO));
        M = Load(nameof(M));
        Of = Load(nameof(Of));
        var poster = string.Format(STILL, game);
        if (ResourceLoader.Exists(poster))
            _poster = GD.Load<Texture2D>(poster);

        if (_title == null)
            _player = _Play(string.Format(CLIP, game));

        _slots = _Play(string.Format(CLIP, game + SLOT_CLIP));
    }

    private VideoStreamPlayer? _Play(string movie)
    {
        if (!Godot.FileAccess.FileExists(movie))
            return null;

        var player = new VideoStreamPlayer
        {
            Stream = new VideoStreamTheora { File = movie },
            Loop = true, Expand = true, VolumeDb = SILENT,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        Surface.GetParent().AddChild(player);
        player.Play();
        return player;
    }

    public void Display(Session state)
    {
        var preview = state.Page is Page.Library or Page.Start;
        _title?.Display(state.Page, state.Game == game);
        var background = preview ? _title?.Landscape ?? _player?.GetVideoTexture() : _slots?.GetVideoTexture();
        var texture = background ?? _poster;
        _material.SetShaderParameter(HAS_MEDIA, texture != null && state.Page != Page.Playing);
        if (texture != null)
            _material.SetShaderParameter(MEDIA, texture);

        _material.SetShaderParameter(TYPE, (int)state.Page);
    }

    public void Layout(Rect2 area, bool show)
    {
        Surface.Visible = show;
        Surface.Position = area.Position;
        Surface.Size = area.Size;
        _material.SetShaderParameter(SIZE, area.Size);
    }
}
