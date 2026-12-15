using Boom.Core;
using Godot;

namespace Boom;

internal sealed partial class StageView
{
    private const float SCENE_PITCH = Mathf.Pi / 2f, SUN_ANGLE = Mathf.Pi / 3f, SUN_ROLL = 0;
    private const float TANGENT_SAMPLE_DISTANCE = 2, HORIZONTAL_Y = 0, LEFT_U = 0, RIGHT_U = 1;
    private const float BACK = 7.2f, HIGH = 3.8f, LEAD = 5, AIM = 1.15f, EPSILON = .002f, HALF = .5f;
    private const float INNER = .42f, OUTER = .57f, TIP = .12f, BASE = .16f, POST_HEIGHT = 3.5f;
    private readonly TorusMesh _ring = new() { InnerRadius = INNER, OuterRadius = OUTER };
    private Node3D? _guardian;
    private readonly CylinderMesh _post = new() { TopRadius = TIP, BottomRadius = BASE, Height = POST_HEIGHT };

    private Node3D?[] _Tomb(Node3D scene, string folder)
    {
        const float SUN = .58f, NEAR = .15f, FAR = 420;
        scene.Rotation = Vector3.Left * SCENE_PITCH;
        _camera.Near = NEAR;
        _camera.Far = FAR;
        var light = new DirectionalLight3D { LightEnergy = SUN };
        light.Rotation = new(-SUN_ANGLE, SUN_ANGLE, SUN_ROLL);
        _root.AddChild(light);
        _ring.Material = _Lit(Colors.Gold);
        const string GUARDIAN = "Guardian.glb";
        _guardian = StageModel.Load(Path.Combine(folder, GUARDIAN), true);
        _guardian.Visible = false;
        _root.AddChild(_guardian);
        _Surfaces(scene);
        _post.Material = _Lit(Colors.Turquoise);
        _Guide();
        return _course.Objects.Select(_Marker).ToArray();
    }

    private static void _Surfaces(Node3D scene)
    {
        const string PATH = "res://TombSurface.gdshader", MAP = "diffuse", TINT = "tint", CUT = "threshold";
        var shader = GD.Load<Shader>(PATH);
        const string MODEL = "MeshInstance3D";
        var nodes = scene.FindChildren(ANY, MODEL, true, false).OfType<MeshInstance3D>().ToArray();
        var replacements = new Dictionary<Material, ShaderMaterial>();
        Array.ForEach(nodes, node =>
        {
            var mesh = node.Mesh;
            Array.ForEach(Enumerable.Range(0, mesh.GetSurfaceCount()).ToArray(), i =>
            {
                if (node.GetActiveMaterial(i) is not BaseMaterial3D original)
                    return;

                if (replacements.TryGetValue(original, out var existing))
                {
                    node.SetSurfaceOverrideMaterial(i, existing);
                    return;
                }

                var surface = new ShaderMaterial { Shader = shader };
                replacements.Add(original, surface);
                surface.SetShaderParameter(MAP, original.AlbedoTexture);
                surface.SetShaderParameter(TINT, original.AlbedoColor);
                if (original.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor)
                    surface.SetShaderParameter(CUT, original.AlphaScissorThreshold);

                node.SetSurfaceOverrideMaterial(i, surface);
            });
        });
    }

    private static StandardMaterial3D _Lit(Color color) => new()
    {
        AlbedoColor = color, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = HALF
    };

    private Vector3 _Forward(float distance)
    {
        var vector = _Point(distance + TANGENT_SAMPLE_DISTANCE) - _Point(distance - TANGENT_SAMPLE_DISTANCE);
        vector.Y = HORIZONTAL_Y;
        return vector.LengthSquared() < EPSILON ? Vector3.Forward : vector.Normalized();
    }

