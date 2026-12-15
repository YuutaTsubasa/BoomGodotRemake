using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Pipeline;

public sealed class CrystalGlb
{
    private const int FLOAT = 5126, UNSIGNED_SHORT = 5123, UNSIGNED_BYTE = 5121;
    private const int CHUNK_ALIGNMENT = 4, SINGLE_VALUE_PER_ELEMENT = 1;
    private const string SCALAR = "SCALAR", VEC2 = "VEC2", VEC3 = "VEC3", VEC4 = "VEC4", MAT4 = "MAT4";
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
        const int SCENE_INDEX = 0, MESH_INDEX = 0, SKIN_INDEX = 0, FIRST_TEXTURE_INDEX = 0;
        const int NON_METALLIC = 0;
        var joints = Enumerable.Range(CrystalBone.ROOT_INDEX, rig.Bones.Length).ToArray();
        var nodes = joints.Select(i => _Joint(rig.Bones, i)).ToList();
        nodes.Add(new { name = NAME, mesh = MESH_INDEX, skin = SKIN_INDEX });
        var inverse = Array.ConvertAll(rig.Bones, b => _Inverse(b.Bind));
        var matrices = _Field(inverse, MAT4, FLOAT);
        var primitives = Array.ConvertAll(rig.Parts, _Primitive);
        var images = Array.ConvertAll(maps, png => new { mimeType = PNG, bufferView = _View(png) });
        var textures = Enumerable.Range(FIRST_TEXTURE_INDEX, maps.Length).Select(source => new { source }).ToArray();
        var materials = textures.Select(t => new
        {
            doubleSided = true,
            pbrMetallicRoughness = new { baseColorTexture = new { index = t.source }, metallicFactor = NON_METALLIC }
        });
        var animations = Array.ConvertAll(rig.Clips, _Animation);
        var document = new
        {
            asset = new { version = VERSION }, scene = SCENE_INDEX,
            scenes = new[] { new { nodes = new[] { CrystalBone.ROOT_INDEX, joints.Length } } }, nodes,
            skins = new[] { new { skeleton = CrystalBone.ROOT_INDEX, joints, inverseBindMatrices = matrices } },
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
        var local = int.IsNegative(joint.Parent) ? joint.Bind : joint.Bind * _Inverse(bones[joint.Parent].Bind);
        var q = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(local));
        var children = Enumerable.Range(CrystalBone.ROOT_INDEX, bones.Length).Where(i => bones[i].Parent == index).ToArray();
        return new
        {
            name = joint.Name, translation = _Components(local.Translation), rotation = new[] { q.X, q.Y, q.Z, q.W },
            children = children is [] ? null : children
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
            POSITION = _Field(positions, VEC3, FLOAT, min, max),
            NORMAL = _Field(Array.ConvertAll(part.Vertices, v => v.Normal), VEC3, FLOAT),
            TEXCOORD_0 = _Field(Array.ConvertAll(part.Vertices, v => v.Uv), VEC2, FLOAT),
            JOINTS_0 = _Field(joints, VEC4, UNSIGNED_BYTE, valuesPerElement: CrystalVertex.INFLUENCES_PER_VERTEX),
            WEIGHTS_0 = _Field(Array.ConvertAll(part.Vertices, v => v.Weights), VEC4, FLOAT)
        };
        return new { attributes, indices = _Field(part.Indices, SCALAR, UNSIGNED_SHORT), material = part.Material };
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
            Channel(track.Joint, POSITION, Array.ConvertAll(track.Positions, p => p.Time), _Field(translations, VEC3, FLOAT));
            Channel(track.Joint, ROTATION, Array.ConvertAll(track.Rotations, q => q.Time), _Field(rotations, VEC4, FLOAT));
        });
        return new { name = clip.Name, samplers, channels };

        void Channel(int node, string path, float[] times, int output)
        {
            var input = _Field(times, SCALAR, FLOAT, [times.First()], [times.Last()]);
            channels.Add(new { sampler = samplers.Count, target = new { node, path } });
            samplers.Add(new { input, output });
        }
    }

    private int _Field<T>(T[] values, string type, int componentType, float[]? min = null, float[]? max = null, int valuesPerElement = SINGLE_VALUE_PER_ELEMENT)
        where T : unmanaged
    {
        var accessorIndex = _fields.Count;
        var bufferView = _View(MemoryMarshal.AsBytes(values.AsSpan()));
        _fields.Add(new { bufferView, componentType, count = values.Length / valuesPerElement, type, min, max });
        return accessorIndex;
    }

    private int _View(ReadOnlySpan<byte> bytes)
    {
        const int BIN_BUFFER_INDEX = 0;
        var viewIndex = _views.Count;
        _views.Add(new { buffer = BIN_BUFFER_INDEX, byteOffset = _binary.Position, byteLength = bytes.Length });
        _binary.Write(bytes);
        _binary.Write(new byte[_Padding(bytes.Length)]);
        return viewIndex;
    }

    private static int _Padding(int bytes) => (CHUNK_ALIGNMENT - bytes % CHUNK_ALIGNMENT) % CHUNK_ALIGNMENT;

    private byte[] _Pack(byte[] json)
    {
        const int GLB_MAGIC = 0x46546c67, GLB_VERSION = 2, JSON_CHUNK = 0x4e4f534a, BIN_CHUNK = 0x004e4942;
        const int FILE_HEADER_BYTES = 12, CHUNK_HEADER_BYTES = 8;
        const int HEADER_BYTES = FILE_HEADER_BYTES + CHUNK_HEADER_BYTES + CHUNK_HEADER_BYTES;
        const byte SPACE = 32;
        using var result = new MemoryStream();
        using var writer = new BinaryWriter(result);
        var padding = _Padding(json.Length);
        writer.Write(GLB_MAGIC);
        writer.Write(GLB_VERSION);
        writer.Write(checked(HEADER_BYTES + json.Length + padding + (int)_binary.Length));
        writer.Write(json.Length + padding);
        writer.Write(JSON_CHUNK);
        writer.Write(json);
        writer.Write(Enumerable.Repeat(SPACE, padding).ToArray());
        writer.Write((int)_binary.Length);
        writer.Write(BIN_CHUNK);
        _binary.WriteTo(result);
        return result.ToArray();
    }
}
