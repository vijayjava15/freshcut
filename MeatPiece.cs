using Godot;
using System.Collections.Generic;
using System.Linq;

// One physical piece of meat. Cutting it replaces it with new pieces, each with its own real weight.
public partial class MeatPiece : RigidBody3D
{
    [Export] public MeatType Type;

    private Material _outside, _cutFace;
    private List<MeatPart> _parts;
    private Vector3 _placeInWhole; // where this piece's centre was in the uncut whole

    public float WeightKg => Mass;
    public int Age { get; private set; }     // nights since the vendor brought it
    public bool Washed;
    public bool OnScale;                     // set by the scale; meat on the tray cannot be cut
    public bool Held { get; private set; }

    // ---- Making pieces ----

    // A whole, uncut piece, as it comes out of storage. Every one is a slightly different size.
    public static MeatPiece Whole(MeatType type, float scale = 1f, int age = 0)
    {
        MeatPiece piece = New(type, type.MakeMaterial(false, type.WholeSize * scale, age), type.MakeMaterial(true, type.WholeSize * scale, age), age);
        piece.Build(MeatPart.Whole(type, scale), Vector3.Zero);
        return piece;
    }

    private static MeatPiece New(MeatType type, Material outside, Material cutFace, int age)
    {
        var piece = new MeatPiece
        {
            Type = type, Age = age, _outside = outside, _cutFace = cutFace,
            PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.8f }, ContinuousCd = true,
        };
        piece.AddChild(new MeshInstance3D { Name = "Mesh" });
        return piece;
    }

    // Moves the origin to the middle of the meat, so it falls and rolls naturally. Returns that middle.
    private Vector3 Build(List<MeatPart> parts, Vector3 placeInWhole)
    {
        float volume = 0f;
        Vector3 centre = Vector3.Zero;
        foreach (MeatPart part in parts)
        {
            float v = part.Shape.Measure(out Vector3 c);
            volume += v;
            centre += c * v;
        }
        centre /= volume;
        _parts = parts;
        _placeInWhole = placeInWhole + centre;
        Mass = Mathf.Max(volume * Type.Density, 0.001f);
        foreach (MeatPart part in parts)
        {
            part.Shape.Move(-centre);
            var corners = new HashSet<Vector3>();
            foreach (MeatShape.Face f in part.Shape.Faces)
                corners.UnionWith(f.Points);
            AddChild(new CollisionShape3D { Shape = new ConvexPolygonShape3D { Points = corners.ToArray() } });
        }
        GetNode<MeshInstance3D>("Mesh").Mesh = MakeMesh(parts, _placeInWhole, _outside, _cutFace);
        return centre;
    }

    // Picked up: no physics, follows the hand. Put down: falls and rests again.
    public void SetHeld(bool held)
    {
        Held = held;
        OnScale = false;
        Freeze = held;
        CollisionLayer = held ? 0u : 1u;
        CollisionMask = held ? 0u : 1u;
        LinearVelocity = AngularVelocity = Vector3.Zero;
    }

    public void GetOlder(int nights = 1)
    {
        Age += nights;
        (_outside as ShaderMaterial)?.SetShaderParameter("age", (float)Age);
        (_cutFace as ShaderMaterial)?.SetShaderParameter("age", (float)Age);
    }

    // ---- Measuring ----

    private IEnumerable<Vector3> Points()
    {
        foreach (MeatPart part in _parts)
            foreach (MeatShape.Face f in part.Shape.Faces)
                foreach (Vector3 p in f.Points)
                    yield return p;
    }

    // Lowest and highest corner above the piece's centre when it lies the way it was cut.
    public (float Low, float High) HeightRange()
    {
        float low = float.MaxValue, high = float.MinValue;
        foreach (Vector3 p in Points())
        {
            low = Mathf.Min(low, p.Y);
            high = Mathf.Max(high, p.Y);
        }
        return (low, high);
    }

    // How far the meat goes on each side of a cut: behind it and in front of it.
    public (float Behind, float Front) Reach(Plane worldPlane)
    {
        Plane plane = ToLocal(worldPlane);
        float behind = 0f, front = 0f;
        foreach (Vector3 p in Points())
        {
            float d = plane.DistanceTo(p);
            behind = Mathf.Max(behind, -d);
            front = Mathf.Max(front, d);
        }
        return (behind, front);
    }

    public List<List<Vector3>> CutOutline(Plane worldPlane)
    {
        Plane plane = ToLocal(worldPlane);
        var loops = new List<List<Vector3>>();
        foreach (MeatPart part in _parts)
        {
            List<Vector3> loop = part.Shape.Outline(plane);
            if (loop.Count >= 3)
                loops.Add(loop.ConvertAll(p => GlobalTransform * p));
        }
        return loops;
    }

    public bool BoneOnCut(Plane worldPlane)
    {
        Plane plane = ToLocal(worldPlane);
        return _parts.Exists(p => p.BoneOnCut(plane, _placeInWhole));
    }

    // ---- Cutting ----

    // Returns the new pieces, or null if one side would be too small.
    // One cut through a chicken can free several pieces at once, for example both wing tips.
    public List<MeatPiece> Cut(Plane worldPlane, float smallestKg)
    {
        Plane plane = ToLocal(worldPlane);
        var behind = new List<MeatPart>();
        var front = new List<MeatPart>();
        float behindVolume = 0f, frontVolume = 0f;
        foreach (MeatPart part in _parts)
        {
            part.Shape.Split(plane, out MeatShape b, out MeatShape f);
            float bv = b.Measure(out _), fv = f.Measure(out _);
            if (bv > 1e-8f) { behind.Add(part.With(b)); behindVolume += bv; }
            if (fv > 1e-8f) { front.Add(part.With(f)); frontVolume += fv; }
        }
        if (Mathf.Min(behindVolume, frontVolume) * Type.Density < smallestKg)
            return null;

        // A thin slice does not stay standing: it tips over and lies flat, ready to be trimmed.
        (float thickBehind, float thickFront) = Reach(worldPlane);
        (float low, float high) = HeightRange();
        bool falls = _parts.Count == 1 && Mathf.Min(thickBehind, thickFront) < (high - low) * 0.6f && high - low > 0.04f;

        var pieces = new List<MeatPiece>();
        foreach (List<MeatPart> group in Groups(behind))
            pieces.Add(Spawn(group, -worldPlane.Normal, falls && thickBehind < thickFront));
        foreach (List<MeatPart> group in Groups(front))
            pieces.Add(Spawn(group, worldPlane.Normal, falls && thickFront <= thickBehind));
        QueueFree();
        return pieces;
    }

    private static List<List<MeatPart>> Groups(List<MeatPart> parts)
    {
        var groups = new List<List<MeatPart>>();
        var left = new List<MeatPart>(parts);
        while (left.Count > 0)
        {
            var group = new List<MeatPart> { left[0] };
            left.RemoveAt(0);
            for (int i = 0; i < group.Count; i++)
                for (int k = left.Count - 1; k >= 0; k--)
                    if (MeatPart.Touch(group[i], left[k]))
                    {
                        group.Add(left[k]);
                        left.RemoveAt(k);
                    }
            groups.Add(group);
        }
        return groups;
    }

    private MeatPiece Spawn(List<MeatPart> parts, Vector3 outward, bool falls)
    {
        MeatPiece piece = New(Type, _outside, _cutFace, Age);
        Vector3 centre = piece.Build(parts, _placeInWhole);
        piece.Washed = Washed;
        piece.Transform = Transform.TranslatedLocal(centre);
        piece.LinearVelocity = LinearVelocity + outward * Type.PushApart;
        if (falls)
            piece.AngularVelocity = Vector3.Up.Cross(outward) * 4.5f;
        GetParent().AddChild(piece);
        return piece;
    }

    private Plane ToLocal(Plane world)
    {
        Vector3 normal = GlobalBasis.Inverse() * world.Normal;
        Vector3 point = GlobalTransform.AffineInverse() * (world.Normal * world.D);
        return new Plane(normal.Normalized(), point);
    }

    // ---- Drawing (also used for the display meat in the trays) ----

    public static ArrayMesh MakeMesh(List<MeatPart> parts, Vector3 placeInWhole, Material outside, Material cutFace)
    {
        var mesh = new ArrayMesh();
        AddSurface(mesh, parts, placeInWhole, false, outside);
        AddSurface(mesh, parts, placeInWhole, true, cutFace);
        return mesh;
    }

    private static void AddSurface(ArrayMesh mesh, List<MeatPart> parts, Vector3 offset, bool cutFaces, Material material)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetCustomFormat(0, SurfaceTool.CustomFormat.RgFloat);
        bool any = false;

        foreach (MeatPart part in parts)
        {
            Transform3D toPart = part.Frame.AffineInverse();
            foreach (MeatShape.Face f in part.Shape.Faces)
            {
                if (f.IsCut != cutFaces || f.Points.Count < 3)
                    continue;
                any = true;
                Vector3 flat = MeatShape.Normal(f);
                for (int i = 1; i < f.Points.Count - 1; i++)
                {
                    // Godot draws clockwise triangles as the front side.
                    AddCorner(tool, part, toPart, offset, f.Points[0], flat, cutFaces);
                    AddCorner(tool, part, toPart, offset, f.Points[i + 1], flat, cutFaces);
                    AddCorner(tool, part, toPart, offset, f.Points[i], flat, cutFaces);
                }
            }
        }
        if (!any)
            return;
        tool.SetMaterial(material);
        tool.Commit(mesh);
    }

    // The UV sets carry the position in the uncut whole, so the meat pattern stays in place through every cut.
    private static void AddCorner(SurfaceTool tool, MeatPart part, Transform3D toPart, Vector3 offset, Vector3 point, Vector3 flat, bool cut)
    {
        Vector3 place = offset + point;
        Vector3 inPart = toPart * place;
        Vector3 normal = flat;
        if (!cut) // smooth, rounded shading on the natural surface
        {
            Vector3 s = inPart / part.Half;
            Vector3 a = s.Abs();
            var slope = new Vector3(Mathf.Pow(a.X, part.Round - 1f) * Mathf.Sign(s.X), Mathf.Pow(a.Y, part.Round - 1f) * Mathf.Sign(s.Y), Mathf.Pow(a.Z, part.Round - 1f) * Mathf.Sign(s.Z)) / part.Half;
            normal = (part.Frame.Basis * slope.Normalized() + flat * 0.1f).Normalized();
        }
        Vector2 bone = part.Bone > 0f ? new Vector2(inPart.Y - part.BoneOffset.X, inPart.Z - part.BoneOffset.Y) / part.Bone : new Vector2(99f, 99f);
        tool.SetCustom(0, new Color(bone.X, bone.Y, 0f, 0f));
        tool.SetNormal(normal);
        tool.SetUV(new Vector2(place.X, place.Y));
        tool.SetUV2(new Vector2(place.Z, 0f));
        tool.AddVertex(point);
    }

    // ---- Saving ----

    public Godot.Collections.Dictionary ToData()
    {
        var parts = new Godot.Collections.Array();
        foreach (MeatPart part in _parts)
            parts.Add(part.ToData());
        return new Godot.Collections.Dictionary { ["parts"] = parts, ["place"] = _placeInWhole, ["age"] = Age, ["washed"] = Washed };
    }

    public static MeatPiece FromData(MeatType type, Godot.Collections.Dictionary data)
    {
        int age = data["age"].AsInt32();
        MeatPiece piece = New(type, type.MakeMaterial(false, type.WholeSize, age), type.MakeMaterial(true, type.WholeSize, age), age);
        var parts = new List<MeatPart>();
        foreach (Variant part in data["parts"].AsGodotArray())
            parts.Add(MeatPart.FromData(part.AsGodotDictionary()));
        piece.Build(parts, data["place"].AsVector3());
        piece.Washed = data["washed"].AsBool();
        return piece;
    }
}
