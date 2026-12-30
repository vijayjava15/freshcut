using Godot;
using Ring = SmoothShape.Ring;

// A person's body: random looks, walking and breathing. Used by customers and the shopkeepers opposite.
public partial class Person : Node3D
{
    public bool Walking;
    public bool ArmStill;       // carrying something in the right hand
    public Node3D RightArm { get; private set; }

    private Node3D _body, _leftLeg, _rightLeg, _leftArm;
    private double _stride, _breath;
    private readonly RandomNumberGenerator _random = new();

    public override void _Process(double delta)
    {
        _breath += delta;
        _stride = Walking ? _stride + delta * 7.5 : 0;
        float swing = Walking ? Mathf.Sin((float)_stride) * 0.5f : 0f;
        float ease = 1f - Mathf.Exp(-12f * (float)delta);
        Swing(_leftLeg, swing, ease);
        Swing(_rightLeg, -swing, ease);
        Swing(_leftArm, -swing * 0.7f, ease);
        Swing(RightArm, ArmStill ? 0f : swing * 0.7f, ease);
        _body.Position = Vector3.Up * (Walking ? Mathf.Abs(Mathf.Cos((float)_stride)) * 0.02f : Mathf.Sin((float)_breath * 1.6f) * 0.003f);
    }

    private static void Swing(Node3D limb, float angle, float ease) => limb.Rotation = new Vector3(Mathf.Lerp(limb.Rotation.X, angle, ease), 0, limb.Rotation.Z);

    private static Ring R(float x, float y, float z, float wide, float deep = -1f) => new(new Vector3(x, y, z), wide, deep < 0f ? wide : deep);

    private static StandardMaterial3D Paint(Color colour, float rough = 0.8f) => new() { AlbedoColor = colour, Roughness = rough };

    private T Pick<T>(params T[] options) => options[_random.RandiRange(0, options.Length - 1)];

    // The same seed always gives the same face.
    public static Person Make(bool butcher = false, int seed = 0, bool? woman = null)
    {
        var person = new Person { Name = "Person" };
        if (seed != 0) person._random.Seed = (ulong)seed;
        else person._random.Randomize();
        person.Build(butcher, woman);
        return person;
    }

