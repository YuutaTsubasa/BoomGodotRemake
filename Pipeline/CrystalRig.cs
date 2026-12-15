using System.Numerics;
using System.Text.Json;

namespace Boom.Pipeline;

public readonly record struct CrystalRecipe(string Geometry, string[] Textures, string[] Clips)
{
    public static CrystalRecipe Load(string path)
    {
        const int EMPTY = 0;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var recipe = JsonSerializer.Deserialize<CrystalRecipe>(File.ReadAllBytes(path), options);
        if (string.IsNullOrEmpty(recipe.Geometry) || recipe.Textures is not { Length: > EMPTY } || recipe.Clips is not { Length: > EMPTY })
            throw new InvalidDataException("Incomplete SC character recipe.");

        return recipe;
    }
}

public readonly record struct CrystalBone(uint Id, string Name, int Parent, Matrix4x4 Bind)
{
    public const int ROOT_INDEX = 0, NO_PARENT = -1;
}

public readonly record struct CrystalVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, byte[] Joints, Vector4 Weights)
{
    public const int INFLUENCES_PER_VERTEX = 4;
}

public readonly record struct CrystalPart(int Material, CrystalVertex[] Vertices, ushort[] Indices);

public readonly record struct CrystalRig(CrystalBone[] Bones, CrystalPart[] Parts, CrystalClip[] Clips)
{
    private const string FILE = "ASAN", DATABASE = "ASDB", OBJECT = "GEOB", INFO = "GEOH", LEVEL = "GLOD";
    private const string SKELETON = "SKEL", HEADER = "SKHD", BONES = "BONS", MESH = "MESH", MESH_INFO = "MSHH";
    private const int NAME_BYTES = 32;

    public static CrystalRig Read(byte[] bytes, CrystalRecipe recipe)
    {
        const int GEOMETRY_NAME_OFFSET = 37, LOD_MESH_ID_OFFSET = 1, MESH_ID_OFFSET = 17;
        var archive = new CrystalSection(bytes).Single(FILE).Single(DATABASE);
        var geometry = archive.Children(OBJECT).Single(g => g.Single(INFO).Name(GEOMETRY_NAME_OFFSET, NAME_BYTES) == recipe.Geometry);
        var bones = _Bones(geometry.Single(SKELETON));
        var mesh = geometry.Single(LEVEL).Id(LOD_MESH_ID_OFFSET);
        var model = archive.Children(MESH).Single(m => m.Single(MESH_INFO).Id(MESH_ID_OFFSET) == mesh);
        var parts = _Parts(archive, model, recipe.Textures, bones.Length);
        return new(bones, parts, CrystalClip.Read(archive, recipe.Clips, bones));
    }

    private static CrystalBone[] _Bones(CrystalSection skeleton)
    {
        const int MIN_BONES = 1, BONE_COUNT_OFFSET = 1, BONE_BYTES = 76, BONE_ID_OFFSET = 0, PARENT_ID_OFFSET = 4;
        const int X_AXIS_OFFSET = 8, Z_AXIS_OFFSET = 20, ORIGIN_OFFSET = 32, NAME_OFFSET = 44;
        const uint NO_PARENT_ID = 0;
        const float DIRECTION_W = 0, POINT_W = 1;
        var count = skeleton.Single(HEADER).Short(BONE_COUNT_OFFSET);
        var data = skeleton.Single(BONES);
        if (count is < MIN_BONES or > byte.MaxValue || data.Data.Length != count * BONE_BYTES)
            throw new InvalidDataException("Invalid SC skeleton size.");

        var index = new Dictionary<uint, int>();
        return Enumerable.Range(CrystalBone.ROOT_INDEX, count).Select(boneIndex =>
        {
            var bone = data.Slice(boneIndex * BONE_BYTES, BONE_BYTES);
            var parent = bone.Id(PARENT_ID_OFFSET);
            var isRoot = boneIndex == CrystalBone.ROOT_INDEX;
            if (isRoot ? parent != NO_PARENT_ID : !index.ContainsKey(parent))
                throw new InvalidDataException("Invalid SC parent order.");

            var x = bone.Vector(X_AXIS_OFFSET);
            var z = bone.Vector(Z_AXIS_OFFSET);
            var y = Vector3.Cross(z, x);
            var origin = bone.Vector(ORIGIN_OFFSET);
            var bind = new Matrix4x4(
                x.X, x.Y, x.Z, DIRECTION_W,
                y.X, y.Y, y.Z, DIRECTION_W,
                z.X, z.Y, z.Z, DIRECTION_W,
                origin.X, origin.Y, origin.Z, POINT_W);
            var id = bone.Id(BONE_ID_OFFSET);
            if (!index.TryAdd(id, boneIndex) || !Matrix4x4.Invert(bind, out _))
                throw new InvalidDataException("Invalid SC bind transform.");

            return new CrystalBone(id, bone.Name(NAME_OFFSET, NAME_BYTES), isRoot ? CrystalBone.NO_PARENT : index[parent], bind);
        }).ToArray();
    }

    private static CrystalPart[] _Parts(CrystalSection archive, CrystalSection mesh, string[] textures, int boneCount)
    {
        const string TEXTURE = "TEXR", TEXTURE_INFO = "TXRH", MATERIAL = "MATL", MATERIAL_INFO = "MTLH";
        const string PART = "SMSH", DATA = "MHDR", PALETTE = "MPAL", TRIANGLES = "MIDX", BUFFER = "MVTX";
        const int TEXTURE_NAME_OFFSET = 12, TEXTURE_ID_OFFSET = 1, DIFFUSE_ID_OFFSET = 1, MATERIAL_ID_OFFSET = 65;
        const int VERTEX_COUNT_OFFSET = 1, INDEX_COUNT_OFFSET = 3, MATERIAL_SLOT_OFFSET = 6, SCALE_OFFSET = 14;
        const int FIRST_INDEX = 0, INDEX_BYTES = sizeof(ushort), INDICES_PER_TRIANGLE = 3, NO_REMAINDER = 0;
        var maps = archive.Children(TEXTURE).Select(t => t.Single(TEXTURE_INFO)).ToArray();
        var materials = archive.Children(MATERIAL).Select(m => m.Single(MATERIAL_INFO)).ToArray();
        return mesh.Children(PART).Select(part =>
        {
            var header = part.Single(DATA);
            var diffuse = materials.Single(m => m.Id(MATERIAL_ID_OFFSET) == header.Id(MATERIAL_SLOT_OFFSET)).Id(DIFFUSE_ID_OFFSET);
            var name = maps.Single(t => t.Id(TEXTURE_ID_OFFSET) == diffuse).Name(TEXTURE_NAME_OFFSET, NAME_BYTES);
            var material = Array.IndexOf(textures, name);
            var vertexCount = header.Short(VERTEX_COUNT_OFFSET);
            var indexCount = header.Short(INDEX_COUNT_OFFSET);
            var triangles = part.Single(TRIANGLES);
            var indices = Enumerable.Range(FIRST_INDEX, indexCount).Select(i => triangles.Short(i * INDEX_BYTES)).ToArray();
            if (int.IsNegative(material) || indexCount < INDICES_PER_TRIANGLE ||
                indexCount % INDICES_PER_TRIANGLE != NO_REMAINDER || indices.Any(j => j >= vertexCount))
                throw new InvalidDataException("Invalid SC primitive.");

            var stream = part.Single(BUFFER);
            var palette = part.Single(PALETTE);
            return new CrystalPart(material, _Vertices(stream, palette, vertexCount, boneCount, header.Number(SCALE_OFFSET)), indices);
        }).ToArray();
    }

    private static CrystalVertex[] _Vertices(CrystalSection data, CrystalSection palette, int vertexCount, int boneCount, float scale)
    {
        const int VERTEX_BYTES = 44, POSITION_OFFSET = 0, U_OFFSET = 16, V_OFFSET = 20, NORMAL_OFFSET = 24;
        const int JOINTS_OFFSET = 36, WEIGHT_X_OFFSET = 40, WEIGHT_Y_OFFSET = 41, WEIGHT_Z_OFFSET = 42, WEIGHT_W_OFFSET = 43;
        const int FIRST_VERTEX = 0, FIRST_INFLUENCE = 0, PALETTE_ENTRY_BYTES = sizeof(ushort);
        const float MIN_NORMAL_LENGTH_SQUARED = 0;
        if (data.Data.Length != vertexCount * VERTEX_BYTES)
            throw new InvalidDataException("Invalid SC vertex stride.");

        return Enumerable.Range(FIRST_VERTEX, vertexCount).Select(vertexIndex =>
        {
            var vertex = data.Slice(vertexIndex * VERTEX_BYTES, VERTEX_BYTES);
            var uv = new Vector2(vertex.Number(U_OFFSET), vertex.Number(V_OFFSET));
            var joints = Enumerable.Range(FIRST_INFLUENCE, CrystalVertex.INFLUENCES_PER_VERTEX)
                .Select(slot => palette.Short(vertex.Byte(JOINTS_OFFSET + slot) * PALETTE_ENTRY_BYTES)).ToArray();
            var weights = new Vector4(vertex.Byte(WEIGHT_X_OFFSET), vertex.Byte(WEIGHT_Y_OFFSET),
                vertex.Byte(WEIGHT_Z_OFFSET), vertex.Byte(WEIGHT_W_OFFSET));
            var normal = vertex.Vector(NORMAL_OFFSET);
            if (joints.Any(j => j >= boneCount) || Vector4.Dot(weights, Vector4.One) != byte.MaxValue ||
                normal.LengthSquared() <= MIN_NORMAL_LENGTH_SQUARED)
                throw new InvalidDataException("Invalid SC skin weights or normals.");

            return new CrystalVertex(vertex.Vector(POSITION_OFFSET) * scale, Vector3.Normalize(normal), uv,
                Array.ConvertAll(joints, j => (byte)j), weights / byte.MaxValue);
        }).ToArray();
    }
}
