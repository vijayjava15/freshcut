using Godot;
using System.Collections.Generic;

// Builds smooth, limb-like meshes from a line of rings: used for hanging meat and for people.
public static class SmoothShape
{
    public readonly record struct Ring(Vector3 Centre, float Wide, float Deep);

    private const int Around = 14, Between = 4;

    // One mesh made of several limbs. The UVs carry the position, as the meat shader expects.
    public static ArrayMesh Build(Material material, params Ring[][] limbs)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        int start = 0;
        foreach (Ring[] limb in limbs)
            start += AddLimb(tool, Refine(limb), start);
        tool.GenerateNormals();
        tool.SetMaterial(material);
        return tool.Commit();
    }

    public static Ring[] Mirror(Ring[] limb)
    {
        var other = new Ring[limb.Length];
        for (int i = 0; i < limb.Length; i++)
            other[i] = limb[i] with { Centre = limb[i].Centre * new Vector3(-1, 1, 1) };
        return other;
    }

    // Adds in-between rings on a soft curve and closes both ends to a round tip.
    private static List<Ring> Refine(Ring[] r)
    {
        var list = new List<Ring>();
        Vector3 startOut = (r[0].Centre - r[1].Centre).Normalized();
        Vector3 endOut = (r[^1].Centre - r[^2].Centre).Normalized();
        Cap(list, r[0], startOut, true);
        for (int i = 0; i < r.Length - 1; i++)
        {
            Ring a = r[Mathf.Max(i - 1, 0)], b = r[i], c = r[i + 1], d = r[Mathf.Min(i + 2, r.Length - 1)];
            for (int s = 0; s < Between; s++)
            {
                float t = s / (float)Between;
                list.Add(new Ring(b.Centre.CubicInterpolate(c.Centre, a.Centre, d.Centre, t),
                    Mathf.CubicInterpolate(b.Wide, c.Wide, a.Wide, d.Wide, t),
                    Mathf.CubicInterpolate(b.Deep, c.Deep, a.Deep, d.Deep, t)));
            }
        }
        list.Add(r[^1]);
        Cap(list, r[^1], endOut, false);
        return list;
    }

    private static void Cap(List<Ring> list, Ring ring, Vector3 outward, bool first)
    {
        float reach = Mathf.Min(ring.Wide, ring.Deep) * 0.8f;
        float[] steps = first ? new[] { 1f, 0.9f, 0.55f } : new[] { 0.55f, 0.9f, 1f };
        foreach (float t in steps)
        {
            float size = Mathf.Max(0.03f, Mathf.Sqrt(1f - t * t));
            list.Add(new Ring(ring.Centre + outward * reach * t, ring.Wide * size, ring.Deep * size));
        }
    }

    private static int AddLimb(SurfaceTool tool, List<Ring> rings, int start)
    {
        for (int i = 0; i < rings.Count; i++)
        {
            Vector3 along = (rings[Mathf.Min(i + 1, rings.Count - 1)].Centre - rings[Mathf.Max(i - 1, 0)].Centre).Normalized();
            Vector3 deep = along.Cross(Mathf.Abs(along.X) > 0.9f ? Vector3.Up : Vector3.Right).Normalized();
            Vector3 wide = deep.Cross(along).Normalized();
            for (int k = 0; k <= Around; k++)
            {
                float turn = Mathf.Tau * (k % Around) / Around;
                Vector3 p = rings[i].Centre + wide * Mathf.Cos(turn) * rings[i].Wide + deep * Mathf.Sin(turn) * rings[i].Deep;
                tool.SetUV(new Vector2(p.Y, p.X)); // grain runs up and down
                tool.SetUV2(new Vector2(p.Z, 0f));
                tool.SetSmoothGroup(0);
                tool.AddVertex(p);
            }
        }
        const int row = Around + 1;
        for (int i = 0; i < rings.Count - 1; i++)
            for (int k = 0; k < Around; k++)
            {
                int a = start + i * row + k, b = a + 1, c = a + row, d = c + 1;
                foreach (int index in new[] { a, b, c, b, d, c })
                    tool.AddIndex(index);
            }
        return rings.Count * row;
    }
}
