using Godot;
using System.Collections.Generic;

// One solid part of a piece: a mutton leg is a single part, a whole chicken is seven (body, thighs, drumsticks, wings).
// Points are kept in the piece's own space; Frame remembers how the part lay in the uncut animal.
public class MeatPart
{
    public MeatShape Shape;
    public Transform3D Frame = Transform3D.Identity; // part space -> space of the uncut whole
    public Vector3 Half;                             // half the size of the uncut part
    public float Round;
    public float Bone;                               // radius of the bone along the part, 0 = none
    public Vector2 BoneOffset;                       // where the bone runs (up, sideways)

    public static MeatPart Make(Vector3 size, float round, Transform3D frame, float bone = 0f, Vector2 boneOffset = default, int planes = 90)
    {
        MeatShape shape = MeatShape.Joint(size, round, planes);
        shape.Place(frame);
        return new MeatPart { Shape = shape, Frame = frame, Half = size / 2f, Round = round, Bone = bone, BoneOffset = boneOffset };
    }

    public MeatPart With(MeatShape shape) => new() { Shape = shape, Frame = Frame, Half = Half, Round = Round, Bone = Bone, BoneOffset = BoneOffset };

    // How the uncut animal is put together.
    public static List<MeatPart> Whole(MeatType type, float scale)
    {
        Vector3 size = type.WholeSize * scale;
        if (!type.WholeBird)
            return new List<MeatPart> { Make(size, type.Roundness, Transform3D.Identity, type.BoneRadius, new Vector2(-0.004f, 0.012f)) };

        // A dressed chicken on its back, legs towards +X. The sizes are parts of a 25 cm bird.
        float s = size.X / 0.25f;
        var parts = new List<MeatPart> { Make(new Vector3(0.155f, 0.092f, 0.115f) * s, 2.3f, new Transform3D(Basis.Identity, new Vector3(-0.02f, 0, 0) * s)) };
        foreach (float side in new[] { -1f, 1f })
        {
            Transform3D At(float x, float y, float z, float turn, float lift) =>
                new(new Basis(Vector3.Up, turn * side) * new Basis(Vector3.Back, lift), new Vector3(x, y, z * side) * s);
            parts.Add(Make(new Vector3(0.09f, 0.06f, 0.05f) * s, 2.2f, At(0.035f, -0.004f, 0.055f, 0.35f, 0.1f), 0.0045f * s, default, 44));
            parts.Add(Make(new Vector3(0.105f, 0.036f, 0.036f) * s, 2.3f, At(0.1f, 0.006f, 0.05f, 0.28f, 0.2f), 0.0042f * s, default, 36));
            parts.Add(Make(new Vector3(0.085f, 0.026f, 0.032f) * s, 2.3f, At(-0.045f, 0.006f, 0.056f, -0.35f, 0f), 0.0026f * s, default, 36));
        }
        return parts;
    }

    // Does the cut go through this part's bone?
    public bool BoneOnCut(Plane plane, Vector3 placeInWhole)
    {
        if (Bone <= 0f)
            return false;
        Vector3 along = Frame.Basis.X.Normalized();
        Vector3 start = Frame * new Vector3(0f, BoneOffset.X, BoneOffset.Y) - placeInWhole;
        float slope = plane.Normal.Dot(along);
        if (Mathf.Abs(slope) < 0.02f)
            return Mathf.Abs(plane.DistanceTo(start)) < Bone && Shape.Contains(start);
        return Shape.Contains(start - along * (plane.DistanceTo(start) / slope));
    }

    // Two parts hang together while they still overlap.
    public static bool Touch(MeatPart a, MeatPart b) => !Apart(a.Shape, b.Shape) && !Apart(b.Shape, a.Shape);

    private static bool Apart(MeatShape one, MeatShape other)
    {
        foreach (MeatShape.Face f in one.Faces)
        {
            Vector3 n = MeatShape.Normal(f);
            if (n == Vector3.Zero)
                continue;
            float edge = f.Points[0].Dot(n) - 0.0012f;
            bool allOutside = true;
            foreach (MeatShape.Face g in other.Faces)
            {
                foreach (Vector3 p in g.Points)
                    if (p.Dot(n) < edge) { allOutside = false; break; }
                if (!allOutside) break;
            }
            if (allOutside)
                return true;
        }
        return false;
    }

    // ---- Saving ----

    public Godot.Collections.Dictionary ToData()
    {
        var points = new List<Vector3>();
        var counts = new List<int>();
        foreach (MeatShape.Face f in Shape.Faces)
        {
            counts.Add(f.IsCut ? -f.Points.Count : f.Points.Count);
            points.AddRange(f.Points);
        }
        return new Godot.Collections.Dictionary
        {
            ["points"] = points.ToArray(), ["counts"] = counts.ToArray(), ["frame"] = Frame, ["half"] = Half, ["round"] = Round, ["bone"] = Bone, ["offset"] = BoneOffset,
        };
    }

    public static MeatPart FromData(Godot.Collections.Dictionary data)
    {
        var shape = new MeatShape();
        Vector3[] points = data["points"].AsVector3Array();
        int at = 0;
        foreach (int count in data["counts"].AsInt32Array())
        {
            var face = new MeatShape.Face { IsCut = count < 0 };
            for (int i = 0; i < Mathf.Abs(count); i++)
                face.Points.Add(points[at++]);
            shape.Faces.Add(face);
        }
        return new MeatPart
        {
            Shape = shape, Frame = data["frame"].AsTransform3D(), Half = data["half"].AsVector3(), Round = data["round"].AsSingle(),
            Bone = data["bone"].AsSingle(), BoneOffset = data["offset"].AsVector2(),
        };
    }
}
