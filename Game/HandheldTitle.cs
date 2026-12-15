using System.Text.Json;
using Boom.Core;
using Godot;

namespace Boom;

internal sealed class HandheldTitle
{
    private const string FOLDER = "res://Generated/Stages/", ISLAND = ".Island.glb", ART = ".Overlay.glb", CAMERA = ".Camera.json";
    private const string DRAGON = "STATIC_StartDragon", GLOW = "STATIC_StartDragonGlow";
    private const int PRIMARY_SURFACE = 0, CAMERA_X = 0, WIDTH = 960, HEIGHT = 540;
    private const float DISTANCE = 12, NEAR = .05f;
    private readonly TitleShot[] _shots;
    private readonly Camera3D _camera;
    private readonly SubViewport _island;
    private readonly SubViewport? _files;
    private readonly Node3D? _dragon;
    private float _roll;
    private int _shot;
    private float _time;
    public Texture2D Landscape => _island.GetTexture();
    public Texture2D Logo { get; }
    public Texture2D? Dragon => _files?.GetTexture();

    public static HandheldTitle? Open(Node parent, Title game)
    {
        var path = ProjectSettings.GlobalizePath(FOLDER) + game;
        return File.Exists(path + CAMERA) && File.Exists(path + ISLAND) && File.Exists(path + ART)
            ? new HandheldTitle(parent, game, path)
            : null;
    }

    private HandheldTitle(Node parent, Title game, string path)
    {
        const float FIRE_WIDTH = 13.6f, CRYSTAL_WIDTH = 13.55f, FIRE_Y = -.33f, CRYSTAL_Y = -.84f;
        const float DRAGON_SIZE = 4.7f, DRAGON_Y = .25f;
        _shots = JsonSerializer.Deserialize<TitleShot[]>(File.ReadAllBytes(path + CAMERA))
            ?? throw new InvalidDataException("No title camera data.");
        _island = _Viewport(parent);
        _island.AddChild(StageModel.Load(path + ISLAND));
        _camera = _Camera(_island);
        _Frame();
        var overlay = StageModel.Load(path + ART);
        var logo = _Viewport(parent);
        logo.AddChild(overlay);
        var fire = game == Title.FireAndIce;
        _Ortho(logo, (fire ? FIRE_WIDTH : CRYSTAL_WIDTH) * HEIGHT / WIDTH, fire ? FIRE_Y : CRYSTAL_Y);
        logo.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        Logo = logo.GetTexture();
        if (fire)
        {
            _files = _Viewport(parent);
            _dragon = new Node3D();
            _files.AddChild(_dragon);
            _Ortho(_files, DRAGON_SIZE, DRAGON_Y);
        }

        Array.ForEach(overlay.GetChildren().OfType<MeshInstance3D>().ToArray(), _Layer);
    }

    private void _Layer(MeshInstance3D layer)
    {
        var name = layer.Name.ToString();
        if (_dragon != null && name.StartsWith(DRAGON, StringComparison.Ordinal))
            layer.Reparent(_dragon, false);

        if (layer.GetActiveMaterial(PRIMARY_SURFACE) is not BaseMaterial3D material)
            return;

        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        if (name != GLOW)
            return;

        material.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
    }

    private static SubViewport _Viewport(Node parent)
    {
        var view = new SubViewport
        {
            Size = new(WIDTH, HEIGHT), OwnWorld3D = true, TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        parent.AddChild(view);
        return view;
    }

    private static Camera3D _Camera(SubViewport view)
    {
        var camera = new Camera3D
        {
            Near = NEAR,
            Environment = new Godot.Environment
            {
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.SkyBlue
            }
        };
        view.AddChild(camera);
        return camera;
    }

    private static void _Ortho(SubViewport view, float size, float y)
    {
        var camera = _Camera(view);
        camera.Projection = Camera3D.ProjectionType.Orthogonal;
        camera.Size = size;
        camera.Position = new(CAMERA_X, y, DISTANCE);
    }

    public void Display(Page page, bool selected)
    {
        var visible = page == Page.Library || page == Page.Start && selected;
        _island.RenderTargetUpdateMode = visible ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if (_files == null)
            return;

        var files = selected && page is Page.Slots or Page.ConfirmDelete;
        _files.RenderTargetUpdateMode = files ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }

    public void Advance(float delta)
    {
        const float PITCH = -.38f, YAW = 1.05f, SPEED = .32f;
        if (_dragon != null && _files?.RenderTargetUpdateMode == SubViewport.UpdateMode.Always)
        {
            _roll = (_roll + delta * SPEED) % Mathf.Tau;
            _dragon.Rotation = new(PITCH, YAW, _roll);
        }

        if (_island.RenderTargetUpdateMode == SubViewport.UpdateMode.Disabled)
            return;

        _time += delta;
        if (_time >= _shots[_shot].Duration)
        {
            _time -= _shots[_shot].Duration;
            _shot = (_shot + 1) % _shots.Length;
        }

        _Frame();
    }

    private void _Frame()
    {
        var clip = _shots[_shot];
        var (p, q) = clip.Sample(_time);
        _camera.Fov = clip.Fov;
        _camera.Position = new(p.X, p.Y, p.Z);
        _camera.Quaternion = new(q.X, q.Y, q.Z, q.W);
    }
}
