using Godot;
using System.Collections.Generic;

// The knife work of a real meat department:
//   Long slice - big pieces. Hold left click and pull the knife towards you, again and again. The pull does the cutting.
//   Draw cut   - boneless slices. One click: tip down at the far edge, one smooth pull through to the heel.
//   Trim       - the same pull, run along the edge of a flat slice to take off a thin strip of fat.
//   Chop       - the cleaver: straight down, through bone too.
// Three knives (keys 1, 2, 3): the slicer, the cleaver and the small knife, each with its own job.
// It also remembers the last slice, so the next one can be cut to the same thickness.
public partial class Knife : Node3D
{
    private enum State { Aiming, Slicing, Sliced, Cutting }
    private enum Kind { Slicer, Cleaver, Small }
    private enum Technique { LongSlice, DrawCut, Trim, Chop }

    [Export] public float Reach = 1.7f;           // metres from the eyes
    [Export] public float TurnSpeed = 90f;        // degrees per second while holding Q or E
    [Export] public float WheelStep = 5f;         // degrees per wheel click
    [Export] public float HoverHeight = 0.05f;    // metres above the meat
    [Export] public float StrokeLength = 0.09f;   // metres the knife can slide each way
    [Export] public float StrokeSpeed = 0.0007f;  // metres per pixel of mouse movement

    private static readonly Color AimColour = new(1f, 0.95f, 0.35f);
    private static readonly Color EvenColour = new(0.35f, 1f, 0.45f);
    private static readonly Color OpenColour = new(0.16f, 0.01f, 0.01f);
    private const float HandleDistance = 0.235f;  // from the middle of the blade back to the hand

    private Camera3D _camera;
    private Node3D _model;
    private Hands _hands;
    private readonly HandMotion _motion = new();
    private Transform3D _work;        // where the knife should be while working on meat
    private float _workLeft;          // the knife stays on the job a moment after the last cut
    private double _sway;
    private ImmediateMesh _line;
    private CollisionObject3D _player;

    // Per knife: name, blade model, middle of the blade, tip (where it rests when tilted), smallest piece in kg.
    private static readonly (string Name, string Mesh, float Mid, float Tip, float Smallest)[] Knives =
    {
        ("Slicer", "knife_blade", 0f, -0.13f, 0.02f),
        ("Cleaver", "blade_cleaver", 0.07f, -0.01f, 0.03f),
        ("Small knife", "blade_small", 0.095f, 0.03f, 0.005f),
    };
    private Kind _kind = Kind.Slicer;
    private MeshInstance3D _blade;
    private ShopGame _shop;
    private bool _bone;               // this cut would go through hard bone

    private State _state = State.Aiming;
    private MeatPiece _target;
    private Plane _cut;
    private Vector3 _middle;          // middle of the cut, seen from above
    private List<List<Vector3>> _outline = new();
    private float _bladeAngle;
    private float _top, _bottom, _length;
    private float _thickness, _lastThickness; // of the slice this cut would make, and of the last one made
    private bool _even;

    private float _slide, _slideGoal; // where the knife is along its stroke
    private bool _pulling;
    private float _depth;             // 0 = resting on top, 1 = through

    public string Prompt { get; private set; } = "";
    public bool Busy => _state != State.Aiming;

    private string _result = "";
    private double _resultTime;

    public override void _Ready()
    {
        _player = GetParent<CollisionObject3D>();
        _camera = GetNode<Camera3D>("../Head/Camera3D");
        _model = GetNode<Node3D>("Model");
        _hands = GetNode<Hands>("../Hands");
        _shop = GetNode<ShopGame>("../..");
        _blade = GetNode<MeshInstance3D>("Model/Blade");
        _line = new ImmediateMesh();
        GetNode<MeshInstance3D>("CutLine").Mesh = _line;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Input.MouseMode != Input.MouseModeEnum.Captured)
            return;

