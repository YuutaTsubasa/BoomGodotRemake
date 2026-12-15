using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Pipeline;

public sealed class CrystalDevice
{
    private readonly record struct MaterialInfo(string TextureUri, bool Lit, bool AlphaBlend);
    private readonly record struct Vertex(Vector3 Position, Vector3 Normal, Vector2 Uv, Vector4 Color);
    private readonly record struct Primitive(MaterialInfo Material, Vertex[] Vertices, ushort[] Indices);

    private const string FILE = "ASAN", DATABASE = "ASDB", OBJECT = "GEOB", INFO = "GEOH", LEVEL = "GLOD";
    private const string MESH = "MESH", MESH_INFO = "MSHH", PART = "SMSH", DATA = "MHDR", TRIANGLES = "MIDX", BUFFER = "MVTX";
    private const string TEXTURE = "TEXR", TEXTURE_INFO = "TXRH", MATERIAL = "MATL", MATERIAL_INFO = "MTLH";
    private const int NAME_BYTES = 32, FLOAT = 5126, UNSIGNED_SHORT = 5123, CHUNK_ALIGNMENT = 4;
    private const string SCALAR = "SCALAR", VEC2 = "VEC2", VEC3 = "VEC3", VEC4 = "VEC4";
    private const string VERSION = "2.0", OPAQUE = "OPAQUE", BLEND = "BLEND", UNLIT = "KHR_materials_unlit";
    private const string STATIC_NODE = "Housing";
    private static readonly byte[] WORLD = "ASWW"u8.ToArray(), INSTANCE_HEADER = "GINH"u8.ToArray();

    private readonly MemoryStream _binary = new();
    private readonly List<object> _views = [];
    private readonly List<object> _fields = [];
    private readonly Dictionary<string, int> _imageSlots = new(StringComparer.Ordinal);
    private readonly Dictionary<MaterialInfo, int> _materialSlots = [];
    private readonly List<object> _images = [];
    private readonly List<object> _textures = [];
    private readonly List<object> _materials = [];
    private bool _hasUnlit;

    public static byte[] Extract(byte[] archiveBytes, DeviceRecipe recipe)
    {
        if (recipe.Textures == null || recipe.MovingParts is not { Length: > 0 })
            throw new InvalidDataException("Incomplete SC device recipe.");

        var archive = new CrystalSection(archiveBytes).Single(FILE).Single(DATABASE);
        var texturesByTga = recipe.Textures.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        var maps = archive.Children(TEXTURE).Select(t => t.Single(TEXTURE_INFO)).ToArray();
        var materials = archive.Children(MATERIAL).Select(m => m.Single(MATERIAL_INFO)).ToArray();
        var geometries = archive.Children(OBJECT).ToArray();
        var meshes = archive.Children(MESH).ToArray();
        var offsets = _PrefabOffsets(archiveBytes);

        var staticParts = (recipe.StaticParts ?? []).SelectMany(name =>
        {
            var offset = offsets.GetValueOrDefault(name);
            return _ReadGeometry(geometries, meshes, materials, maps, texturesByTga, name, offset, rotateToZ: false);
        }).ToArray();

        var pivotOffset = offsets.GetValueOrDefault(recipe.MovingParts[0]);
        var movingParts = recipe.MovingParts.SelectMany(name =>
        {
            var localOffset = offsets.GetValueOrDefault(name) - pivotOffset;
            return _ReadGeometry(geometries, meshes, materials, maps, texturesByTga, name, localOffset, rotateToZ: recipe.SpinUp);
        }).ToArray();

        if (movingParts.Length == 0)
            throw new InvalidDataException($"Missing moving geometry for {recipe.Output}.");

        var encoder = new CrystalDevice();
        using var stream = encoder._binary;
        return encoder._Write(recipe, staticParts, movingParts, pivotOffset);
    }