    private void Build(bool butcher, bool? isWoman)
    {
        _body = new Node3D();
        AddChild(_body);

        bool woman = !butcher && (isWoman ?? _random.Randf() < 0.5f);
        var skin = Paint(Pick(new Color(0.5f, 0.31f, 0.2f), new Color(0.6f, 0.4f, 0.27f), new Color(0.4f, 0.24f, 0.15f)), 0.6f);
        var hair = Paint(Pick(new Color(0.025f, 0.02f, 0.02f), new Color(0.05f, 0.035f, 0.03f), new Color(0.32f, 0.31f, 0.3f)), 0.5f);
        var top = Paint(woman
            ? Pick(new Color(0.62f, 0.1f, 0.3f), new Color(0.08f, 0.4f, 0.36f), new Color(0.72f, 0.4f, 0.08f), new Color(0.32f, 0.15f, 0.5f))
            : Pick(new Color(0.75f, 0.77f, 0.8f), new Color(0.18f, 0.32f, 0.55f), new Color(0.5f, 0.6f, 0.42f), new Color(0.6f, 0.35f, 0.25f)));
        var lower = Paint(woman ? top.AlbedoColor.Darkened(0.35f) : Pick(new Color(0.12f, 0.12f, 0.15f), new Color(0.2f, 0.18f, 0.15f)));
        var white = Paint(new Color(0.92f, 0.9f, 0.87f), 0.3f);
        var dark = Paint(new Color(0.03f, 0.02f, 0.02f), 0.3f);
        _body.Scale = Vector3.One * (woman ? 0.95f : 1.02f);

        // The shirt or kurta hangs over the trousers, so the legs stay hidden under it.
        float shoulder = woman ? 0.165f : 0.195f, waist = woman ? 0.145f : 0.165f, hip = woman ? 0.2f : 0.19f;
        float hem = woman ? 0.58f : 0.8f;
        Add(_body, top, new[] { R(0, hem - 0.004f, 0, 0.02f), R(0, hem, 0, hip * (woman ? 1.12f : 1f), 0.15f), R(0, 0.92f, 0, hip, 0.148f), R(0, 1.08f, 0.005f, waist, 0.128f), R(0, 1.27f, 0.01f, shoulder * 0.95f, 0.128f), R(0, 1.39f, 0, shoulder * 0.86f, 0.095f), R(0, 1.45f, -0.005f, 0.085f, 0.07f) });
        if (butcher)
            Add(_body, white, new[] { R(0, 0.62f, 0.085f, 0.17f, 0.085f), R(0, 0.95f, 0.075f, 0.165f, 0.09f), R(0, 1.3f, 0.06f, 0.12f, 0.09f) });
        Add(_body, skin, new[] { R(0, 1.42f, -0.005f, 0.056f), R(0, 1.54f, 0.005f, 0.052f) });
        Add(_body, skin, new[] { R(0, 1.515f, 0.03f, 0.044f, 0.046f), R(0, 1.555f, 0.02f, 0.064f, 0.075f), R(0, 1.62f, 0.008f, 0.075f, 0.092f), R(0, 1.69f, 0, 0.074f, 0.092f), R(0, 1.735f, -0.005f, 0.05f, 0.065f) });

        Add(_body, hair, new[] { R(0, 1.6f, -0.045f, 0.068f, 0.06f), R(0, 1.67f, -0.022f, 0.082f, 0.086f), R(0, 1.725f, -0.012f, 0.077f, 0.088f), R(0, 1.76f, -0.01f, 0.05f, 0.06f) });
        if (woman)
            Add(_body, hair, new[] { R(0, 1.62f, -0.1f, 0.03f), R(0, 1.45f, -0.125f, 0.032f, 0.025f), R(0, 1.2f, -0.145f, 0.024f), R(0, 1.05f, -0.15f, 0.01f) });

        foreach (float side in new[] { -1f, 1f })
        {
            Ball(white, new Vector3(0.028f * side, 1.632f, 0.09f), new Vector3(0.0125f, 0.0075f, 0.007f));
            Ball(dark, new Vector3(0.028f * side, 1.632f, 0.0955f), new Vector3(0.007f, 0.007f, 0.004f));
            Ball(hair, new Vector3(0.029f * side, 1.654f, 0.091f), new Vector3(0.018f, 0.0035f, 0.006f));
            Ball(skin, new Vector3(0.077f * side, 1.62f, -0.002f), new Vector3(0.01f, 0.024f, 0.016f));
        }
        Add(_body, skin, new[] { R(0, 1.632f, 0.092f, 0.007f, 0.006f), R(0, 1.606f, 0.103f, 0.0115f, 0.01f) });
        Ball(Paint(skin.AlbedoColor.Lerp(new Color(0.55f, 0.15f, 0.15f), 0.35f), 0.5f), new Vector3(0, 1.572f, 0.091f), new Vector3(0.021f, 0.0055f, 0.007f));
        if (!woman && _random.Randf() < 0.7f)
            Ball(hair, new Vector3(0, 1.585f, 0.095f), new Vector3(0.026f, 0.0065f, 0.007f));
        if (woman)
            Ball(Paint(new Color(0.7f, 0.02f, 0.05f), 0.4f), new Vector3(0, 1.662f, 0.0945f), new Vector3(0.0045f, 0.0045f, 0.002f));

        _leftArm = Arm(-1f, shoulder, top, skin);
        RightArm = Arm(1f, shoulder, top, skin);
        _leftLeg = Leg(-1f, lower, dark);
        _rightLeg = Leg(1f, lower, dark);
    }

    private Node3D Arm(float side, float shoulder, Material sleeve, Material skin)
    {
        var arm = new Node3D { Position = new Vector3(shoulder * side, 1.375f, 0), Rotation = new Vector3(0, 0, 0.12f * side) };
        _body.AddChild(arm);
        Add(arm, sleeve, new[] { R(0, 0, 0, 0.054f), R(0, -0.12f, 0, 0.052f), R(0, -0.24f, 0, 0.049f), R(0, -0.244f, 0, 0.02f) });
        Add(arm, skin, new[] { R(0, -0.2f, 0, 0.038f), R(0, -0.3f, 0.005f, 0.035f), R(0, -0.42f, 0.015f, 0.033f), R(0, -0.52f, 0.025f, 0.023f), R(0, -0.58f, 0.03f, 0.022f, 0.036f), R(0, -0.65f, 0.035f, 0.016f, 0.03f) });
        return arm;
    }

    private Node3D Leg(float side, Material cloth, Material shoe)
    {
        var leg = new Node3D { Position = new Vector3(0.08f * side, 0.9f, 0) };
        _body.AddChild(leg);
        Add(leg, cloth, new[] { R(0, -0.02f, 0, 0.074f, 0.082f), R(0, -0.22f, 0, 0.07f), R(0, -0.45f, 0.005f, 0.06f), R(0, -0.82f, 0, 0.052f) });
        Add(leg, shoe, new[] { R(0, -0.86f, -0.05f, 0.042f, 0.035f), R(0, -0.865f, 0.1f, 0.045f, 0.03f) });
        return leg;
    }

    private static void Add(Node3D parent, Material material, Ring[] limb) => parent.AddChild(new MeshInstance3D { Mesh = SmoothShape.Build(material, limb) });

    private void Ball(Material material, Vector3 place, Vector3 size) => _body.AddChild(new MeshInstance3D
    {
        Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 16, Rings = 8, Material = material },
        Position = place,
        Scale = size,
    });
}