        if (_state is State.Slicing or State.Sliced && @event is InputEventMouseMotion motion)
        {
            Draw(motion.Relative);
            GetViewport().SetInputAsHandled(); // the hands are busy, so the head stays still
        }
        else if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            if (click.Pressed && _state == State.Aiming && _target != null)
            {
                string problem = Problem();
                if (problem != "")
                {
                    Show(problem);
                    return;
                }
                switch (Choose())
                {
                    case Technique.LongSlice: StartSlice(); break;
                    case Technique.DrawCut: PullThrough(false); break;
                    case Technique.Trim: PullThrough(true); break;
                    default: Chop(); break;
                }
            }
            else if (!click.Pressed && _state == State.Slicing)
            {
                _state = State.Aiming; // let go too early: the knife comes out, nothing is cut
                Show("Keep holding and pull until the knife is through");
            }
            else if (!click.Pressed && _state == State.Sliced)
            {
                _state = State.Aiming;
            }
        }
        else if (@event is InputEventMouseButton { Pressed: true } button && _state == State.Aiming)
        {
            if (button.ButtonIndex == MouseButton.WheelUp) _bladeAngle += WheelStep;
            else if (button.ButtonIndex == MouseButton.WheelDown) _bladeAngle -= WheelStep;
            else if (button.ButtonIndex == MouseButton.Right) _bladeAngle = _bladeAngle > 45f ? 0f : 90f; // across or lengthwise
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false } key && _state == State.Aiming && !_hands.Full)
        {
            if (key.PhysicalKeycode == Key.Key1) TakeKnife(Kind.Slicer);
            else if (key.PhysicalKeycode == Key.Key2) TakeKnife(Kind.Cleaver);
            else if (key.PhysicalKeycode == Key.Key3) TakeKnife(Kind.Small);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        _resultTime -= delta;
        float dt = (float)delta;

        if (_state == State.Aiming)
        {
            if (Input.IsPhysicalKeyPressed(Key.Q)) _bladeAngle += TurnSpeed * dt;
            if (Input.IsPhysicalKeyPressed(Key.E)) _bladeAngle -= TurnSpeed * dt;
            Aim();
            if (_target != null)
                Follow(ref _work, Pose(_top + HoverHeight, 0f, 0.12f), 20f, dt);
        }
        else if (_state == State.Slicing)
        {
            Slicing(dt);
        }

        MoveKnife(dt);
        UpdatePrompt();
    }

    // ---- Choosing the knife ----

    private void TakeKnife(Kind kind)
    {
        if (kind == _kind)
            return;
        _kind = kind;
        _blade.Mesh = GD.Load<Mesh>($"res://{Knives[(int)kind].Mesh}.obj");
        Sfx.Play("knife");
    }

    public string KnifeList => string.Join("     ", System.Array.ConvertAll(new[] { 0, 1, 2 }, i => i == (int)_kind ? $"[{i + 1} {Knives[i].Name}]" : $"{i + 1} {Knives[i].Name}"));

    // Why this knife cannot make this cut; empty when it can.
    private string Problem()
    {
        if (_bone && _kind != Kind.Cleaver)
            return "There is bone here. Take the cleaver (2)";
        if (_kind == Kind.Small && _length > 0.15f && _top - _bottom > 0.055f)
            return "Too big for the small knife. Take the slicer (1)";
        if (_kind == Kind.Cleaver && _thickness < 0.008f)
            return "Too fine for the cleaver. Take the small knife (3)";
        return "";
    }

    // ---- Moving the knife ----

    private void MoveKnife(float dt)
    {
        Transform3D eyes = _camera.GlobalTransform;

        // Breathing, and a little swing while walking.
        float speed = _player is CharacterBody3D walker ? (walker.Velocity with { Y = 0f }).Length() : 0f;
        _sway += dt * (1.5f + speed * 3.2f);
        float size = 0.0025f + speed * 0.0045f;
        Vector3 sway = eyes.Basis * new Vector3(Mathf.Sin((float)_sway) * size, Mathf.Abs(Mathf.Cos((float)_sway)) * size, 0f);

        bool busy = _target != null || _state != State.Aiming;
        _workLeft = _hands.Full ? 0f : busy ? 0.55f : _workLeft - dt;
        bool working = _workLeft > 0f;

        _model.Visible = !_hands.Full;
        Transform3D rest = InHand();
        rest.Origin += sway;
        _model.GlobalTransform = _motion.Update(working ? 1 : 0, working ? _work : rest, eyes, dt, working ? 0.26f : 0.42f);
    }

    // Where picked-up things are carried, low on the left.
    public Vector3 CarryPoint => _camera.GlobalTransform * new Vector3(-0.2f, -0.3f, -0.56f);

    private static void Follow(ref Transform3D now, Transform3D goal, float speed, float dt)
    {
        // A jump to other meat is a new place, not a slide through the air.
        bool far = now.Origin.DistanceSquaredTo(goal.Origin) > 1f;
        now = far ? goal : now.InterpolateWith(goal, 1f - Mathf.Exp(-speed * dt));
    }

    // ---- Aiming ----

    private void Aim()
    {
        _target = null;
        _line.ClearSurfaces();
        if (_hands.Full)
            return; // put the meat down first

        Vector3 from = _camera.GlobalPosition;
        var query = PhysicsRayQueryParameters3D.Create(from, from - _camera.GlobalBasis.Z * Reach);
        query.Exclude = new Godot.Collections.Array<Rid> { _player.GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        if (hit.Count == 0 || hit["collider"].AsGodotObject() is not MeatPiece piece || piece.IsQueuedForDeletion() || piece.OnScale)
            return;

        // The blade always cuts straight down; only its direction turns.
        Vector3 sideways = new Basis(Vector3.Up, _player.GlobalRotation.Y + Mathf.DegToRad(_bladeAngle)).X;
        var plane = new Plane(sideways, hit["position"].AsVector3());
        plane = MatchLastSlice(piece, plane);
        List<List<Vector3>> outline = piece.CutOutline(plane);
        if (outline.Count == 0)
            return;

        _target = piece;
        _cut = plane;
        _outline = outline;
        _bone = !piece.Type.SoftBones && piece.BoneOnCut(plane);

        Vector3 along = sideways.Cross(Vector3.Up);
        float near = float.MinValue, far = float.MaxValue;
        _top = float.MinValue;
        _bottom = float.MaxValue;
        foreach (List<Vector3> loop in outline)
        foreach (Vector3 p in loop)
        {
            _top = Mathf.Max(_top, p.Y);
            _bottom = Mathf.Min(_bottom, p.Y);
            near = Mathf.Max(near, p.Dot(along));
            far = Mathf.Min(far, p.Dot(along));
        }
        _length = near - far;
        _middle = sideways * plane.D + along * ((near + far) / 2f);
        DrawLine(float.MaxValue);
    }

    // Close to the last thickness? Then settle exactly on it, so the slices come out even.
    private Plane MatchLastSlice(MeatPiece piece, Plane plane)
    {
        (float below, float above) = piece.Reach(plane);
        bool nearAbove = above < below;
        _thickness = nearAbove ? above : below;
        _even = _lastThickness > 0f && Mathf.Abs(_thickness - _lastThickness) < 0.005f;
        if (!_even)
            return plane;
        float move = _thickness - _lastThickness;
        _thickness = _lastThickness;
        return new Plane(plane.Normal, plane.D + (nearAbove ? move : -move));
    }

    private Technique Choose()
    {
        if (_kind == Kind.Cleaver)
            return Technique.Chop;
        if (_top - _bottom < 0.055f && _thickness < 0.024f)
            return Technique.Trim;
        bool big = _target.WeightKg > _target.Type.SliceAboveWeight || _length > _target.Type.SliceAboveLength;
        return big && _top - _bottom > 0.03f ? Technique.LongSlice : Technique.DrawCut;
    }

    // ---- Long slice ----

    private void StartSlice()
    {
        _state = State.Slicing;
        _slide = _slideGoal = 0f;
        _depth = 0f;
    }

    // Mouse movement along the blade's own direction slides the knife.
    private void Draw(Vector2 mouse)
    {
        float turn = Mathf.DegToRad(_bladeAngle);
        float towardsPlayer = mouse.X * Mathf.Sin(turn) + mouse.Y * Mathf.Cos(turn);
        _slideGoal = Mathf.Clamp(_slideGoal + towardsPlayer * StrokeSpeed, -StrokeLength, StrokeLength);
    }

    private void Slicing(float dt)
    {
        // The pull towards you does the cutting; pushing back mostly returns the knife. Pressing alone does nothing.
        float before = _slide;
        bool wasPulling = _slideGoal - _slide > 0.004f;
        _slide = Mathf.Lerp(_slide, _slideGoal, 1f - Mathf.Exp(-14f * dt));
        float moved = _slide - before;
        if (wasPulling && !_pulling)
            Sfx.Play("slice", -4f);
        _pulling = wasPulling;
        float strokeNeeded = _target.Type.StrokePerArea * _shop.KnifeEffort * 0.62f * _length * (_top - _bottom);
        _depth += (moved > 0f ? moved : -moved * 0.25f) / strokeNeeded;

        // Every pull starts tip down at the far side and ends level at the heel.
        float rock = Mathf.Lerp(-0.2f, 0.02f, (_slide / StrokeLength + 1f) / 2f);
        float height = Mathf.Lerp(_top, _bottom, Mathf.Min(_depth, 1f));
        Follow(ref _work, Pose(height, _slide, rock), 35f, dt);
        DrawLine(height);

        if (_depth >= 1f)
        {
            Separate(_target, _cut);
            _state = State.Sliced; // wait for the button to be released, so the view does not jump
        }
    }

    // ---- Draw cut and trim ----

    // One pull: set the tip down behind the meat, draw the whole blade through, lift away.
    private async void PullThrough(bool trim)
    {
        _state = State.Cutting;
        MeatPiece meat = _target;
        Plane plane = _cut;
        float top = _top, bottom = _bottom, far = -(_length * 0.5f + 0.03f), near = _length * 0.5f + 0.09f;
        double pull = trim ? 0.55 : 0.42;
        Sfx.Play("slice", 0f, trim ? 1.25f : 1f, 0.12);
        float tipDown = trim ? -0.34f : -0.26f;

        Tween tween = CreateTween();
        Move(tween, 0.16, Tween.EaseType.InOut, t => _work = Pose(Mathf.Lerp(top + HoverHeight, top + 0.012f, t), Mathf.Lerp(0f, far, t), Mathf.Lerp(0.12f, tipDown, t)));
        Move(tween, pull, Tween.EaseType.InOut, t =>
        {
            float sink = Mathf.Min(1f, t / 0.62f);
            float height = Mathf.Lerp(top + 0.012f, bottom, sink * sink * (3f - 2f * sink));
            _work = Pose(height, Mathf.Lerp(far, near, t), Mathf.Lerp(tipDown, -0.03f, t));
            DrawLine(height);
        });
        tween.TweenCallback(Callable.From(() => Separate(meat, plane)));
        Move(tween, 0.26, Tween.EaseType.Out, t => _work = Pose(Mathf.Lerp(bottom, top + HoverHeight, t), Mathf.Lerp(near, 0f, t), Mathf.Lerp(-0.03f, 0.12f, t)));
        await ToSignal(tween, Tween.SignalName.Finished);
        _state = State.Aiming;
    }

    private static void Move(Tween tween, double time, Tween.EaseType ease, System.Action<float> step)
    {
        tween.TweenMethod(Callable.From(step), 0f, 1f, time).SetTrans(Tween.TransitionType.Sine).SetEase(ease);
    }

    // ---- Chop ----

    private async void Chop()
    {
        _state = State.Cutting;
        MeatPiece meat = _target;
        Plane plane = _cut;
        float lift = _top + 0.13f, rest = _top + HoverHeight, top = _top, bottom = _bottom;
        float work = (_top - _bottom) * _length * _shop.KnifeEffort * (_bone ? 1.8f : 1f);
        int blows = Mathf.Clamp(Mathf.CeilToInt(work / 0.009f), 1, 4);

        Tween tween = CreateTween();
        float from = rest, tilt = 0.12f;
        for (int i = 1; i <= blows; i++)
        {
            float down = Mathf.Lerp(top, bottom, i / (float)blows);
            bool last = i == blows;
            Swing(tween, from, lift, tilt, 0.5f, 0.17, Tween.EaseType.Out);  // wrist lifts the blade
            Swing(tween, lift, down, 0.5f, 0f, 0.08, Tween.EaseType.In);     // and swings it down
            tween.TweenCallback(Callable.From(() =>
            {
                Sfx.Play(_bone ? "bone" : "chop", last ? 0f : -3f);
                if (last) Separate(meat, plane);
                else DrawLine(down);
            }));
            tween.TweenInterval(0.08);
            from = down;
            tilt = 0f;
        }
        Swing(tween, bottom, rest, 0f, 0.12f, 0.26, Tween.EaseType.InOut);
        await ToSignal(tween, Tween.SignalName.Finished);
        _state = State.Aiming;
    }

    private void Swing(Tween tween, float fromHeight, float toHeight, float fromTilt, float toTilt, double time, Tween.EaseType ease)
    {
        var move = Callable.From((float t) =>
            _work = Pose(Mathf.Lerp(fromHeight, toHeight, t), 0f, Mathf.Lerp(fromTilt, toTilt, t)));
        tween.TweenMethod(move, 0f, 1f, time).SetTrans(Tween.TransitionType.Quad).SetEase(ease);
    }

    // ---- Shared ----

    private void Separate(MeatPiece meat, Plane plane)
    {
        _line.ClearSurfaces();
        List<MeatPiece> pieces = meat.Cut(plane, Knives[(int)_kind].Smallest);
        if (pieces == null)
            Show("Too thin to cut there");
        else
        {
            _lastThickness = _thickness;
            _shop.KnifeTouched(meat.Type);
        }
        _target = null;
    }

    // Edge of the blade at this height; slide moves it along the cut; a positive tilt raises the tip, a negative one raises the handle.
    private Transform3D Pose(float height, float slide, float tilt)
    {
        Vector3 x = _cut.Normal, z = x.Cross(Vector3.Up);
        slide -= Knives[(int)_kind].Mid;
        var level = new Transform3D(new Basis(x, Vector3.Up, z), _middle + z * slide + Vector3.Up * height);
        var hand = new Vector3(0f, 0f, tilt < 0f ? Knives[(int)_kind].Tip : HandleDistance); // tip down: the tip stays put and the handle rises
        return level * new Transform3D(new Basis(Vector3.Right, tilt), hand).TranslatedLocal(-hand);
    }

    private Transform3D InHand()
    {
        return _camera.GlobalTransform * new Transform3D(new Basis(Vector3.Up, 0.42f) * new Basis(Vector3.Right, 0.32f), new Vector3(0.1f, -0.15f, -0.6f));
    }

    private void Show(string text)
    {
        _result = text;
        _resultTime = 2.5;
    }

    // The weight is never shown here: the butcher judges by eye, and only the scale tells the truth.
    private void UpdatePrompt()
    {
        if (_state == State.Slicing)
            Prompt = $"Cutting  {Mathf.Min(_depth, 1f) * 100f:0}%";
        else if (_resultTime > 0)
            Prompt = _result;
        else if (_target == null)
            Prompt = "";
        else
            Prompt = Problem() is { Length: > 0 } problem ? problem : (_even ? "Same thickness as the last slice\n" : "") + Choose() switch
            {
                Technique.LongSlice => "Hold left click and pull the mouse towards you, stroke by stroke",
                Technique.DrawCut => "Left click: draw the knife through",
                Technique.Trim => "Left click: trim this edge",
                _ => _bone ? "Left click: chop through the bone" : "Left click: chop",
            };
    }

    // Draws the outline as thin ribbons, because plain 3D lines are only one pixel wide.
    // Everything above openAbove is drawn dark, as the part already cut.
    private void DrawLine(float openAbove)
    {
        _line.ClearSurfaces();
        _line.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        foreach (List<Vector3> loop in _outline)
        for (int i = 0; i < loop.Count; i++)
        {
            Vector3 a = loop[i], b = loop[(i + 1) % loop.Count];
            if ((a.Y > openAbove) != (b.Y > openAbove))
            {
                Vector3 edge = a.Lerp(b, (openAbove - a.Y) / (b.Y - a.Y));
                Segment(a, edge, a.Y > openAbove);
                Segment(edge, b, b.Y > openAbove);
            }
            else
            {
                Segment(a, b, a.Y > openAbove);
            }
        }
        _line.SurfaceEnd();
    }

    private void Segment(Vector3 a, Vector3 b, bool open)
    {
        float half = open ? 0.002f : 0.0012f;
        _line.SurfaceSetColor(open ? OpenColour : _even ? EvenColour : AimColour);
        Ribbon(a, b, _cut.Normal * half);
        Ribbon(a, b, (b - a).Cross(_cut.Normal).Normalized() * half);
    }

    private void Ribbon(Vector3 a, Vector3 b, Vector3 side)
    {
        foreach (Vector3 p in new[] { a - side, a + side, b + side, a - side, b + side, b - side })
            _line.SurfaceAddVertex(p);
    }
}
