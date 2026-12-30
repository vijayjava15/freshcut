using Godot;
using System;
using System.Collections.Generic;

// One person who wants meat. Knows how to walk, wait, talk and carry a parcel; the shop decides where they go.
public partial class Customer : StaticBody3D
{
    public MeatType Wants;
    public int Grams;
    public float Patience = 160f;     // seconds left before they give up
    public MeatPacket Pack;           // the ready pack they came for, if any
    public bool ToldPrice;
    public Regular Regular;           // a neighbour, or null for a stranger
    public bool Haggles, WantsWashed;
    public int Offer;                 // what they offer while bargaining, 0 = not bargaining
    public bool Arrived => _path.Count == 0 && _stay <= 0;

    private const float Speed = 1.5f;

    private readonly Queue<Vector3> _path = new();
    private Person _person;
    private Label3D _speech;
    private Action _then;
    private float _face;
    private double _stay;

    public override void _Ready()
    {
        _person = Regular == null ? Person.Make() : Person.Make(false, Regular.Seed, Regular.Woman);
        AddChild(_person);
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.3f, Height = 1.8f }, Position = Vector3.Up * 0.9f });
        _speech = new Label3D
        {
            Position = Vector3.Up * 1.98f, PixelSize = 0.0014f, FontSize = 52, OutlineSize = 16, OutlineModulate = new Color(0.05f, 0.05f, 0.05f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, Width = 700, AutowrapMode = TextServer.AutowrapMode.Word,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        AddChild(_speech);
    }

    public void Say(string text) => _speech.Text = text;

    // Walks through the points, turns to face the given angle, waits a moment, then does the next thing.
    public void Walk(float face, double stay, Action then, params Vector3[] points)
    {
        _path.Clear();
        foreach (Vector3 p in points)
            _path.Enqueue(p);
        _face = face;
        _stay = stay;
        _then = then;
    }

    public void Carry(Node3D parcel)
    {
        parcel.GetParent()?.RemoveChild(parcel);
        _person.RightArm.AddChild(parcel);
        parcel.Transform = parcel is MeatPacket
            ? new Transform3D(new Basis(Vector3.Right, 0.9f), new Vector3(-0.03f, -0.68f, 0.07f))
            : new Transform3D(Basis.Identity, new Vector3(0, -0.68f, 0.02f));
        _person.ArmStill = true;
    }

    // Changed their mind: gives the pack back.
    public MeatPacket PutBackPack()
    {
        MeatPacket pack = Pack;
        Pack = null;
        _person.ArmStill = false;
        return pack;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _person.Walking = _path.Count > 0;

        if (_path.Count > 0)
        {
            Vector3 flat = Position with { Y = 0 };
            Vector3 way = _path.Peek() - flat;
            float step = Speed * dt;
            if (way.Length() <= step)
            {
                flat = _path.Dequeue();
            }
            else
            {
                flat += way.Normalized() * step;
                TurnTo(Mathf.Atan2(way.X, way.Z), dt);
            }
            bool onRoad = flat.Z < -4f && flat.Z > -10f;
            Position = flat with { Y = Mathf.MoveToward(Position.Y, onRoad ? -0.1f : 0f, dt) };
            return;
        }

        TurnTo(_face, dt);
        if (_stay > 0)
        {
            _stay -= delta;
            return;
        }
        Action next = _then;
        _then = null;
        next?.Invoke();
    }

    private void TurnTo(float angle, float dt)
    {
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, angle, 1f - Mathf.Exp(-9f * dt)), 0);
    }
}
