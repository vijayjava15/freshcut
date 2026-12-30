using Godot;

// One of the butcher's own arms: blue glove, white coat sleeve, with a real shoulder and elbow.
// You only say where the hand should be; the elbow bends by itself.
public partial class GloveArm : Node3D
{
    private const float UpperLength = 0.29f, ForeLength = 0.25f;

    private Node3D _hand, _cuff, _fore, _upper;
    private Node3D _wristBend;
    private Vector3 _wristInHand, _wristAxis;
    private float _side;

    private static readonly StandardMaterial3D Glove = new()
    {
        AlbedoColor = new Color(0.035f, 0.19f, 0.52f), Roughness = 0.42f, MetallicSpecular = 0.45f,
    };
    private static readonly StandardMaterial3D Coat = new() { AlbedoColor = new Color(0.74f, 0.75f, 0.74f), Roughness = 0.95f, MetallicSpecular = 0.2f };

    // Right: closed around a handle that lies along Z. Left: open, palm down, fingers towards -Z.
    public static GloveArm Make(bool right)
    {
        var arm = new GloveArm { TopLevel = true, _side = right ? 1f : -1f };
        arm._wristInHand = right ? new Vector3(0.066f, 0.005f, 0.096f) : new Vector3(0f, 0.021f, 0.106f);
        arm._wristAxis = (right ? new Vector3(0.012f, -0.006f, 0.026f) : new Vector3(0f, 0.001f, 0.028f)).Normalized();
        arm._hand = arm.Part(right ? "hand_grip" : "hand_open", Glove);
        arm._fore = arm.Part("sleeve_fore", Coat);
        arm._upper = arm.Part("sleeve_upper", Coat);
        SmoothShape.Ring R(float z, float r) => new(new Vector3(0, 0, z), r, r * 0.95f);
        arm._wristBend = new MeshInstance3D { Mesh = SmoothShape.Build(Glove, new[] { R(-0.014f, 0.0232f), R(0.008f, 0.0246f), R(0.03f, 0.0252f) }) };
        arm._cuff = new MeshInstance3D { Mesh = SmoothShape.Build(Glove, new[] { R(-0.006f, 0.0246f), R(0.02f, 0.0268f), R(0.05f, 0.03f), R(0.056f, 0.0322f), R(0.062f, 0.03f) }) };
        arm.AddChild(arm._wristBend);
        arm.AddChild(arm._cuff);
        return arm;
    }

    private Node3D Part(string mesh, Material material)
    {
        var part = new MeshInstance3D { Mesh = GD.Load<Mesh>($"res://{mesh}.obj"), MaterialOverride = material };
        AddChild(part);
        return part;
    }

    // body: where the butcher stands and which way he faces (not where he looks).
    public void Pose(Transform3D hand, Transform3D body)
    {
        hand = hand.Orthonormalized();
        _hand.GlobalTransform = hand;
        Vector3 wrist = hand * _wristInHand;
        Vector3 axis = hand.Basis * _wristAxis;
        Vector3 shoulder = body * new Vector3(0.19f * _side, 1.36f, 0.14f);
        Vector3 bendTowards = body.Basis * new Vector3(0.7f * _side, -1f, 0.2f);

        // The wrist turns halfway between the hand and the forearm, so it never looks broken.
        Vector3 elbow = Elbow(shoulder, wrist, bendTowards);
        Vector3 half = (axis + (elbow - wrist).Normalized()).Normalized();
        _wristBend.GlobalTransform = Along(wrist, half, body.Basis.X);
        wrist += half * 0.028f;

        elbow = Elbow(shoulder, wrist, bendTowards);
        Vector3 back = (elbow - wrist).Normalized(), up = shoulder - elbow;
        _cuff.GlobalTransform = Along(wrist, back, body.Basis.X);
        _fore.GlobalTransform = Along(wrist + back * 0.04f, back, body.Basis.X, (elbow - wrist).Length() / (ForeLength + 0.04f));
        _upper.GlobalTransform = Along(elbow - up.Normalized() * 0.015f, up.Normalized(), body.Basis.X, (up.Length() + 0.1f) / 0.34f);
    }

    private static Vector3 Elbow(Vector3 shoulder, Vector3 wrist, Vector3 bendTowards)
    {
        Vector3 line = wrist - shoulder;
        // Far things: leaning forward is shown as a slightly longer arm, always joined to the body.
        float stretch = Mathf.Max(1f, line.Length() / ((UpperLength + ForeLength + 0.04f) * 0.985f));
        float a = UpperLength * stretch, b = (ForeLength + 0.04f) * stretch;
        float d = Mathf.Max(line.Length(), Mathf.Abs(a - b) + 0.01f);
        Vector3 dir = line.Normalized();
        float along = (a * a - b * b + d * d) / (2f * d);
        float out_ = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        Vector3 bend = (bendTowards - dir * bendTowards.Dot(dir)).Normalized();
        return shoulder + dir * along + bend * out_;
    }

    private static Transform3D Along(Vector3 start, Vector3 dir, Vector3 right, float stretch = 1f)
    {
        Vector3 y = dir.Cross(right).Normalized();
        return new Transform3D(new Basis(y.Cross(dir), y, dir * stretch), start);
    }
}
