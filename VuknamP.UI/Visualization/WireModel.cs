namespace VuknamP.UI.Visualization;

/// <summary>Žičana 3D figura: temena (oko koordinatnog početka, veličine oko 1) i ivice kao parovi temena.</summary>
public sealed class WireModel
{
    private static readonly float GoldenRatio = (1 + MathF.Sqrt(5)) / 2;

    private WireModel(string name, (float X, float Y, float Z)[] vertices, (int From, int To)[] edges)
    {
        Name = name;
        Vertices = vertices;
        Edges = edges;
    }

    public string Name { get; }

    public IReadOnlyList<(float X, float Y, float Z)> Vertices { get; }

    public IReadOnlyList<(int From, int To)> Edges { get; }

    public static WireModel Cube() => FromNearest("cube", [.. Corners(1, 1, 1)]);

    public static WireModel Octahedron() =>
        FromNearest("octahedron", [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]);

    public static WireModel Icosahedron()
    {
        var vertices = new List<(float, float, float)>();
        foreach (var a in (float[])[-1, 1])
        {
            foreach (var b in (float[])[-GoldenRatio, GoldenRatio])
            {
                vertices.Add((0, a, b));
                vertices.Add((a, b, 0));
                vertices.Add((b, 0, a));
            }
        }

        return FromNearest("icosahedron", [.. vertices.Select(v => Scale(v, 1 / GoldenRatio))]);
    }

    /// <summary>Dva tetraedra jedan kroz drugi (zvezda).</summary>
    public static WireModel Star()
    {
        (float, float, float)[] first = [(1, 1, 1), (1, -1, -1), (-1, 1, -1), (-1, -1, 1)];
        (float, float, float)[] vertices = [.. first, .. first.Select(v => Scale(v, -1))];
        var edges = new List<(int, int)>();
        for (var group = 0; group < 2; group++)
        {
            for (var i = 0; i < 4; i++)
            {
                for (var j = i + 1; j < 4; j++)
                {
                    edges.Add(((group * 4) + i, (group * 4) + j));
                }
            }
        }

        return new WireModel("star", vertices, [.. edges]);
    }

    /// <summary>Torus (krofna) kao mreža krugova.</summary>
    public static WireModel Torus(int major = 16, int minor = 8)
    {
        const float MajorRadius = 0.75f;
        const float MinorRadius = 0.3f;
        var vertices = new List<(float, float, float)>();
        var edges = new List<(int, int)>();
        for (var i = 0; i < major; i++)
        {
            var u = 2 * MathF.PI * i / major;
            for (var j = 0; j < minor; j++)
            {
                var v = 2 * MathF.PI * j / minor;
                var r = MajorRadius + (MinorRadius * MathF.Cos(v));
                vertices.Add((r * MathF.Cos(u), MinorRadius * MathF.Sin(v), r * MathF.Sin(u)));
                var index = (i * minor) + j;
                edges.Add((index, (i * minor) + ((j + 1) % minor)));
                edges.Add((index, (((i + 1) % major) * minor) + j));
            }
        }

        return new WireModel("torus", [.. vertices], [.. edges]);
    }

    /// <summary>Lopta od uporednika i meridijana.</summary>
    public static WireModel Sphere(int latitudes = 7, int longitudes = 14)
    {
        var vertices = new List<(float, float, float)>();
        var edges = new List<(int, int)>();
        for (var i = 1; i <= latitudes; i++)
        {
            var theta = MathF.PI * i / (latitudes + 1);
            for (var j = 0; j < longitudes; j++)
            {
                var phi = 2 * MathF.PI * j / longitudes;
                vertices.Add((MathF.Sin(theta) * MathF.Cos(phi), MathF.Cos(theta), MathF.Sin(theta) * MathF.Sin(phi)));
                var index = ((i - 1) * longitudes) + j;
                edges.Add((index, ((i - 1) * longitudes) + ((j + 1) % longitudes)));
                if (i < latitudes)
                {
                    edges.Add((index, (i * longitudes) + j));
                }
            }
        }

        return new WireModel("sphere", [.. vertices], [.. edges]);
    }

    private static IEnumerable<(float, float, float)> Corners(float x, float y, float z)
    {
        foreach (var sx in (float[])[-1, 1])
        {
            foreach (var sy in (float[])[-1, 1])
            {
                foreach (var sz in (float[])[-1, 1])
                {
                    yield return (sx * x, sy * y, sz * z);
                }
            }
        }
    }

    private static (float, float, float) Scale((float X, float Y, float Z) v, float factor) => (v.X * factor, v.Y * factor, v.Z * factor);

    // Pravilna tela: ivice spajaju temena na najmanjoj udaljenosti.
    private static WireModel FromNearest(string name, (float X, float Y, float Z)[] vertices)
    {
        var shortest = float.MaxValue;
        for (var i = 0; i < vertices.Length; i++)
        {
            for (var j = i + 1; j < vertices.Length; j++)
            {
                shortest = MathF.Min(shortest, Distance(vertices[i], vertices[j]));
            }
        }

        var edges = new List<(int, int)>();
        for (var i = 0; i < vertices.Length; i++)
        {
            for (var j = i + 1; j < vertices.Length; j++)
            {
                if (Distance(vertices[i], vertices[j]) < shortest * 1.01f)
                {
                    edges.Add((i, j));
                }
            }
        }

        return new WireModel(name, vertices, [.. edges]);
    }

    private static float Distance((float X, float Y, float Z) a, (float X, float Y, float Z) b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;
        return MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }
}
