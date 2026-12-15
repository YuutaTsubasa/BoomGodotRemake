using Boom.Core;
using Godot;

namespace Boom;

internal sealed partial class StageView
{
    private const string HERO = "Hero.glb", ANY = "*", ANIMATOR = "AnimationPlayer";
    private const int ZERO = 0, ONE = 1, FLASH = 5, TWO = 2;
    private const float SCALE = 1.8f, FOV = 42, LOOK = 4.5f, UP = 2.6f, Z = 20, FOLLOW = .18f;
    private readonly Node3D _root = new();
    private readonly Camera3D _camera = new() { Fov = FOV };
    private readonly Node3D _hero;
    private readonly AnimationPlayer? _animator;
    private readonly Node3D?[] _items;
    private readonly Course _course;
    private string? _collected;
    private string? _motion;
    private bool _first = true;

    public StageView(Node parent, Course course, Title title, string folder)
    {
        _course = course;
        var scene = StageModel.Load(Path.Combine(folder, title + StageReader.EXTENSION), course.FreeSide);
        var path = Path.Combine(folder, HERO);
        _hero = File.Exists(path) ? StageModel.Load(path, true) : _Ball();
        _hero.Scale = Vector3.One * SCALE;
        _animator = _hero.FindChildren(ANY, ANIMATOR, true, false).OfType<AnimationPlayer>().FirstOrDefault();
        _items = course.FreeSide ? _Tomb(scene, folder) : _Actors(scene);
        _camera.Environment = new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Colors.SkyBlue
        };
        _root.AddChild(scene);
        _root.AddChild(_camera);
        _root.AddChild(_hero);
        parent.AddChild(_root);
        _camera.MakeCurrent();
    }

    private static Node3D _Ball()
    {
        var root = new Node3D();
        var ball = new MeshInstance3D
        {
            Mesh = new SphereMesh(), Position = Vector3.Up / TWO,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.DodgerBlue }
        };
        root.AddChild(ball);
        return root;
    }

    private Node3D?[] _Actors(Node3D scene)
    {
        var nodes = scene.GetChildren().OfType<Node3D>().ToDictionary(child => child.Name.ToString());
        return _course.Objects.Select(marker =>
        {
            var node = nodes.GetValueOrDefault(marker.Name);
            if (node != null && marker.Kind == Item.Crystal)
                node.Position = _Point(marker.X) + Vector3.Up * marker.Height;

            return node;
        }).ToArray();
    }

    public void Close()
    {
        _root.Visible = false;
        _root.QueueFree();
    }

    public void Display(Run run, bool dash)
    {
        var point = _Point(run.X);
        if (_course.FreeSide)
            _Follow(run, point);
        else
            _Side(run, point);

        _hero.Visible = run.Guard / FLASH % TWO == ZERO;
        _first = false;
        _Animate(run, dash);
        _Collect(run);
    }

    private void _Side(Run run, Vector3 point)
    {
        _hero.Position = point + Vector3.Up * run.Height;
        _hero.Rotation = Vector3.Up * (run.FacingLeft ? Mathf.Pi / TWO : -Mathf.Pi / TWO);
        var target = point + new Vector3(LOOK, UP + run.Height / TWO, Z);
        const float CLOSE = 14, LIMIT = 2, MAX_LAG = 2;
        _camera.Near = CLOSE;
        var center = _first ? target : _camera.Position.Lerp(target, FOLLOW);
        center.X = Mathf.Clamp(center.X, target.X - MAX_LAG, target.X + MAX_LAG);
        center.Y = Mathf.Clamp(center.Y, target.Y - LIMIT, target.Y + LIMIT);
        _camera.Position = center;
    }

    private void _Collect(Run run)
    {
        if (_collected == run.Collected)
            return;

        _collected = run.Collected;
        Array.ForEach(Enumerable.Range(ZERO, _items.Length).ToArray(), index =>
        {
            if (_items[index] is { } node)
                node.Visible = !run.Taken(index);
        });
    }

    private Vector3 _Point(float x)
    {
        var p = _course.Position(x);
        return new(p.X, p.Y, p.Z);
    }

    private void _Animate(Run run, bool dash)
    {
        const double BLEND = .09;
        const string UP_KEY = "ui_up", DOWN_KEY = "ui_down";
        var clip = run switch
        {
            { Phase: Page.Outro or Page.Results } => StageModel.CLEAR,
            { Height: > ZERO } => StageModel.AIR,
            _ when _course.FreeSide && (Input.IsActionPressed(UP_KEY) || Input.IsActionPressed(DOWN_KEY)) => dash ? StageModel.DASH : StageModel.RUN,
            _ when !Input.IsActionPressed(Main.LEFT) && !Input.IsActionPressed(Main.RIGHT) => StageModel.IDLE,
            _ when dash => StageModel.DASH,
            _ => StageModel.RUN
        };
        if (_animator == null || _motion == clip || !_animator.HasAnimation(clip))
            return;

        _motion = clip;
        _animator.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.Linear;
        _animator.Play(clip, BLEND);
    }
}
