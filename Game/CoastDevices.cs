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
    private readonly List<Node3D> _rotors = [];

    public CoastDevices(Node3D scene)
    {
        var flat = scene.GetChildren().OfType<MeshInstance3D>().Where(node =>
            Math.Abs(node.Position.Z) < LANE_DEPTH && node.Mesh != null && node.GetAabb().Size.Y <= FLAT_TOLERANCE);
        Array.ForEach(flat.ToArray(), _Place);
    }

    public void Display(int ticks, float fraction)
    {
        const int TICKS_PER_TURN = 75;
        var angle = (ticks % TICKS_PER_TURN + fraction) * (Mathf.Tau / TICKS_PER_TURN);
        _rotors.ForEach(rotor => rotor.Rotation = Vector3.Back * angle);
    }

    private void _Place(MeshInstance3D node)
    {
        var name = node.Name.ToString();
        if (name.StartsWith(ANCHOR, StringComparison.Ordinal))
            _Anchor(node);
        else if (name.StartsWith(FAN, StringComparison.Ordinal))
            _Fan(node);
    }

    private void _Anchor(MeshInstance3D node)
    {
        const float CLAMP_RADIUS = .57f, RIVET_DEPTH = .16f;
        node.Mesh = null;
        _Part(node, _hoop, Vector3.Zero, Vector3.Right * FACE_CAMERA);
        _Part(node, _liner, Vector3.Zero, Vector3.Right * FACE_CAMERA);
        _Spokes(node, _clamp, CLAMP_COUNT, CLAMP_RADIUS, Vector3.Zero);
        _Spokes(node, _rivet, CLAMP_COUNT, CLAMP_RADIUS, Vector3.Zero, RIVET_DEPTH);
    }

    private void _Fan(MeshInstance3D node)
    {
        const float BLADE_RADIUS = .42f, RAKE = .28f, PITCH = .4f, FOOT_HEIGHT = .12f;
        node.Mesh = null;
        var center = Vector3.Up * FAN_CENTER;
        _Part(node, _pedestal, Vector3.Up * FOOT_HEIGHT, Vector3.Zero);
        _Part(node, _housing, center, Vector3.Right * FACE_CAMERA);
        _Part(node, _hub, center, Vector3.Zero);
        var rotor = new Node3D { Position = center };
        node.AddChild(rotor);
        _Spokes(rotor, _blade, BLADE_COUNT, BLADE_RADIUS, Vector3.Up * PITCH + Vector3.Back * RAKE);
        _rotors.Add(rotor);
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

    private static void _Part(Node3D parent, Mesh mesh, Vector3 position, Vector3 rotation) =>
        parent.AddChild(new MeshInstance3D { Mesh = mesh, Position = position, Rotation = rotation });
}
