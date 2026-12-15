using Boom.Core;
using Godot;

namespace Boom;

internal sealed class CoastDevices
{
    private const string ANCHOR = "INST_BungeeAnchor", FAN = "INST_TailsFan";
    private const float LANE_DEPTH = 2, FLAT_TOLERANCE = .01f, FACE_CAMERA = Mathf.Pi / 2f;
    private const float ANCHOR_INNER = .42f, ANCHOR_OUTER = .72f, LINER_INNER = .34f, LINER_OUTER = .44f;
    private const float FAN_INNER = .76f, FAN_OUTER = .96f, FAN_CENTER = .9f, HUB_RADIUS = .19f;
    private const int BLADE_COUNT = 5, CLAMP_COUNT = 3, RIM_SEGMENTS = 32, TUBE_SEGMENTS = 10;
    private static readonly Color STEEL = new("233855"), BRASS = new("ffad29"), LIGHT = new("65f5ff");
    private static readonly Vector3 CLAMP_SIZE = new(.22f, .35f, .34f);
    private static readonly Vector3 PEDESTAL_SIZE = new(1.65f, .24f, .65f);
    private static readonly Vector3 BLADE_SIZE = new(.24f, .62f, .1f);
    private readonly TorusMesh _hoop = _Rim(ANCHOR_INNER, ANCHOR_OUTER, BRASS);
    private readonly TorusMesh _liner = _Rim(LINER_INNER, LINER_OUTER, LIGHT);
    private readonly TorusMesh _housing = _Rim(FAN_INNER, FAN_OUTER, STEEL);
    private readonly BoxMesh _clamp = new() { Size = CLAMP_SIZE, Material = _Finish(STEEL) };
    private readonly BoxMesh _pedestal = new() { Size = PEDESTAL_SIZE, Material = _Finish(BRASS) };
    private readonly BoxMesh _blade = new() { Size = BLADE_SIZE, Material = _Finish(LIGHT) };
    private readonly SphereMesh _hub = new() { Radius = HUB_RADIUS, Height = HUB_RADIUS + HUB_RADIUS, Material = _Finish(BRASS) };
    private const float RIVET_RADIUS = .068f, RIVET_DIAMETER = RIVET_RADIUS + RIVET_RADIUS;
    private readonly SphereMesh _rivet = new() { Radius = RIVET_RADIUS, Height = RIVET_DIAMETER, Material = _Finish(LIGHT) };
    private readonly List<(Node3D Node, Quaternion BaseRotation)> _rotors = [];
    private readonly List<(Node3D Node, Vector3 BaseScale)> _pulses = [];

    public CoastDevices(Node3D scene, string folder)
    {
        var flat = scene.GetChildren().OfType<MeshInstance3D>().Where(node =>
            Math.Abs(node.Position.Z) < LANE_DEPTH && node.Mesh != null && node.GetAabb().Size.Y <= FLAT_TOLERANCE).ToArray();
        _Place(flat, ANCHOR, Path.Combine(folder, DeviceMotion.DIRECTORY, DeviceMotion.ANCHOR), _Anchor, _Pulse);
        _Place(flat, FAN, Path.Combine(folder, DeviceMotion.DIRECTORY, DeviceMotion.FAN), _Fan, _Spin);
    }

    public void Display(int ticks, float fraction)
    {
        var pose = DeviceMotion.Sample(ticks, fraction);
        var spin = new Quaternion(Vector3.Back, pose.Rotation);
        _rotors.ForEach(rotor => rotor.Node.Quaternion = rotor.BaseRotation * spin);
        _pulses.ForEach(pulse => pulse.Node.Scale = pulse.BaseScale * pose.Pulse);
    }

    private void _Pulse(Node3D node) => _pulses.Add((node, node.Scale));
    private void _Spin(Node3D node) => _rotors.Add((node, node.Quaternion));

