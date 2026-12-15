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

public readonly record struct CrystalBone(uint Id, string Name, int Parent, Matrix4x4 Bind);
public readonly record struct CrystalVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, byte[] Joints, Vector4 Weights);
public readonly record struct CrystalPart(int Material, CrystalVertex[] Vertices, ushort[] Indices);

public readonly record struct CrystalRig(CrystalBone[] Bones, CrystalPart[] Parts, CrystalClip[] Clips)
{
    private const string FILE = "ASAN", DATABASE = "ASDB", OBJECT = "GEOB", INFO = "GEOH", LEVEL = "GLOD";
    private const string SKELETON = "SKEL", HEADER = "SKHD", BONES = "BONS", MESH = "MESH", MESH_INFO = "MSHH";
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, FOUR = 4, NAME = 32, GEOMETRY = 37, MESH_ID = 17;

    public static CrystalRig Read(byte[] bytes, CrystalRecipe recipe)
    {
        var archive = new CrystalSection(bytes).Single(FILE).Single(DATABASE);
        var geometry = archive.Children(OBJECT).Single(g => g.Single(INFO).Name(GEOMETRY, NAME) == recipe.Geometry);
        var bones = _Bones(geometry.Single(SKELETON));
        var mesh = geometry.Single(LEVEL).Id(ONE);
        var model = archive.Children(MESH).Single(m => m.Single(MESH_INFO).Id(MESH_ID) == mesh);
        var parts = _Parts(archive, model, recipe.Textures, bones.Length);
        return new(bones, parts, CrystalClip.Read(archive, recipe.Clips, bones));
    }

    private static CrystalBone[] _Bones(CrystalSection skeleton)
    {
        const int STRIDE = 76, LABEL = 44, X = 8, Z = 20, ORIGIN = 32;
        var count = skeleton.Single(HEADER).Short(ONE);
        var data = skeleton.Single(BONES);
        if (count is ZERO or > byte.MaxValue || data.Data.Length != count * STRIDE)
            throw new InvalidDataException("Invalid SC skeleton size.");

        var index = new Dictionary<uint, int>();
        return Enumerable.Range(ZERO, count).Select(i =>
        {
            var bone = data.Slice(i * STRIDE, STRIDE);
            var parent = bone.Id(FOUR);
            if (i == ZERO ? parent != ZERO : !index.ContainsKey(parent))
                throw new InvalidDataException("Invalid SC parent order.");

            var x = bone.Vector(X);
            var z = bone.Vector(Z);
            var y = Vector3.Cross(z, x);
            var p = bone.Vector(ORIGIN);
            var bind = new Matrix4x4(x.X, x.Y, x.Z, ZERO, y.X, y.Y, y.Z, ZERO, z.X, z.Y, z.Z, ZERO, p.X, p.Y, p.Z, ONE);
            var id = bone.Id(ZERO);
            if (!index.TryAdd(id, i) || !Matrix4x4.Invert(bind, out _))
                throw new InvalidDataException("Invalid SC bind transform.");

            return new CrystalBone(id, bone.Name(LABEL, NAME), i == ZERO ? -ONE : index[parent], bind);
        }).ToArray();
    }

    private static CrystalPart[] _Parts(CrystalSection archive, CrystalSection mesh, string[] textures, int count)
    {
        const string TEXTURE = "TEXR", TEXTURE_INFO = "TXRH", MATERIAL = "MATL", MATERIAL_INFO = "MTLH";
        const string PART = "SMSH", DATA = "MHDR", PALETTE = "MPAL", TRIANGLES = "MIDX", BUFFER = "MVTX";
        const int LABEL = 12, ID = 65, SLOT = 6, SCALE = 14;
        var maps = archive.Children(TEXTURE).Select(t => t.Single(TEXTURE_INFO)).ToArray();
        var materials = archive.Children(MATERIAL).Select(m => m.Single(MATERIAL_INFO)).ToArray();
        return mesh.Children(PART).Select(part =>
        {
            var header = part.Single(DATA);
            var diffuse = materials.Single(m => m.Id(ID) == header.Id(SLOT)).Id(ONE);
            var name = maps.Single(t => t.Id(ONE) == diffuse).Name(LABEL, NAME);
            var material = Array.IndexOf(textures, name);
            var vertices = header.Short(ONE);
            var length = header.Short(THREE);
            var triangles = part.Single(TRIANGLES);
            var indices = Enumerable.Range(ZERO, length).Select(i => triangles.Short(i * TWO)).ToArray();
            if (material < ZERO || length == ZERO || length % THREE != ZERO || indices.Any(j => j >= vertices))
                throw new InvalidDataException("Invalid SC primitive.");

            var stream = part.Single(BUFFER);
            var palette = part.Single(PALETTE);
            return new CrystalPart(material, _Vertices(stream, palette, vertices, count, header.Number(SCALE)), indices);
        }).ToArray();
    }

    private static CrystalVertex[] _Vertices(CrystalSection data, CrystalSection palette, int size, int bones, float scale)
    {
        const int STRIDE = 44, JOINTS = 36, WEIGHTS = 40, NORMAL = 24, U = 16, V = 20;
        if (data.Data.Length != size * STRIDE)
            throw new InvalidDataException("Invalid SC vertex stride.");

        return Enumerable.Range(ZERO, size).Select(i =>
        {
            var v = data.Slice(i * STRIDE, STRIDE);
            var joints = Enumerable.Range(ZERO, FOUR).Select(k => palette.Short(v.Byte(JOINTS + k) * TWO)).ToArray();
            var weights = new Vector4(v.Byte(WEIGHTS), v.Byte(WEIGHTS + ONE), v.Byte(WEIGHTS + TWO), v.Byte(WEIGHTS + THREE));
            var normal = v.Vector(NORMAL);
            if (joints.Any(j => j >= bones) || Vector4.Dot(weights, Vector4.One) != byte.MaxValue || normal.LengthSquared() <= ZERO)
                throw new InvalidDataException("Invalid SC skin weights or normals.");

            return new CrystalVertex(v.Vector(ZERO) * scale, Vector3.Normalize(normal), new(v.Number(U), v.Number(V)),
                Array.ConvertAll(joints, j => (byte)j), weights / byte.MaxValue);
        }).ToArray();
    }
}
