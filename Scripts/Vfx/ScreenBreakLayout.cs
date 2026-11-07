using Godot;

namespace STS2_Tomorin_Mod.Vfx;

/// <summary>A convex piece of the original screen; vertices remain in viewport coordinates.</summary>
internal sealed record ScreenBreakFragment(Vector2[] Vertices, Vector2 Center, int Side);

/// <summary>One deterministic partition shared by the visible cracks and the moving fragments.</summary>
internal sealed class ScreenBreakLayout
{
    public Vector2 Start { get; }
    public Vector2 End { get; }
    public Vector2 Normal { get; }
    public IReadOnlyList<ScreenBreakFragment> Fragments { get; }

    public ScreenBreakLayout(Vector2 size)
    {
        Start = size * new Vector2(-0.06f, 0.88f);
        End = size * new Vector2(1.06f, 0.12f);
        Vector2 tangent = (End - Start).Normalized();
        Normal = new Vector2(-tangent.Y, tangent.X);
        Vector2[] rectangle = [Vector2.Zero, new(size.X, 0), size, new(0, size.Y)];
        List<(Vector2[] Points, int Side)> pieces =
        [
            (Clip(rectangle, Start, Normal), 1),
            (Clip(rectangle, Start, -Normal), -1)
        ];

        // This is presentation-only randomness, independent of the run/combat RNG.
        Random random = new(137);
        while (pieces.Count < 44)
        {
            int index = Enumerable.Range(0, pieces.Count).MaxBy(i => Area(pieces[i].Points));
            var piece = pieces[index];
            float angle = (float)random.NextDouble() * Mathf.Tau;
            Vector2 normal = Vector2.FromAngle(angle);
            Vector2 center = Centroid(piece.Points);
            Vector2[] left = Clip(piece.Points, center, normal);
            Vector2[] right = Clip(piece.Points, center, -normal);
            pieces[index] = (left, piece.Side);
            pieces.Add((right, piece.Side));
        }

        Fragments = pieces.Select(p => new ScreenBreakFragment(p.Points, Centroid(p.Points), p.Side)).ToArray();
    }

    private static Vector2[] Clip(Vector2[] polygon, Vector2 origin, Vector2 normal)
    {
        List<Vector2> result = [];
        Vector2 previous = polygon[^1];
        float previousDistance = (previous - origin).Dot(normal);
        foreach (Vector2 current in polygon)
        {
            float distance = (current - origin).Dot(normal);
            if ((distance >= 0) != (previousDistance >= 0))
                result.Add(previous.Lerp(current, previousDistance / (previousDistance - distance)));
            if (distance >= 0)
                result.Add(current);
            previous = current;
            previousDistance = distance;
        }
        return result.ToArray();
    }

    private static float Area(Vector2[] polygon)
    {
        float sum = 0;
        for (int i = 0; i < polygon.Length; ++i)
            sum += polygon[i].Cross(polygon[(i + 1) % polygon.Length]);
        return Mathf.Abs(sum) * 0.5f;
    }

    private static Vector2 Centroid(Vector2[] polygon)
    {
        Vector2 sum = Vector2.Zero;
        float area = 0;
        for (int i = 0; i < polygon.Length; ++i)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[(i + 1) % polygon.Length];
            float cross = a.Cross(b);
            sum += (a + b) * cross;
            area += cross;
        }
        return sum / (3 * area);
    }
}
