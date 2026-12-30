using Godot;
using System.Collections.Generic;

// One key (F) for everything done by hand: pick up, put down, take from storage, pack, hand over, collect money.
// What it does depends on what you look at; the line at the bottom of the screen always says which.
public partial class Hands : Node3D
{
    [Export] public float Reach = 2.4f;
    [Export] public int MostPieces = 8;

    private Camera3D _camera;
    private CollisionObject3D _player;
    private Knife _knife;
    private Label _info, _tools;
    private ShopGame _shop;

    private readonly List<MeatPiece> _held = new();
    private Node3D _parcel;
    private readonly List<MeatPacket> _packs = new();
    private readonly Dictionary<Node3D, (Transform3D From, float T)> _travel = new();

    public bool Full => _held.Count > 0 || _parcel != null || _packs.Count > 0;

    public override void _Ready()
    {
        _player = GetParent<CollisionObject3D>();
        _camera = GetNode<Camera3D>("../Head/Camera3D");
        _knife = GetNode<Knife>("../Knife");
        _info = GetNode<Label>("../HUD/Info");
        _tools = GetNode<Label>("../HUD/Tools");
        _shop = GetNode<ShopGame>("../..");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F })
            Choose(true);
        else if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.X } && !_knife.Busy && LookedAt(out _) is Customer customer)
        {
            if (_shop.IsHaggling(customer))
                _shop.AnswerOffer(customer, false);
            else if (!Full)
                _shop.SayNoStock(customer);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        string hint = Choose(false);
        string knife = _knife.Prompt;
        _tools.Text = $"{_knife.KnifeList}\nHands and knife: {_shop.HandsState}";
        _info.Text = knife == "" ? hint : hint == "" ? knife : $"{knife}\n{hint}";

        CarryAlong((float)delta);
    }

    // Everything picked up travels to the carrying place and is stacked there.
    private void CarryAlong(float dt)
    {
        var level = new Transform3D(new Basis(Vector3.Up, _player.GlobalRotation.Y), _knife.CarryPoint);
        float height = 0.012f;
        for (int i = 0; i < _held.Count; i++)
        {
            (float low, float high) = _held[i].HeightRange();
            Vector3 aside = i == 0 ? Vector3.Zero : new Vector3(Mathf.Cos(i * 2.4f), 0f, Mathf.Sin(i * 2.4f)) * 0.018f;
            Settle(_held[i], level * new Transform3D(new Basis(Vector3.Up, 0.5f + i * 0.9f), new Vector3(0f, height - low, 0f) + aside), dt);
            height += (high - low) * 0.8f;
        }
        height = 0f;
        foreach (MeatPacket pack in _packs)
        {
            Settle(pack, level * new Transform3D(Basis.Identity, new Vector3(0f, height, 0f)), dt);
            height += pack.Height + 0.002f;
        }
        if (_parcel != null)
            Settle(_parcel, level.Translated(Vector3.Up * 0.075f), dt);
    }

    private void Settle(Node3D thing, Transform3D goal, float dt)
    {
        _travel.TryGetValue(thing, out (Transform3D From, float T) trip);
        trip.T += dt;
        _travel[thing] = trip;
        float t = Mathf.Clamp(trip.T / 0.3f, 0f, 1f);
        thing.GlobalTransform = t >= 1f ? goal : trip.From.InterpolateWith(goal, t * t * (3f - 2f * t));
    }

    public void GiveParcel(Node3D parcel)
    {
        parcel.GlobalPosition = _shop.Weigher.TrayPoint + Vector3.Up * 0.06f;
        _travel[parcel] = (parcel.GlobalTransform, 0f);
        _parcel = parcel;
    }

    // Works out what F would do here. Returns the hint; does it only when act is true.
    private string Choose(bool act)
    {
        if (_knife.Busy)
            return "";

        Node3D thing = LookedAt(out var hit);
        if (thing == null)
            return "";
        Vector3 point = hit["position"].AsVector3();

        if (thing is Customer asking && _shop.AsksPrice(asking))
        {
            if (act) _shop.TellPrice(asking);
            return $"F  Tell the price: {ShopGame.Rupees(_shop.PriceOf(asking.Pack))}";
        }

        if (thing is Customer haggler && _shop.IsHaggling(haggler))
        {
            if (act) _shop.AnswerOffer(haggler, true);
            return $"F  Agree to {ShopGame.Rupees(haggler.Offer)}          X  No, full price";
        }

        if (_parcel != null)
        {
            if (thing is not Customer who || who != _shop.Front)
                return "Take the parcel to the customer";
            if (act)
            {
                _shop.HandOver(_parcel);
                _travel.Clear();
                _parcel = null;
            }
            return "F  Hand over the parcel";
        }

        if (thing.IsInGroup("tap") && _packs.Count == 0)
        {
            if (act) _shop.Wash(_held);
            return _held.Count > 0 ? "F  Wash the meat, your hands and the knife" : "F  Wash your hands and the knife";
        }

        if (thing is PackShelf shelf && _held.Count == 0)
        {
            string place = shelf.Freezer ? "freezer" : "display";
            if (_packs.Count > 0)
            {
                if (shelf.Room == 0)
                    return $"The {place} is full";
                if (act)
                    while (_packs.Count > 0 && shelf.Room > 0)
                    {
                        MeatPacket pack = _packs[^1];
                        _packs.RemoveAt(_packs.Count - 1);
                        _travel.Remove(pack);
                        shelf.Put(pack);
                    }
                return shelf.Freezer ? "F  Store the packs in the freezer" : "F  Put the packs on display";
            }
            if (shelf.Free == 0)
                return shelf.Freezer ? "Pack freezer (empty)" : "Ready packs go here: 1/2 kg and 1 kg";
            if (act)
                foreach (MeatPacket pack in new List<MeatPacket>(shelf.Packs))
                {
                    if (pack.Reserved || _packs.Count >= MostPieces)
                        continue;
                    Transform3D from = pack.GlobalTransform;
                    shelf.Remove(pack);
                    shelf.RemoveChild(pack);
                    _shop.AddChild(pack);
                    pack.GlobalTransform = from;
                    TakePack(pack);
                }
            return $"F  Take packs from the {place}  ({shelf.Free})";
        }
        if (_packs.Count > 0)
            return "Put the packs on the display or in the freezer";

        if (thing is MeatPiece { OnScale: false } loose && !loose.IsQueuedForDeletion() && _held.Count < MostPieces)
        {
            if (act) PickUp(loose);
            return _held.Count == 0 ? $"F  Pick up {loose.Type.DisplayName.ToLower()}" : "F  Pick up this piece too";
        }

        if (_held.Count > 0)
        {
            if (thing is MeatPiece { OnScale: true } || thing.IsInGroup("scale"))
            {
                if (act) PutDown(_shop.Weigher.TrayPoint, 0.05f);
                return "F  Put on the scale";
            }
            if (thing is StorageBin cold && _held.TrueForAll(p => p.Type == cold.Type))
            {
                if (act)
                {
                    foreach (MeatPiece piece in _held)
                        cold.PutBack(piece);
                    _held.Clear();
                }
                return "F  Put back in cold storage";
            }
            if (thing.IsInGroup("surface") && hit["normal"].AsVector3().Y > 0.7f)
            {
                if (act) PutDown(point, 0.08f);
                return "F  Put down here";
            }
            return "";
        }

        switch (thing)
        {
            case MeatPiece onScale:
                if (act) PickUp(onScale);
                return "F  Take back from the scale";
            case Customer waiting when waiting == _shop.Front && _shop.CanRefuse:
                return "X  Say sorry, no stock";
            case StorageBin bin when bin.Stock + bin.CutPieces > 0:
                if (act)
                {
                    MeatPiece fresh = bin.Take();
                    if (fresh.GetParent() == null)
                    {
                        _shop.AddChild(fresh);
                    }
                    fresh.GlobalPosition = point;
                    PickUp(fresh);
                }
                return $"F  Take {bin.Type.DisplayName.ToLower()}  ({bin.Stock} whole, {bin.CutPieces} cut)";
            case StorageBin bin:
                return $"{bin.Type.DisplayName} is finished. Press Tab to order from the vendor";
        }
        if (thing.IsInGroup("covers"))
        {
            if (act) _shop.Pack(this);
            return "F  Pack what is on the scale";
        }
        if (thing.IsInGroup("money") && thing.Visible)
        {
            if (act) _shop.CollectMoney(thing);
            return "F  Collect the money";
        }
        return "";
    }

    private Node3D LookedAt(out Godot.Collections.Dictionary hit)
    {
        Vector3 from = _camera.GlobalPosition;
        var query = PhysicsRayQueryParameters3D.Create(from, from - _camera.GlobalBasis.Z * Reach);
        query.Exclude = new Godot.Collections.Array<Rid> { _player.GetRid() };
        hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0 ? null : hit["collider"].AsGodotObject() as Node3D;
    }

    public void TakePack(MeatPacket pack)
    {
        _travel[pack] = (pack.GlobalTransform, 0f);
        _packs.Add(pack);
    }

    public IReadOnlyList<MeatPacket> CarriedPacks => _packs;

    // Closing time: whatever is still in the hands goes with the rest of the waste.
    public void Empty()
    {
        foreach (MeatPacket pack in _packs)
            pack.QueueFree();
        _packs.Clear();
        _held.Clear();
        _travel.Clear();
    }

    private void PickUp(MeatPiece piece)
    {
        Sfx.Play("pick", -6f);
        _travel[piece] = (piece.GlobalTransform, 0f);
        piece.SetHeld(true);
        _held.Add(piece);
    }

    // Lays the pieces down one above another, slightly spread, and lets them settle.
    private void PutDown(Vector3 point, float spread)
    {
        Sfx.Play("drop", -4f);
        float height = point.Y + 0.004f;
        for (int i = 0; i < _held.Count; i++)
        {
            MeatPiece piece = _held[i];
            (float low, float high) = piece.HeightRange();
            float turn = i * 2.4f;
            Vector3 aside = i == 0 ? Vector3.Zero : new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * spread;
            piece.GlobalTransform = new Transform3D(new Basis(Vector3.Up, _player.GlobalRotation.Y), new Vector3(point.X, height - low, point.Z) + aside);
            piece.SetHeld(false);
            height += high - low + 0.004f;
        }
        _held.Clear();
        _travel.Clear();
    }
}
