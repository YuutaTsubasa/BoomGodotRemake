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
    private VideoStreamPlayer? _player;
    private Texture2D? _poster;
    public Title Game => game;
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

        var poster = string.Format(STILL, game);
        if (ResourceLoader.Exists(poster))
            _poster = GD.Load<Texture2D>(poster);

        var movie = string.Format(CLIP, game);
        if (!Godot.FileAccess.FileExists(movie))
            return;

        _player = new VideoStreamPlayer
        {
            Stream = new VideoStreamTheora { File = movie },
            Loop = true, Expand = true, VolumeDb = SILENT,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        Surface.GetParent().AddChild(_player);
        _player.Play();
    }

    public void Display(Session state)
    {
        var preview = state.Page is Page.Library or Page.Start;
        var texture = preview ? _player?.GetVideoTexture() ?? _poster : _poster;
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