    private static Dictionary<string, Vector3> _PrefabOffsets(byte[] bytes)
    {
        const int START = 0, HEADER_SIZE = 8, POSITION_OFFSET = 26, NAME_OFFSET = 62, MIN_LENGTH = NAME_OFFSET + NAME_BYTES;
        const int Y_OFFSET = sizeof(float), Z_OFFSET = Y_OFFSET + sizeof(float);
        const byte NAME_TERMINATOR = 0;
        var offsets = new Dictionary<string, Vector3>(StringComparer.Ordinal);
        var worldStart = bytes.AsSpan().IndexOf(WORLD);
        if (worldStart < 0)
            return offsets;

        var cursor = START;
        var limit = bytes.Length - worldStart - HEADER_SIZE;
        _ = Enumerable.Range(START, Math.Max(START, limit)).TakeWhile(_ => cursor <= limit).Select(_ =>
        {
            var span = bytes.AsSpan(worldStart);
            var hit = span[cursor..].IndexOf(INSTANCE_HEADER);
            if (hit < 0)
            {
                cursor = span.Length;
                return false;
            }

            var start = cursor + hit;
            var payloadStart = start + HEADER_SIZE;
            if (payloadStart + MIN_LENGTH <= span.Length)
            {
                var field = span.Slice(payloadStart + NAME_OFFSET, NAME_BYTES);
                var end = field.IndexOf(NAME_TERMINATOR);
                var name = Encoding.ASCII.GetString(end < 0 ? field : field[..end]);
                var pos = payloadStart + POSITION_OFFSET;
                var position = new Vector3(
                    BinaryPrimitives.ReadSingleLittleEndian(span[pos..]),
                    BinaryPrimitives.ReadSingleLittleEndian(span[(pos + Y_OFFSET)..]),
                    BinaryPrimitives.ReadSingleLittleEndian(span[(pos + Z_OFFSET)..]));
                if (!string.IsNullOrEmpty(name) && float.IsFinite(position.LengthSquared()))
                    offsets.TryAdd(name, position);
            }

            cursor = start + INSTANCE_HEADER.Length;
            return true;
        }).ToArray();

        return offsets;
    }

    private static Primitive[] _ReadGeometry(CrystalSection[] geometries, CrystalSection[] meshes,
        CrystalSection[] materials, CrystalSection[] maps, Dictionary<string, string> texturesByTga,
        string geometryName, Vector3 offset, bool rotateToZ)
    {
        const int GEOMETRY_NAME_OFFSET = 37, LOD_MESH_ID_OFFSET = 1, MESH_ID_OFFSET = 17;
        const int TEXTURE_NAME_OFFSET = 12, TEXTURE_ID_OFFSET = 1, DIFFUSE_ID_OFFSET = 1, MATERIAL_ID_OFFSET = 65;
        const int BLEND_OFFSET = 101, FLAGS_OFFSET = 103, LIGHTING_FLAG_VALUE = 16;
        const byte TRANSLUCENT = 2, ADDITIVE = 3;
        const int VERTEX_COUNT_OFFSET = 1, INDEX_COUNT_OFFSET = 3, MATERIAL_SLOT_OFFSET = 6, SCALE_OFFSET = 14;
        const int INDEX_BYTES = sizeof(ushort), INDICES_PER_TRIANGLE = 3;

        var geometry = geometries.Single(g => g.Single(INFO).Name(GEOMETRY_NAME_OFFSET, NAME_BYTES) == geometryName);
        var meshId = geometry.Single(LEVEL).Id(LOD_MESH_ID_OFFSET);
        var model = meshes.Single(m => m.Single(MESH_INFO).Id(MESH_ID_OFFSET) == meshId);

        return model.Children(PART).Select(part =>
        {
            var header = part.Single(DATA);
            var material = materials.Single(m => m.Id(MATERIAL_ID_OFFSET) == header.Id(MATERIAL_SLOT_OFFSET));
            var diffuse = material.Id(DIFFUSE_ID_OFFSET);
            var tgaName = maps.Single(t => t.Id(TEXTURE_ID_OFFSET) == diffuse).Name(TEXTURE_NAME_OFFSET, NAME_BYTES);
            if (!texturesByTga.TryGetValue(tgaName, out var textureUri))
                throw new InvalidDataException($"Unmapped device texture {tgaName} in {geometryName}.");

            var blend = material.Byte(BLEND_OFFSET);
            var flags = material.Byte(FLAGS_OFFSET);
            var lit = byte.IsOddInteger((byte)(flags / LIGHTING_FLAG_VALUE));
            var alphaBlend = blend is TRANSLUCENT or ADDITIVE;
            var vertexCount = header.Short(VERTEX_COUNT_OFFSET);
            var indexCount = header.Short(INDEX_COUNT_OFFSET);
            var triangles = part.Single(TRIANGLES);
            var indices = Enumerable.Range(0, indexCount).Select(i => triangles.Short(i * INDEX_BYTES)).ToArray();
            if (indexCount < INDICES_PER_TRIANGLE || indexCount % INDICES_PER_TRIANGLE != 0 || indices.Any(j => j >= vertexCount))
                throw new InvalidDataException($"Invalid SC device indices in {geometryName}.");

            var vertices = _ReadVertices(part.Single(BUFFER), vertexCount, header.Number(SCALE_OFFSET), offset, rotateToZ);
            return new Primitive(new(textureUri, lit, alphaBlend), vertices, indices);
        }).ToArray();
    }

