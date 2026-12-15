using Boom.Core;
using Godot;

namespace Boom;

internal sealed partial class StageView
{
    private const string HERO = "Hero.glb", ANY = "*", ANIMATOR = "AnimationPlayer";
    private const int INVINCIBILITY_FLASH_INTERVAL = 5, FLASH_PHASES = 2;
    private const float BALL_CENTER_HEIGHT = .5f, NEAR_PLANE = 14, FRUSTUM_DIAMETER_FACTOR = 2;
    private const float SCALE = 1.8f, FOV = 42, LOOK = 4.5f, UP = 2.6f, Z = 20, FOLLOW = .18f;
    private readonly Node3D _root = new();
    private readonly Camera3D _camera = new() { Fov = FOV };
    private readonly Node3D _hero;
    private readonly AnimationPlayer? _animator;
    private readonly Node3D?[] _items;
    private readonly Course _course;
    private readonly bool _isShatteredCrystal;
    private readonly bool _usesCrystalRig;
    private readonly CoastDevices? _devices;
    private CrystalMotion _crystalMotion = CrystalMotion.Rest;
    private Vector3 _center;
    private CoastCamera _previousCamera, _currentCamera;
    private bool _stopped;
    private string? _collected;
    private string? _motion;
    private bool _first = true;

    public StageView(Node parent, Course course, Title title, string folder)
    {
        _course = course;
        _isShatteredCrystal = title == Title.ShatteredCrystal;
        var scene = StageModel.Load(Path.Combine(folder, title + StageReader.EXTENSION), course.AllowsLateralMovement);
        if (_isShatteredCrystal)
        {
            _ClearLane(scene);
            _devices = new CoastDevices(scene, folder);
        }

        const string CRYSTAL = "ShatteredCrystal.Hero.glb";
        var native = Path.Combine(folder, CRYSTAL);
        _usesCrystalRig = _isShatteredCrystal && File.Exists(native);
        _hero = _usesCrystalRig ? StageModel.Load(native) : _Fallback(folder);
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
            var surfaces = Enumerable.Range(0, mesh.Mesh.GetSurfaceCount());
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
            if (node.Position.Z is < 0 or > FRONT ||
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
            Mesh = new SphereMesh(), Position = Vector3.Up * BALL_CENTER_HEIGHT,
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

        _hero.Visible = run.Guard / INVINCIBILITY_FLASH_INTERVAL % FLASH_PHASES == 0;
        _first = false;
        _Animate(run, dash);
        _Collect(run);
    }

    public void AdvanceCamera(Run run)
    {
        if (!_isShatteredCrystal)
            return;

        var feet = _course.Feet(run);
        if (_first || run.FootY == null)
        {
            _previousCamera = _currentCamera = CoastCamera.Start(feet, run.FacingLeft);
            _stopped = true;
            return;
        }

        _previousCamera = _currentCamera;
        _stopped = _previousCamera.Feet.X == feet.X;
        _currentCamera = _previousCamera.Step(feet, run.Height > 0, run.FacingLeft);
    }

    private void _Side(Run run)
    {
        const float SIDE_YAW = Mathf.Pi / 2f, FALLBACK_TURN = .24f, NO_TURN = 0;
        var profile = _usesCrystalRig ? -SIDE_YAW : SIDE_YAW + (_isShatteredCrystal ? FALLBACK_TURN : NO_TURN);
        _hero.Rotation = Vector3.Up * (run.FacingLeft ? profile : -profile);
        if (_isShatteredCrystal)
        {
            const float PAUSED_FRACTION = 0;
            var fraction = run.Phase == Page.Playing ? (float)Engine.GetPhysicsInterpolationFraction() : PAUSED_FRACTION;
            _devices?.Display(run.Ticks, fraction);
            var frame = run.Phase == Page.Playing
                ? _previousCamera.Interpolate(_currentCamera, fraction)
                : _currentCamera;
            _CoastView(frame);
            return;
        }

        var feet = _course.Feet(run);
        _hero.Position = new(feet.X, feet.Y, feet.Z);
        var target = _hero.Position + new Vector3(LOOK, UP - run.Height * HALF, Z);
        const float MAX_VERTICAL_LAG = 2, MAX_HORIZONTAL_LAG = 2;
        _camera.Near = NEAR_PLANE;
        var center = _first ? target : _center.Lerp(target, FOLLOW);
        center.X = Mathf.Clamp(center.X, target.X - MAX_HORIZONTAL_LAG, target.X + MAX_HORIZONTAL_LAG);
        center.Y = Mathf.Clamp(center.Y, target.Y - MAX_VERTICAL_LAG, target.Y + MAX_VERTICAL_LAG);
        _center = center;
        _camera.Position = center;
    }

    private void _CoastView(CoastCamera frame)
    {
        _hero.Position = new(frame.Feet.X, frame.Feet.Y, frame.Feet.Z);
        _camera.Position = new(frame.Anchor.X, frame.Anchor.Y + UP * HALF, frame.Anchor.Z + Z);
        var offset = new Vector2(frame.LookAhead, UP * HALF) * (NEAR_PLANE / Z);
        var size = FRUSTUM_DIAMETER_FACTOR * NEAR_PLANE * Mathf.Tan(Mathf.DegToRad(FOV) * HALF);
        _camera.SetFrustum(size, offset, NEAR_PLANE, _camera.Far);
    }

    private void _Collect(Run run)
    {
        if (_collected == run.Collected)
            return;

        _collected = run.Collected;
        Array.ForEach(Enumerable.Range(0, _items.Length).ToArray(), index =>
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
        if (_usesCrystalRig)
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
            { Height: > 0 } => StageModel.AIR,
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
