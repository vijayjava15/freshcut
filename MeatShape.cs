using Godot;
using System.Collections.Generic;

// The geometry of one solid, convex piece of meat, stored as a list of flat faces.
// Knows how to measure itself and how to split itself along a plane. No scene or physics code here.
public class MeatShape
{
    public class Face
    {
        public List<Vector3> Points = new(); // counter-clockwise when seen from outside
        public bool IsCut;                   // true = fresh inside surface made by the knife
    }

    private const float Epsilon = 0.00001f;

    public List<Face> Faces = new();

    public static MeatShape Box(Vector3 size)
    {
        Vector3 h = size / 2f;
        var shape = new MeatShape();
        foreach (Vector3 n in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            Vector3 u = n.Abs() == Vector3.Up ? Vector3.Right : Vector3.Up;
            Vector3 v = n.Cross(u);
            var face = new Face();
            face.Points.Add((n - u - v) * h);
            face.Points.Add((n + u - v) * h);
            face.Points.Add((n + u + v) * h);
            face.Points.Add((n - u + v) * h);
            shape.Faces.Add(face);
        }
        return shape;
    }

    // A natural, rounded cut of meat: a box trimmed by many planes, each a little uneven.
    public static MeatShape Joint(Vector3 size, float round, int planes = 90)
    {
        float dual = round / (round - 1f);

        Vector3 h = size / 2f;
        MeatShape shape = Box(size);
        for (int i = 0; i < planes; i++)
        {
            // Spread directions evenly over a sphere, leaning towards the wide sides.
            float y = 1f - 2f * (i + 0.5f) / planes;
            float ring = Mathf.Sqrt(1f - y * y);
            float turn = i * 2.399963f;
            var n = new Vector3(Mathf.Cos(turn) * ring / Mathf.Sqrt(h.X), y / Mathf.Sqrt(h.Y), Mathf.Sin(turn) * ring / Mathf.Sqrt(h.Z));
            n = n.Normalized();

            float reach = Mathf.Pow(
                Mathf.Pow(Mathf.Abs(n.X * h.X), dual) + Mathf.Pow(Mathf.Abs(n.Y * h.Y), dual) + Mathf.Pow(Mathf.Abs(n.Z * h.Z), dual),
                1f / dual);
            float uneven = 1f - 0.035f * (1f + Mathf.Sin(n.X * 4f + 1f) * Mathf.Cos(n.Z * 5f));
            shape = shape.KeepBehind(new Plane(n, reach * uneven), false);
        }
        // A flat underside, so it sits still on the counter.
        return shape.KeepBehind(new Plane(Vector3.Down, h.Y * 0.88f), false);
    }

    // Volume in cubic metres, plus the centre of that volume.
    public float Measure(out Vector3 centre)
    {
        float volume = 0f;
        Vector3 sum = Vector3.Zero;
        foreach (Face f in Faces)
        {
            for (int i = 1; i < f.Points.Count - 1; i++)
            {
                Vector3 a = f.Points[0], b = f.Points[i], c = f.Points[i + 1];
                float part = a.Dot(b.Cross(c)) / 6f;
                volume += part;
                sum += (a + b + c) / 4f * part;
            }
        }
        centre = volume > 0f ? sum / volume : Vector3.Zero;
        return volume;
    }

    // Turns and moves the shape (no stretching).
    public void Place(Transform3D where)
    {
        foreach (Face f in Faces)
            for (int i = 0; i < f.Points.Count; i++)
                f.Points[i] = where * f.Points[i];
    }

    public static Vector3 Normal(Face f)
    {
        Vector3 n = Vector3.Zero;
        for (int i = 1; i < f.Points.Count - 1; i++)
            n += (f.Points[i] - f.Points[0]).Cross(f.Points[i + 1] - f.Points[0]);
        return n.Normalized();
    }

    public bool Contains(Vector3 point)
    {
        foreach (Face f in Faces)
            if ((point - f.Points[0]).Dot(Normal(f)) > 0f)
                return false;
        return Faces.Count > 0;
    }

    public void Move(Vector3 offset)
    {
        foreach (Face f in Faces)
            for (int i = 0; i < f.Points.Count; i++)
                f.Points[i] += offset;
    }

    // Splits into the part behind the plane and the part in front of it. This shape is not changed.
    public void Split(Plane plane, out MeatShape behind, out MeatShape front)
    {
        behind = KeepBehind(plane, true);
        front = KeepBehind(new Plane(-plane.Normal, -plane.D), true);
    }

    // The outline the knife would make: the loop where the plane meets the surface.
    public List<Vector3> Outline(Plane plane)
    {
        var points = new List<Vector3>();
        foreach (Face f in Faces)
            ClipFace(f.Points, plane, points);
        return SortAround(points, plane.Normal);
    }

    private MeatShape KeepBehind(Plane plane, bool byKnife)
    {
        var result = new MeatShape();
        var onPlane = new List<Vector3>();
        foreach (Face f in Faces)
        {
            List<Vector3> kept = ClipFace(f.Points, plane, onPlane);
            if (kept.Count >= 3)
                result.Faces.Add(new Face { Points = kept, IsCut = f.IsCut });
        }

        List<Vector3> cap = SortAround(onPlane, plane.Normal);
        if (cap.Count >= 3)
            result.Faces.Add(new Face { Points = cap, IsCut = byKnife }); // close the open side
        return result;
    }

    private static List<Vector3> ClipFace(List<Vector3> points, Plane plane, List<Vector3> onPlane)
    {
        var kept = new List<Vector3>();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 a = points[i], b = points[(i + 1) % points.Count];
            float da = plane.DistanceTo(a), db = plane.DistanceTo(b);

            if (da <= Epsilon)
                kept.Add(a);
            if (Mathf.Abs(da) <= Epsilon)
                AddUnique(onPlane, a);

            bool crosses = (da > Epsilon && db < -Epsilon) || (da < -Epsilon && db > Epsilon);
            if (crosses)
            {
                Vector3 hit = a.Lerp(b, da / (da - db));
                kept.Add(hit);
                AddUnique(onPlane, hit);
            }
        }
        return kept;
    }

    private static void AddUnique(List<Vector3> list, Vector3 point)
    {
        foreach (Vector3 p in list)
            if (p.DistanceSquaredTo(point) < Epsilon * Epsilon * 4f)
                return;
        list.Add(point);
    }

    private static List<Vector3> SortAround(List<Vector3> points, Vector3 normal)
    {
        if (points.Count < 3)
            return new List<Vector3>();

        Vector3 middle = Vector3.Zero;
        foreach (Vector3 p in points)
            middle += p / points.Count;

        Vector3 u = (points[0] - middle).Normalized();
        Vector3 v = normal.Cross(u);
        points.Sort((p, q) =>
            Mathf.Atan2((p - middle).Dot(v), (p - middle).Dot(u))
                .CompareTo(Mathf.Atan2((q - middle).Dot(v), (q - middle).Dot(u))));
        return points;
    }
}
