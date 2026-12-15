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
    private readonly bool _coast;
    private readonly bool _crystalHero;
    private CrystalMotion _crystalMotion = CrystalMotion.Rest;
    private Vector3 _center;
    private float _look = LOOK;
    private int _tick;
    private bool _stopped;
    private string? _collected;
    private string? _motion;
    private bool _first = true;

    public StageView(Node parent, Course course, Title title, string folder)
    {
        _course = course;
        _coast = title == Title.ShatteredCrystal;
        var scene = StageModel.Load(Path.Combine(folder, title + StageReader.EXTENSION), course.AllowsLateralMovement);
        if (_coast)
            _ClearLane(scene);

        const string CRYSTAL = "ShatteredCrystal.Hero.glb";
        var native = Path.Combine(folder, CRYSTAL);
        _crystalHero = _coast && File.Exists(native);
        _hero = _crystalHero ? StageModel.Load(native) : _Fallback(folder);
        _animator = _hero.FindChildren(ANY, ANIMATOR, true, false).OfType<AnimationPlayer>().FirstOrDefault();
        _items = course.AllowsLateralMovement ? _Tomb(scene, folder) : _Actors(scene);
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

    private static Node3D _Fallback(string folder)
    {
        var path = Path.Combine(folder, HERO);
        var hero = File.Exists(path) ? _LoadHero(path) : _Ball();
        hero.Scale = Vector3.One * SCALE;
        return hero;
    }

    private static Node3D _LoadHero(string path)
    {
        const string MESH = "MeshInstance3D", PATH = "res://HeroEyes.gdshader";
        const string LEFT = "Sonic/Sonic/0", RIGHT = "Sonic/Sonic/1";
        const string CENTER = "center_x";
        const float LEFT_CENTER = .55f, RIGHT_CENTER = .45f;
        var hero = StageModel.Load(path, true);
        var shader = GD.Load<Shader>(PATH);
        ShaderMaterial Eye(float center)
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter(CENTER, center);
            return material;
        }

        var left = Eye(LEFT_CENTER);
        var right = Eye(RIGHT_CENTER);
        var meshes = hero.FindChildren(ANY, MESH, true, false).OfType<MeshInstance3D>();
        Array.ForEach(meshes.ToArray(), mesh =>
        {
            var surfaces = Enumerable.Range(ZERO, mesh.Mesh.GetSurfaceCount());
            Array.ForEach(surfaces.Where(i => mesh.GetActiveMaterial(i)?.ResourceName is LEFT or RIGHT).ToArray(),
                i => mesh.SetSurfaceOverrideMaterial(i, mesh.GetActiveMaterial(i).ResourceName == LEFT ? left : right));
        });
        return hero;
    }

    private static void _ClearLane(Node3D scene)
    {
        const string POTS = "INST_JUClayPots", TREES = "INST_TreeCluster", PLANTS = "INST_BEPlant";
        const float BACKDROP = -1.5f, FRONT = 7.5f;
        Array.ForEach(scene.GetChildren().OfType<MeshInstance3D>().ToArray(), node =>
        {
            var name = node.Name.ToString();
            if (node.Position.Z is < ZERO or > FRONT ||
                !(name.StartsWith(POTS, StringComparison.Ordinal) || name.StartsWith(TREES, StringComparison.Ordinal) ||
                    name.StartsWith(PLANTS, StringComparison.Ordinal)))
                return;

            var bounds = node.Transform * node.GetAabb();
            node.Position += Vector3.Forward * (bounds.End.Z - BACKDROP);
        });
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
        if (_course.AllowsLateralMovement)
            _Follow(run, _Point(run.X));
        else
            _Side(run);

        _hero.Visible = run.Guard / FLASH % TWO == ZERO;
        _first = false;
        _Animate(run, dash);
        _Collect(run);
    }

    private void _Side(Run run)
    {
        var feet = _course.Feet(run);
        if (_coast && run.Ticks != _tick)
        {
            _stopped = _hero.Position.X == feet.X;
            _tick = run.Ticks;
        }

        _hero.Position = new(feet.X, feet.Y, feet.Z);
        const float SIDE_YAW = Mathf.Pi / 2f, FALLBACK_TURN = .24f, NO_TURN = 0;
        var profile = _crystalHero ? -SIDE_YAW : SIDE_YAW + (_coast ? FALLBACK_TURN : NO_TURN);
        _hero.Rotation = Vector3.Up * (run.FacingLeft ? profile : -profile);
        var lift = _coast ? Math.Min(run.Height / TWO, UP) : run.Height / TWO;
        var ahead = _coast && run.FacingLeft ? -LOOK : LOOK;
        _look = _first ? ahead : Mathf.Lerp(_look, ahead, FOLLOW);
        var target = _hero.Position + new Vector3(_look, UP - lift, Z);
        const float CLOSE = 14, LIMIT = 2, MAX_LAG = 2;
        _camera.Near = CLOSE;
        var center = _first ? target : _center.Lerp(target, FOLLOW);
        center.X = Mathf.Clamp(center.X, target.X - MAX_LAG, target.X + MAX_LAG);
        center.Y = Mathf.Clamp(center.Y, target.Y - LIMIT, target.Y + LIMIT);
        _center = center;
        if (!_coast)
        {
            _camera.Position = center;
            return;
        }

        _camera.Position = _hero.Position + new Vector3(ZERO, UP / TWO, Z);
        var offset = (_center - _camera.Position) * (CLOSE / Z);
        var size = TWO * CLOSE * Mathf.Tan(Mathf.DegToRad(FOV) / TWO);
        _camera.SetFrustum(size, new(offset.X, offset.Y), CLOSE, _camera.Far);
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
        if (_crystalHero)
        {
            const float NEUTRAL_AXIS = 0;
            const int BOOST_EXPIRED = 0;
            var moving = !_stopped && Input.GetAxis(Main.LEFT, Main.RIGHT) != NEUTRAL_AXIS;
            _crystalMotion = _crystalMotion.Next(run, moving, dash || run.Boost > BOOST_EXPIRED, _animator?.IsPlaying() == true);
            _Play(_crystalMotion.Clip, _crystalMotion.Loop);
            return;
        }

        const string UP_KEY = "ui_up", DOWN_KEY = "ui_down";
        var clip = run switch
        {
            { Phase: Page.Outro or Page.Results } => StageModel.CLEAR,
            { Height: > ZERO } => StageModel.AIR,
            _ when _stopped => StageModel.IDLE,
            _ when _course.AllowsLateralMovement && (Input.IsActionPressed(UP_KEY) || Input.IsActionPressed(DOWN_KEY)) => dash ? StageModel.DASH : StageModel.RUN,
            _ when !Input.IsActionPressed(Main.LEFT) && !Input.IsActionPressed(Main.RIGHT) => StageModel.IDLE,
            _ when dash => StageModel.DASH,
            _ => StageModel.RUN
        };
        _Play(clip, true);
    }

    private void _Play(string clip, bool loop)
    {
        const double BLEND = .09;
        if (_animator == null || _motion == clip || !_animator.HasAnimation(clip))
            return;

        _motion = clip;
        _animator.GetAnimation(clip).LoopMode = loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
        _animator.Play(clip, BLEND);
    }
}
