using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Pipeline;

public sealed class CrystalGlb
{
    private const int ZERO = 0, ONE = 1, TWO = 2, FOUR = 4, FLOAT = 5126, SHORT = 5123, BYTE = 5121;
    private const string SCALAR = "SCALAR", UV = "VEC2", VECTOR = "VEC3", QUAD = "VEC4", MATRIX = "MAT4";
    private readonly MemoryStream _binary = new();
    private readonly List<object> _views = [];
    private readonly List<object> _fields = [];

    public static byte[] Encode(CrystalRig rig, byte[][] images)
    {
        var encoder = new CrystalGlb();
        using var stream = encoder._binary;
        return encoder._Write(rig, images);
    }

    private byte[] _Write(CrystalRig rig, byte[][] maps)
    {
        const string VERSION = "2.0", PNG = "image/png", NAME = "CrystalHero";
        var joints = Enumerable.Range(ZERO, rig.Bones.Length).ToArray();
        var nodes = joints.Select(i => _Joint(rig.Bones, i)).ToList();
        nodes.Add(new { name = NAME, mesh = ZERO, skin = ZERO });
        var inverse = Array.ConvertAll(rig.Bones, b => _Inverse(b.Bind));
        var matrices = _Field(inverse, MATRIX, FLOAT);
        var primitives = Array.ConvertAll(rig.Parts, _Primitive);
        var images = Array.ConvertAll(maps, png => new { mimeType = PNG, bufferView = _View(png) });
        var textures = Enumerable.Range(ZERO, maps.Length).Select(source => new { source }).ToArray();
        var materials = textures.Select(t => new
        {
            doubleSided = true,
            pbrMetallicRoughness = new { baseColorTexture = new { index = t.source }, metallicFactor = ZERO }
        });
        var animations = Array.ConvertAll(rig.Clips, _Animation);
        var document = new
        {
            asset = new { version = VERSION }, scene = ZERO,
            scenes = new[] { new { nodes = new[] { ZERO, joints.Length } } }, nodes,
            skins = new[] { new { skeleton = ZERO, joints, inverseBindMatrices = matrices } },
            meshes = new[] { new { primitives } }, images, textures, materials, animations,
            accessors = _fields, bufferViews = _views, buffers = new[] { new { byteLength = _binary.Length } }
        };
        var options = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
        return _Pack(JsonSerializer.SerializeToUtf8Bytes(document, options));
    }

    private static Matrix4x4 _Inverse(Matrix4x4 matrix) => Matrix4x4.Invert(matrix, out var inverse)
        ? inverse : throw new InvalidDataException("Singular bind matrix.");

    private static object _Joint(CrystalBone[] bones, int index)
    {
        var joint = bones[index];
        var local = joint.Parent < ZERO ? joint.Bind : joint.Bind * _Inverse(bones[joint.Parent].Bind);
        var q = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(local));
        var children = Enumerable.Range(ZERO, bones.Length).Where(i => bones[i].Parent == index).ToArray();
        return new
        {
            name = joint.Name, translation = _Components(local.Translation), rotation = new[] { q.X, q.Y, q.Z, q.W },
            children = children.Length == ZERO ? null : children
        };
    }

    private static float[] _Components(Vector3 v) => [v.X, v.Y, v.Z];

    private object _Primitive(CrystalPart part)
    {
        var positions = Array.ConvertAll(part.Vertices, v => v.Position);
        var min = _Components(positions.Aggregate(Vector3.Min));
        var max = _Components(positions.Aggregate(Vector3.Max));
        var joints = part.Vertices.SelectMany(v => v.Joints).ToArray();
        var attributes = new
        {
            POSITION = _Field(positions, VECTOR, FLOAT, min, max),
            NORMAL = _Field(Array.ConvertAll(part.Vertices, v => v.Normal), VECTOR, FLOAT),
            TEXCOORD_0 = _Field(Array.ConvertAll(part.Vertices, v => v.Uv), UV, FLOAT),
            JOINTS_0 = _Field(joints, QUAD, BYTE, elements: FOUR),
            WEIGHTS_0 = _Field(Array.ConvertAll(part.Vertices, v => v.Weights), QUAD, FLOAT)
        };
        return new { attributes, indices = _Field(part.Indices, SCALAR, SHORT), material = part.Material };
    }

    private object _Animation(CrystalClip clip)
    {
        const string POSITION = "translation", ROTATION = "rotation";
        var samplers = new List<object>();
        var channels = new List<object>();
        Array.ForEach(clip.Tracks, track =>
        {
            var translations = Array.ConvertAll(track.Positions, p => p.Position);
            var rotations = Array.ConvertAll(track.Rotations, q => q.Rotation);
            Channel(track.Joint, POSITION, Array.ConvertAll(track.Positions, p => p.Time), _Field(translations, VECTOR, FLOAT));
            Channel(track.Joint, ROTATION, Array.ConvertAll(track.Rotations, q => q.Time), _Field(rotations, QUAD, FLOAT));
        });
        return new { name = clip.Name, samplers, channels };

        void Channel(int node, string path, float[] times, int output)
        {
            var input = _Field(times, SCALAR, FLOAT, [times.First()], [times.Last()]);
            channels.Add(new { sampler = samplers.Count, target = new { node, path } });
            samplers.Add(new { input, output });
        }
    }

    private int _Field<T>(T[] values, string type, int componentType, float[]? min = null, float[]? max = null, int elements = ONE)
        where T : unmanaged
    {
        var bufferView = _View(MemoryMarshal.AsBytes(values.AsSpan()));
        _fields.Add(new { bufferView, componentType, count = values.Length / elements, type, min, max });
        return _fields.Count - ONE;
    }

    private int _View(ReadOnlySpan<byte> bytes)
    {
        _views.Add(new { buffer = ZERO, byteOffset = _binary.Position, byteLength = bytes.Length });
        _binary.Write(bytes);
        _binary.Write(new byte[_Padding(bytes.Length)]);
        return _views.Count - ONE;
    }

    private static int _Padding(int bytes) => (FOUR - bytes % FOUR) % FOUR;

    private byte[] _Pack(byte[] json)
    {
        const int GLB = 0x46546c67, JSON = 0x4e4f534a, BIN = 0x004e4942, HEADERS = 28;
        const byte SPACE = 32;
        using var result = new MemoryStream();
        using var writer = new BinaryWriter(result);
        var padding = _Padding(json.Length);
        writer.Write(GLB);
        writer.Write(TWO);
        writer.Write(checked(HEADERS + json.Length + padding + (int)_binary.Length));
        writer.Write(json.Length + padding);
        writer.Write(JSON);
        writer.Write(json);
        writer.Write(Enumerable.Repeat(SPACE, padding).ToArray());
        writer.Write((int)_binary.Length);
        writer.Write(BIN);
        _binary.WriteTo(result);
        return result.ToArray();
    }
}