    private static void _Place(MeshInstance3D[] nodes, string prefix, string path,
        Action<MeshInstance3D> fallback, Action<Node3D> animate)
    {
        var instances = nodes.Where(node => node.Name.ToString().StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        if (instances.Length == 0)
            return;

        var template = _Template(path);
        try
        {
            Array.ForEach(instances, node =>
            {
                node.Mesh = null;
                if (template == null)
                {
                    fallback(node);
                    return;
                }

                var model = (Node3D)template.Duplicate();
                node.AddChild(model);
                animate(_Pivot(model)!);
            });
        }
        finally
        {
            template?.Free();
        }
    }

    private static Node3D? _Pivot(Node3D model) => model.Name == DeviceMotion.PIVOT
        ? model : model.FindChild(DeviceMotion.PIVOT, true, false) as Node3D;

    private static Node3D? _Template(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            var model = StageModel.Load(path);
            if (_Pivot(model) != null)
                return model;

            model.Free();
            const string MISSING_PIVOT = "Device pivot missing in {0}.";
            GD.PushWarning(string.Format(MISSING_PIVOT, path));
        }
        catch (InvalidDataException error)
        {
            GD.PushWarning(error.Message);
        }

        return null;
    }

    private void _Anchor(MeshInstance3D node)
    {
        const float CLAMP_RADIUS = .57f, RIVET_DEPTH = .16f;
        _Part(node, _hoop, Vector3.Zero, Vector3.Right * FACE_CAMERA);
        _Pulse(_Part(node, _liner, Vector3.Zero, Vector3.Right * FACE_CAMERA));
        _Spokes(node, _clamp, CLAMP_COUNT, CLAMP_RADIUS, Vector3.Zero);
        _Spokes(node, _rivet, CLAMP_COUNT, CLAMP_RADIUS, Vector3.Zero, RIVET_DEPTH);
    }

    private void _Fan(MeshInstance3D node)
    {
        const float BLADE_RADIUS = .42f, RAKE = .28f, PITCH = .4f, FOOT_HEIGHT = .12f;
        var center = Vector3.Up * FAN_CENTER;
        _Part(node, _pedestal, Vector3.Up * FOOT_HEIGHT, Vector3.Zero);
        _Part(node, _housing, center, Vector3.Right * FACE_CAMERA);
        _Part(node, _hub, center, Vector3.Zero);
        var rotor = new Node3D { Position = center };
        node.AddChild(rotor);
        _Spokes(rotor, _blade, BLADE_COUNT, BLADE_RADIUS, Vector3.Up * PITCH + Vector3.Back * RAKE);
        _Spin(rotor);
    }

    private static void _Spokes(Node3D parent, Mesh mesh, int count, float radius, Vector3 tilt, float depth = 0)
    {
        Array.ForEach(Enumerable.Range(0, count).ToArray(), index =>
        {
            var angle = Mathf.Tau * index / count;
            var point = Vector3.Up.Rotated(Vector3.Back, angle) * radius;
            var basis = new Basis(Vector3.Back, angle) * Basis.FromEuler(tilt);
            parent.AddChild(new MeshInstance3D { Mesh = mesh, Position = point + Vector3.Back * depth, Basis = basis });
        });
    }

    private static TorusMesh _Rim(float inner, float outer, Color color) =>
        new() { InnerRadius = inner, OuterRadius = outer, Rings = RIM_SEGMENTS, RingSegments = TUBE_SEGMENTS, Material = _Finish(color) };

    private static ShaderMaterial _Finish(Color color)
    {
        const string SHADER = "res://DeviceFinish.gdshader", PAINT = "paint";
        var finish = new ShaderMaterial { Shader = GD.Load<Shader>(SHADER) };
        finish.SetShaderParameter(PAINT, color);
        return finish;
    }

    private static MeshInstance3D _Part(Node3D parent, Mesh mesh, Vector3 position, Vector3 rotation)
    {
        var part = new MeshInstance3D { Mesh = mesh, Position = position, Rotation = rotation };
        parent.AddChild(part);
        return part;
    }
}
