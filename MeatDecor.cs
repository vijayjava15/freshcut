using Godot;
using System.Collections.Generic;

// Meat that is only for show (trays, piles) and the packed parcel. Meshes are made once and reused.
public static class MeatDecor
{
    private const int Variants = 5;
    private static readonly Dictionary<(string, bool), List<(ArrayMesh Mesh, Vector3 Size)>> Made = new();

    // A pile of whole pieces (pieceScale 1) or cut chunks (smaller) spread over an area, in layers.
    public static List<Node3D> Pile(Node3D parent, MeatType type, Vector2 area, int count, float pieceScale, RandomNumberGenerator random)
    {
        bool chunks = pieceScale < 0.99f;
        var models = Models(type, chunks);
        Vector3 one = type.WholeSize * (chunks ? 0.42f : 1f);
        float cellX = one.X * 0.82f, cellZ = (chunks ? one.X : one.Z) * 0.85f;
        int columns = Mathf.Max(1, Mathf.FloorToInt(area.X / cellX)), rows = Mathf.Max(1, Mathf.FloorToInt(area.Y / cellZ));

        var nodes = new List<Node3D>();
        int layer = 0;
        while (nodes.Count < count)
        {
            // Every layer is a little smaller than the one below, so it looks heaped.
            int c = Mathf.Max(1, columns - layer), r = Mathf.Max(1, rows - layer);
            for (int i = 0; i < c * r && nodes.Count < count; i++)
            {
                (ArrayMesh mesh, Vector3 size) = models[random.RandiRange(0, models.Count - 1)];
                float x = (i % c - (c - 1) / 2f) * area.X / columns + random.RandfRange(-0.012f, 0.012f);
                float z = (i / c - (r - 1) / 2f) * area.Y / rows + random.RandfRange(-0.012f, 0.012f);
                float turn = chunks ? random.Randf() * Mathf.Tau : random.RandfRange(-0.25f, 0.25f);
                float tip = chunks ? random.RandfRange(-0.5f, 0.5f) : random.RandfRange(-0.08f, 0.08f);
                var node = new MeshInstance3D
                {
                    Mesh = mesh,
                    Basis = new Basis(Vector3.Up, turn) * new Basis(Vector3.Right, tip),
                    Position = new Vector3(x, one.Y * (0.45f + layer * 0.72f), z),
                };
                parent.AddChild(node);
                nodes.Add(node);
            }
            layer++;
        }
        return nodes;
    }

    private static List<(ArrayMesh, Vector3)> Models(MeatType type, bool chunks)
    {
        if (Made.TryGetValue((type.DisplayName, chunks), out var ready))
            return ready;

        var random = new RandomNumberGenerator { Seed = 11 };
        var list = new List<(ArrayMesh, Vector3)>();
        Vector3 size = type.WholeSize;
        Material outside = type.MakeMaterial(false, size), inside = type.MakeMaterial(true, size);
        for (int i = 0; i < Variants; i++)
        {
            if (!chunks)
            {
                list.Add((MeatPiece.MakeMesh(MeatPart.Whole(type, 1f), Vector3.Zero, outside, inside), size));
                continue;
            }
            // Cut a chunk out of a whole piece with the same logic the player's knife uses.
            MeatPart part = MeatPart.Make(size, type.Roundness, Transform3D.Identity, type.BoneRadius, new Vector2(-0.004f, 0.012f));
            MeatShape shape = part.Shape;
            var centre = new Vector3(random.RandfRange(-0.28f, 0.28f) * size.X, 0f, random.RandfRange(-0.22f, 0.22f) * size.Z);
            float half = size.X * 0.2f;
            foreach (Vector3 n in new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward })
            {
                Vector3 lean = (n + new Vector3(random.RandfRange(-0.25f, 0.25f), random.RandfRange(-0.2f, 0.2f), random.RandfRange(-0.25f, 0.25f))).Normalized();
                shape.Split(new Plane(lean, centre + n * half * random.RandfRange(0.8f, 1.15f)), out shape, out _);
            }
            shape.Measure(out centre);
            shape.Move(-centre);
            list.Add((MeatPiece.MakeMesh(new List<MeatPart> { part.With(shape) }, centre, outside, inside), size));
        }
        Made[(type.DisplayName, chunks)] = list;
        return list;
    }

    // A tied polythene cover with the meat inside.
    public static Node3D Parcel(float kg)
    {
        float r = 0.075f * Mathf.Pow(Mathf.Max(kg, 0.2f), 1f / 3f) + 0.01f;
        var plastic = new StandardMaterial3D { AlbedoColor = new Color(0.045f, 0.045f, 0.055f), Roughness = 0.22f, MetallicSpecular = 0.7f };
        SmoothShape.Ring R(float y, float w) => new(new Vector3(0, y, 0), w, w * 0.8f);
        var bag = SmoothShape.Build(plastic,
            new[] { R(-r, r * 0.7f), R(-r * 0.5f, r * 1.1f), R(r * 0.1f, r), R(r * 0.65f, r * 0.45f), R(r * 0.9f, r * 0.14f), R(r * 1.15f, r * 0.2f), R(r * 1.7f, r * 0.42f) });
        var parcel = new Node3D { Name = "Parcel" };
        parcel.AddChild(new MeshInstance3D { Mesh = bag });
        return parcel;
    }
}