    private Node3D? _Marker(Marker marker)
    {
        const float EDGE = 3, POST = 1.75f;
        var forward = _Forward(marker.X);
        var right = forward.Cross(Vector3.Up);
        var point = _Point(marker.X) + right * marker.Lane;
        if (marker.Kind == Item.Enemy)
            return _Guard(point, forward);

        var node = new MeshInstance3D();
        switch (marker.Kind)
        {
            case Item.Ring:
                node.Mesh = _ring;
                node.Position = point + Vector3.Up * marker.Height;
                node.Quaternion = new Quaternion(Vector3.Up, forward);
                break;
            case Item.Post:
                node.Mesh = _post;
                node.Position = point + right * EDGE + Vector3.Up * POST;
                break;
            default:
                node.Free();
                return null;
        }

        _root.AddChild(node);
        return node;
    }

    private Node3D _Guard(Vector3 point, Vector3 direction)
    {
        var guard = (Node3D)_guardian!.Duplicate();
        guard.Position = point;
        guard.Quaternion = new Quaternion(Vector3.Forward, -direction);
        guard.Visible = true;
        _root.AddChild(guard);
        var player = guard.FindChildren(ANY, ANIMATOR, true, false).OfType<AnimationPlayer>().FirstOrDefault();
        if (player == null || !player.HasAnimation(StageModel.GUARD))
            return guard;

        player.GetAnimation(StageModel.GUARD).LoopMode = Animation.LoopModeEnum.Linear;
        player.Play(StageModel.GUARD);
        return guard;
    }

    private void _Guide()
    {
        const float LIFT = .08f, OFFSET = 2.55f, STRIPE = .09f;
        var mesh = new ImmediateMesh();
        Array.ForEach(new[] { -OFFSET, OFFSET }, side =>
        {
            mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, _Lit(Colors.Aqua));
            Array.ForEach(Enumerable.Range(0, (int)_course.Length + 1).ToArray(), index =>
            {
                var right = _Forward(index).Cross(Vector3.Up);
                var point = _Point(index) + Vector3.Up * LIFT + right * side;
                mesh.SurfaceAddVertex(point);
                mesh.SurfaceAddVertex(point + right * STRIPE);
            });
            mesh.SurfaceEnd();
        });
        const string SHADER = "res://Causeway.gdshader";
        const float WIDTH = 3.3f, DROP = .035f;
        var start = (int)_course.Objects.Single(m => m.Kind == Item.Encounter).Resume;
        mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, new ShaderMaterial { Shader = GD.Load<Shader>(SHADER) });
        Array.ForEach(Enumerable.Range(start, (int)_course.Length - start + 1).ToArray(), i =>
        {
            var side = _Forward(i).Cross(Vector3.Up) * WIDTH;
            var point = _Point(i) - Vector3.Up * DROP;
            mesh.SurfaceSetUV(new Vector2(LEFT_U, i));
            mesh.SurfaceAddVertex(point - side);
            mesh.SurfaceSetUV(new Vector2(RIGHT_U, i));
            mesh.SurfaceAddVertex(point + side);
        });
        mesh.SurfaceEnd();
        _root.AddChild(new MeshInstance3D { Mesh = mesh });
    }

    private void _Follow(Run run, Vector3 point)
    {
        const float REBASE = 4, LAG = .42f;
        var direction = _Forward(run.X);
        var offset = direction.Cross(Vector3.Up) * run.Lane;
        _hero.Position = point + offset + Vector3.Up * run.Height;
        _hero.Quaternion = new Quaternion(Vector3.Forward, run.FacingLeft ? -direction : direction);

        var camera = point - direction * BACK + offset * HALF;
        camera.Y = point.Y + HIGH + run.Height * HALF;
        var reset = _first || camera.DistanceTo(_camera.Position) > REBASE;
        var smoothed = reset ? camera : _camera.Position.Lerp(camera, LAG);
        smoothed.Y = camera.Y;
        _camera.Position = smoothed;
        var target = point + direction * LEAD + offset * HALF + Vector3.Up * (AIM + run.Height * HALF);
        _camera.LookAt(target, Vector3.Up);
    }
}