    private static Vertex[] _ReadVertices(CrystalSection data, int vertexCount, float scale, Vector3 offset, bool rotateToZ)
    {
        const int POSITION_OFFSET = 0, COLOR_OFFSET = 12, U_OFFSET = 16, V_OFFSET = 20, NORMAL_OFFSET = 24;
        const int MIN_STRIDE = 36, NO_STRIDE = 0, GREEN_OFFSET = 1, BLUE_OFFSET = 2, ALPHA_OFFSET = 3;
        var stride = vertexCount == 0 ? NO_STRIDE : data.Data.Length / vertexCount;
        if (vertexCount == 0 || stride < MIN_STRIDE || stride * vertexCount != data.Data.Length)
            throw new InvalidDataException("Invalid SC device vertex stride.");

        return Enumerable.Range(0, vertexCount).Select(vertexIndex =>
        {
            var vertex = data.Slice(vertexIndex * stride, stride);
            var position = vertex.Vector(POSITION_OFFSET) * scale + offset;
            var normal = _Normalize(vertex.Vector(NORMAL_OFFSET));
            if (rotateToZ)
            {
                position = new(position.X, -position.Z, position.Y);
                normal = new(normal.X, -normal.Z, normal.Y);
            }

            var uv = new Vector2(vertex.Number(U_OFFSET), vertex.Number(V_OFFSET));
            var color = new Vector4(
                vertex.Byte(COLOR_OFFSET),
                vertex.Byte(COLOR_OFFSET + GREEN_OFFSET),
                vertex.Byte(COLOR_OFFSET + BLUE_OFFSET),
                vertex.Byte(COLOR_OFFSET + ALPHA_OFFSET)) / byte.MaxValue;
            return new Vertex(position, normal, uv, color);
        }).ToArray();
    }

    private static Vector3 _Normalize(Vector3 normal)
    {
        var lengthSquared = normal.LengthSquared();
        return lengthSquared > 0 ? Vector3.Normalize(normal) : Vector3.UnitY;
    }

    private byte[] _Write(DeviceRecipe recipe, Primitive[] staticParts, Primitive[] movingParts, Vector3 pivotOffset)
    {
        const int SCENE_INDEX = 0;
        const float QUARTER_TURN = MathF.PI / 2f;
        var meshes = new List<object>();
        var nodes = new List<object>();
        var rootNodes = new List<int>();

        if (staticParts.Length > 0)
        {
            var staticMesh = meshes.Count;
            meshes.Add(new { primitives = Array.ConvertAll(staticParts, _Primitive) });
            rootNodes.Add(nodes.Count);
            nodes.Add(new { name = STATIC_NODE, mesh = staticMesh });
        }

        var movingMesh = meshes.Count;
        meshes.Add(new { primitives = Array.ConvertAll(movingParts, _Primitive) });
        var translation = pivotOffset != Vector3.Zero ? _Components(pivotOffset) : null;
        float[]? rotation = null;
        if (recipe.SpinUp)
        {
            var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -QUARTER_TURN);
            rotation = [q.X, q.Y, q.Z, q.W];
        }

        rootNodes.Add(nodes.Count);
        nodes.Add(new { name = recipe.MotionNode, mesh = movingMesh, translation, rotation });

        var document = new
        {
            asset = new { version = VERSION },
            scene = SCENE_INDEX,
            scenes = new[] { new { nodes = rootNodes } },
            nodes,
            meshes,
            materials = _materials,
            textures = _textures,
            images = _images,
            extensionsUsed = _hasUnlit ? new[] { UNLIT } : null,
            accessors = _fields,
            bufferViews = _views,
            buffers = new[] { new { byteLength = _binary.Length } }
        };
        var options = new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
        return _Pack(JsonSerializer.SerializeToUtf8Bytes(document, options));
    }

    private object _Primitive(Primitive part)
    {
        const string POSITION = "POSITION", NORMAL = "NORMAL", TEXCOORD = "TEXCOORD_0", COLOR = "COLOR_0";
        var positions = Array.ConvertAll(part.Vertices, v => v.Position);
        var min = _Components(positions.Aggregate(Vector3.Min));
        var max = _Components(positions.Aggregate(Vector3.Max));
        var attributes = new Dictionary<string, int>
        {
            [POSITION] = _Field(positions, VEC3, FLOAT, min, max),
            [NORMAL] = _Field(Array.ConvertAll(part.Vertices, v => v.Normal), VEC3, FLOAT),
            [TEXCOORD] = _Field(Array.ConvertAll(part.Vertices, v => v.Uv), VEC2, FLOAT)
        };
        if (!part.Material.Lit)
            attributes[COLOR] = _Field(Array.ConvertAll(part.Vertices, v => v.Color), VEC4, FLOAT);

        return new
        {
            attributes,
            indices = _Field(part.Indices, SCALAR, UNSIGNED_SHORT),
            material = _Material(part.Material)
        };
    }

    private int _Material(MaterialInfo info)
    {
        const float NON_METALLIC = 0f, FULL_ROUGHNESS = 1f;
        if (_materialSlots.TryGetValue(info, out var existing))
            return existing;

        if (!_imageSlots.TryGetValue(info.TextureUri, out var textureIndex))
        {
            textureIndex = _images.Count;
            _images.Add(new { uri = info.TextureUri });
            _textures.Add(new { source = textureIndex });
            _imageSlots.Add(info.TextureUri, textureIndex);
        }

        Dictionary<string, object>? extensions = null;
        if (!info.Lit)
        {
            _hasUnlit = true;
            extensions = new() { [UNLIT] = new { } };
        }

        var index = _materials.Count;
        _materials.Add(new
        {
            doubleSided = true,
            alphaMode = info.AlphaBlend ? BLEND : OPAQUE,
            pbrMetallicRoughness = new
            {
                baseColorTexture = new { index = textureIndex },
                metallicFactor = NON_METALLIC,
                roughnessFactor = FULL_ROUGHNESS
            },
            extensions
        });
        _materialSlots.Add(info, index);
        return index;
    }

    private static float[] _Components(Vector3 v) => [v.X, v.Y, v.Z];

    private int _Field<T>(T[] values, string type, int componentType, float[]? min = null, float[]? max = null)
        where T : unmanaged
    {
        var accessorIndex = _fields.Count;
        var bufferView = _View(MemoryMarshal.AsBytes(values.AsSpan()));
        _fields.Add(new { bufferView, componentType, count = values.Length, type, min, max });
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
