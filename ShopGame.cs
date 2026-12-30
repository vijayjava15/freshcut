using Godot;
using System.Collections.Generic;
using System.Linq;

// Runs the shop: the day clock, who comes in, serving, the vendor, prices, and the accounts.
public partial class ShopGame : Node3D
{
    private enum Step { NoCustomer, Waiting, HandingOver, Paying }

    [Export] public MeatType[] Menu = System.Array.Empty<MeatType>();
    [Export] public float LeastShort = 0.02f;   // a customer accepts up to 2% less...
    [Export] public float MostExtra = 0.06f;    // ...and you should not give away more than 6% extra
    [Export] public float MinutesPerHour = 1f;   // real minutes for one shop hour
    [Export] public float SlowestCustomers = 38f; // seconds between people on the street, quiet hours
    [Export] public float FastestCustomers = 22f; // and in the busy morning and evening
    [Export] public float RentPerDay = 200f;
    [Export] public float PowerPerDay = 80f;
    [Export] public float Cash = 3000f;
    [Export] public float ClosedDownAt = -2000f; // owing more than this ends the business
    [Export] public float VendorSeconds = 20f;

    private const float PrepareHour = 6f, OpenHour = 7f, CloseHour = 21f, StreetZ = -3.0f, FarZ = -10.45f;
    private static readonly Vector3[] Places = { new(0, 0, -1.85f), new(-1.0f, 0, -2.4f), new(-1.8f, 0, -2.6f), new(-2.6f, 0, -2.6f) };
    private static readonly Vector3[] PackPlaces = { new(1.9f, 0, -1.85f), new(2.6f, 0, -2.5f) };
    private static readonly int[] FreshWeights = { 250, 250, 300, 350, 450, 600, 750 }; // cut in front of the customer

    public MeatScale Weigher { get; private set; }
    public Ledger Today { get; private set; } = new() { Day = 1 };
    public float Stars { get; private set; } = 3.5f;
    public List<RivalShop> Rivals { get; } = new();
    public Customer Front => _queue.Count > 0 && _queue[0].Arrived ? _queue[0] : null;
    public bool CanRefuse => _step == Step.Waiting;

    private readonly Dictionary<MeatType, StorageBin> _bins = new();
    private readonly Dictionary<MeatType, float> _usualPrice = new();
    private readonly Dictionary<MeatType, float> _costPerKg = new();     // average paid for the stock in hand
    private readonly Dictionary<MeatType, int> _vendorPrice = new();     // today's, per kg
    private readonly Dictionary<MeatType, int> _coming = new();          // pieces ordered, not yet delivered

    private readonly List<Customer> _queue = new();     // want it cut fresh
    private readonly List<Customer> _packLine = new();  // came for a ready pack
    private Hands _hands;
    private ShopBook _book;
    private DeliveryVan _van;
    private PackShelf _display, _freezer;
    private Node3D _money, _packMoney;
    private DirectionalLight3D _sun;
    private Godot.Environment _air;
    private Label _orderLabel, _cashLabel, _message;
    private Label3D _rates;

    private Step _step;
    private int _packedGrams, _bill;
    private float _hour = PrepareHour;
    private double _nextCustomer = 4, _messageTime;
    private bool _firstEver = true, _wasOpen;

    public override void _Ready()
    {
        Weigher = GetNode<MeatScale>("Scale");
        _hands = GetNode<Hands>("Player/Hands");
        _book = GetNode<ShopBook>("Book");
        _van = GetNode<DeliveryVan>("Van");
        _money = GetNode<Node3D>("Money");
        _orderLabel = GetNode<Label>("Player/HUD/Order");
        _cashLabel = GetNode<Label>("Player/HUD/Cash");
        _message = GetNode<Label>("Player/HUD/Message");
        _rates = GetNode<Label3D>("Rates");
        _packMoney = GetNode<Node3D>("PackMoney");
        _display = GetNode<PackShelf>("PackDisplay");
        _freezer = GetNode<PackShelf>("PackFreezer");
        _sun = GetNode<DirectionalLight3D>("Sun");
        _air = GetNode<WorldEnvironment>("WorldEnvironment").Environment;
        _water = GetNode<Node3D>("Tap/Water");
        _water.Visible = false;
        ShowMoney(_money, false);
        ShowMoney(_packMoney, false);

        foreach (Node child in GetChildren())
        {
            if (child is StorageBin bin) _bins[bin.Type] = bin;
            if (child is RivalShop rival) Rivals.Add(rival);
        }
        foreach (MeatType type in Menu)
        {
            _usualPrice[type] = type.PricePerKg;
            _costPerKg[type] = type.VendorPricePerKg;
            _vendorPrice[type] = Mathf.RoundToInt(type.VendorPricePerKg);
            _coming[type] = 0;
        }
        foreach (RivalShop rival in Rivals)
            rival.Open(Menu);

        // One chicken is already on the block when the shop opens.
        MeatPiece first = MeatPiece.Whole(Menu[0]);
        first.Position = GetNode<Node3D>("BlockTop").Position + Vector3.Up * (0.004f - first.HeightRange().Low);
        AddChild(first);

        Today.OpeningStock = StockValue() + first.WeightKg * _costPerKg[Menu[0]];
        ShowRates();
        Tell("Good morning! Cut and pack 1/2 kg and 1 kg before the shop opens at 7");
    }

    public override void _Process(double delta)
    {
        _messageTime -= delta;
        if (_messageTime <= 0)
            _message.Text = "";

        _hour = Mathf.Min(CloseHour, _hour + (float)delta / (MinutesPerHour * 60f));
        bool open = IsOpen;
        if (open != _wasOpen)
        {
            _wasOpen = open;
            Tell(open ? "7 AM. The shop is open" : "9 PM. Store the meat and packs, then close the day in the shop book (Tab)");
        }

        if (open)
            _nextCustomer -= delta;
        if (open && _nextCustomer <= 0)
        {
            bool busy = _hour is (>= 8f and < 11f) or (>= 17f and < 20f);
            _nextCustomer = (busy ? FastestCustomers : SlowestCustomers) * RushFactor * GD.RandRange(0.75, 1.25);
            SomeoneWantsMeat();
        }

        LoseThePatience((float)delta);
        if (_step == Step.NoCustomer && Front != null)
            TakeOrder(Front);
        ServePackLine();
        Daylight();
        LifeGoesOn(delta);

        int minutes = Mathf.FloorToInt(_hour * 60f);
        string clock = $"{(minutes / 60 + 11) % 12 + 1}:{minutes % 60:00} {(minutes >= 720 ? "PM" : "AM")}";
        string sign = open ? "Open" : _hour < OpenHour ? "Opens 7 AM" : "Closed";
        _cashLabel.Text = $"Day {Today.Day}, {DayName}   {clock}   {sign}\nCash  {Rupees(Cash)}\nRating  {Stars:0.0} / 5\nServed  {Today.Served}\nReady packs  {_display.Packs.Count}\n{(_hour >= CloseHour ? "Tab: close the shop" : "Tab: shop book")}";
    }

    public bool IsOpen => _hour >= OpenHour && _hour < CloseHour;
    public bool CanCloseDay => _hour > OpenHour && _queue.Count == 0 && _packLine.Count == 0;

    // Dim mornings, dark evenings.
    private void Daylight()
    {
        float day = Mathf.SmoothStep(5.6f, 7.4f, _hour) * (1f - Mathf.SmoothStep(17.5f, 19.3f, _hour));
        _sun.LightEnergy = 0.75f * day;
        _air.BackgroundColor = new Color(0.03f, 0.04f, 0.09f).Lerp(new Color(0.66f, 0.78f, 0.9f), day);
        _air.AmbientLightEnergy = Mathf.Lerp(0.2f, 0.42f, day);
    }

    // ---- Customers ----

    private void SomeoneWantsMeat()
    {
        // Most people are happy with half a kilo or one kilo; the others want their own weight, cut in front of them.
        float roll = GD.Randf();
        bool usualWeight = _firstEver || GD.Randf() < 0.6f;
        var customer = new Customer
        {
            Wants = _firstEver || roll < 0.5f ? Menu[0] : roll < 0.75f ? Menu[1] : Menu[2],
            Grams = !usualWeight ? FreshWeights[GD.RandRange(0, FreshWeights.Length - 1)] : _firstEver || GD.Randf() < 0.65f ? 500 : 1000,
        };
        if (!_firstEver)
            MakeItPersonal(customer);
        float side = GD.Randf() < 0.5f ? -1f : 1f;
        customer.Position = new Vector3(9f * side, 0, StreetZ);
        AddChild(customer);

        RivalShop rival = _firstEver ? null : ChooseShop(customer);
        _firstEver = false;
        MeatPacket ready = rival == null && _packLine.Count < PackPlaces.Length ? _display.Find(customer.Wants, customer.Grams) : null;
        if (ready != null)
        {
            ready.Reserved = true;
            customer.Pack = ready;
            _packLine.Add(customer);
            Vector3 place = PackPlaces[_packLine.Count - 1];
            customer.Walk(0f, 0, null, new Vector3(place.X, 0, StreetZ), place);
        }
        else if (rival == null && _queue.Count < Places.Length)
        {
            _queue.Add(customer);
            Vector3 place = Places[_queue.Count - 1];
            customer.Walk(0f, 0, null, new Vector3(place.X, 0, StreetZ), place);
        }
        else
        {
            Today.WentOpposite++;
            GoOpposite(customer, rival ?? Rivals[GD.RandRange(0, Rivals.Count - 1)]);
        }
    }

    // Everyone compares price and good name. Dearer than the street means fewer people, never zero.
    private RivalShop ChooseShop(Customer customer)
    {
        MeatType type = customer.Wants;
        float usual = _usualPrice[type];
        float Pull(float price, float stars) => Mathf.Exp((stars - 3.5f) * 0.9f - (price / usual - 1f) * 9f);

        float ours = Pull(type.PricePerKg, Stars) * 2f * SignPull; // your side of the road is a little closer
        if (customer.Regular != null)
            ours *= 0.6f + customer.Regular.Trust / 50f; // friends come back
        float all = ours + Rivals.Sum(r => Pull(r.PriceOf(type), r.Stars));
        float pick = GD.Randf() * all - ours;
        if (pick <= 0f)
            return null;
        foreach (RivalShop rival in Rivals)
        {
            pick -= Pull(rival.PriceOf(type), rival.Stars);
            if (pick <= 0f)
                return rival;
        }
        return Rivals[^1];
    }

    private void GoOpposite(Customer customer, RivalShop rival)
    {
        Vector3 door = rival.DoorPoint + new Vector3((float)GD.RandRange(-0.9, 0.5), 0, 0);
        rival.ServedToday++;
        customer.Walk(Mathf.Pi, GD.RandRange(4.0, 9.0), () => WalkHome(customer, FarZ),
            new Vector3(customer.Position.X, 0, StreetZ), new Vector3(door.X, 0, StreetZ), new Vector3(door.X, 0, FarZ));
    }

    private static void WalkHome(Customer customer, float z)
    {
        float side = customer.Position.X >= 0 ? 1f : -1f;
        customer.Say("");
        customer.Walk(0f, 0, customer.QueueFree, new Vector3(customer.Position.X, 0, z), new Vector3(11f * side, 0, z));
    }

    // ---- Ready packs: they take it themselves, ask the price, pay and go ----

    private Customer AtDisplay => _packLine.Count > 0 && _packLine[0].Arrived ? _packLine[0] : null;

    private void ServePackLine()
    {
        Customer c = AtDisplay;
        if (c == null || c.Pack.GetParent() != _display)
            return;
        _display.Remove(c.Pack);
        c.Carry(c.Pack);
        c.Say($"{Hello(c)}{(c.Grams >= 1000 ? "One kg" : "Half kg")} {c.Wants.DisplayName.ToLower()}. How much is this?");
    }

    public bool AsksPrice(Customer customer) => customer == AtDisplay && !customer.ToldPrice;

    public int PriceOf(MeatPacket pack) => Mathf.RoundToInt(pack.Type.PricePerKg * pack.Label / 1000f);

    public void TellPrice(Customer customer)
    {
        customer.ToldPrice = true;
        _packBill = PriceOf(customer.Pack);
        if (StartsHaggling(customer, _packBill))
            return;
        customer.Say($"{Rupees(PriceOf(customer.Pack))}. Here, take it.");
        ShowMoney(_packMoney, true);
    }

    private void LeavePackLine(Customer customer)
    {
        _packLine.Remove(customer);
        for (int i = 0; i < _packLine.Count; i++)
            _packLine[i].Walk(0f, 0, null, PackPlaces[i]);
    }

    private void LoseThePatience(float dt)
    {
        for (int i = _queue.Count - 1; i >= 0; i--)
        {
            Customer c = _queue[i];
            if (!c.Arrived || (i == 0 && (_step == Step.HandingOver || _step == Step.Paying)))
                continue;
            if (GetsAngry(c, i == 0 ? dt : dt * 0.6f, i == 0))
            {
                LeaveQueue(c);
                GoOpposite(c, Rivals[GD.RandRange(0, Rivals.Count - 1)]);
            }
        }

        Customer buyer = AtDisplay;
        if (buyer != null && !buyer.ToldPrice && GetsAngry(buyer, dt * 2f, true))
        {
            MeatPacket pack = buyer.PutBackPack();
            _display.Put(pack);
            LeavePackLine(buyer);
            GoOpposite(buyer, Rivals[GD.RandRange(0, Rivals.Count - 1)]);
        }
    }

    private bool GetsAngry(Customer c, float time, bool first)
    {
        float before = c.Patience;
        c.Patience -= time;
        if (before > 45f && c.Patience <= 45f)
            c.Say(first ? "Please hurry, I am getting late." : "Too much waiting here...");
        if (c.Patience > 0f)
            return false;
        c.Say("Leave it, I will buy opposite.");
        Today.LostSlow++;
        ChangeTrust(c, -12f);
        ChangeStars(-0.15f);
        return true;
    }

    private void LeaveQueue(Customer customer)
    {
        if (_queue[0] == customer)
        {
            _step = Step.NoCustomer;
            _orderLabel.Text = "";
        }
        _queue.Remove(customer);
        for (int i = 0; i < _queue.Count; i++)
            _queue[i].Walk(0f, 0, null, Places[i]);
    }

    // ---- Serving ----

    private void TakeOrder(Customer customer)
    {
        _step = Step.Waiting;
        Sfx.Play("bell");
        string wash = customer.WantsWashed ? " Wash the meat too." : "";
        customer.Say(Hello(customer) + (customer.Grams is 500 or 1000
            ? $"No pack ready? Then cut {Spoken(customer.Grams)} {customer.Wants.DisplayName.ToLower()} for me."
            : $"I need {Spoken(customer.Grams)} {customer.Wants.DisplayName.ToLower()}. Please cut it fresh.") + wash);
        _orderLabel.Text = $"ORDER\n{customer.Wants.DisplayName}   {Written(customer.Grams)}{(customer.WantsWashed ? "\nWashed" : "")}";
    }

    public void SayNoStock(Customer customer)
    {
        if (customer != Front || !CanRefuse)
            return;
        customer.Say("No stock? Okay, I will go opposite.");
        ChangeTrust(customer, -6f);
        Today.LostNoStock++;
        ChangeStars(-0.07f);
        LeaveQueue(customer);
        GoOpposite(customer, Rivals[GD.RandRange(0, Rivals.Count - 1)]);
    }

    // Called at the covers. If it fits the waiting order it is packed for that customer (who watches the scale);
    // otherwise half a kilo or one kilo becomes a ready pack for the display.
    public void Pack(Hands hands)
    {
        if (Weigher.Pieces.Count == 0)
        {
            Tell("Put the meat on the scale first");
            return;
        }
        MeatType type = Weigher.Pieces[0].Type;
        if (Weigher.Pieces.Exists(p => p.Type != type))
        {
            Tell("Two kinds of meat are mixed on the scale");
            return;
        }

        int grams = Weigher.Grams;
        Customer customer = _step == Step.Waiting ? Front : null;
        bool forCustomer = customer != null && type == customer.Wants && Fits(grams, customer.Grams);
        if (!forCustomer)
        {
            int label = Fits(grams, 500) ? 500 : Fits(grams, 1000) ? 1000 : 0;
            if (label > 0)
                MakeReadyPack(hands, type, label, grams);
            else if (customer == null)
                Tell($"This is {grams} g. Ready packs are 500 g or 1 kg");
            else if (type != customer.Wants)
                customer.Say($"I asked for {customer.Wants.DisplayName.ToLower()}, not {type.DisplayName.ToLower()}!");
            else if (grams < customer.Grams)
                customer.Say($"That is only {grams} g. Please add a little more.");
            else
                customer.Say($"That is {grams} g. I asked only for {Written(customer.Grams)}.");
            return;
        }

        int asked = customer.Grams;
        if (customer.WantsWashed && Weigher.Pieces.Exists(p => !p.Washed))
        {
            customer.Say("Please wash the meat first, at the tap.");
            return;
        }
        _packedAge = Weigher.Pieces.Max(p => p.Age);
        foreach (MeatPiece piece in Weigher.Pieces)
            piece.QueueFree();
        Weigher.Pieces.Clear();

        _packedGrams = grams;
        _bill = Mathf.RoundToInt(customer.Wants.PricePerKg * asked / 1000f);
        _step = Step.HandingOver;
        customer.Say("Yes, that is fine.");
        Sfx.Play("wrap");
        Node3D parcel = MeatDecor.Parcel(grams / 1000f);
        AddChild(parcel);
        hands.GiveParcel(parcel);

        int extra = grams - asked;
        Today.ExtraGrams += Mathf.Max(extra, 0);
        Tell(extra == 0 ? "Exact weight! Perfect cut." : extra > 0 ? $"{extra} g given extra" : "Packed");
    }

    private bool Fits(int grams, int wanted) =>
        grams >= wanted - Mathf.Max(10f, wanted * LeastShort) && grams <= wanted + Mathf.Max(20f, wanted * MostExtra);

    private void MakeReadyPack(Hands hands, MeatType type, int label, int grams)
    {
        int age = Weigher.Pieces.Max(p => p.Age);
        foreach (MeatPiece piece in Weigher.Pieces)
            piece.QueueFree();
        Weigher.Pieces.Clear();

        MeatPacket pack = MeatPacket.Make(type, label, grams);
        pack.Age = age;
        Sfx.Play("wrap");
        AddChild(pack);
        pack.GlobalPosition = Weigher.TrayPoint;
        hands.TakePack(pack);
        Today.ExtraGrams += Mathf.Max(grams - label, 0);
        Tell($"{type.DisplayName} {(label >= 1000 ? "1 kg" : "1/2 kg")} pack ready. Put it on the display");
    }

    public void HandOver(Node3D parcel)
    {
        Front.Carry(parcel);
        _step = Step.Paying;
        if (StartsHaggling(Front, _bill))
            return;
        Front.Say($"{Rupees(_bill)}? Here, take it.");
        ShowMoney(_money, true);
    }

    public void CollectMoney(Node3D money)
    {
        if (money == _packMoney)
        {
            CollectPackMoney();
            return;
        }
        if (_step != Step.Paying || _queue[0].Offer > 0)
            return;
        Sfx.Play("cash");
        ShowMoney(_money, false);
        Customer customer = _queue[0];
        Cash += _bill;
        Today.Sales += _bill;
        Today.Served++;
        Tell($"+ {Rupees(_bill)}");

        bool exact = Mathf.Abs(_packedGrams - customer.Grams) <= 5;
        string complaint = Judge(customer, _packedAge);
        _dirt = Mathf.Min(100f, _dirt + 4f);
        customer.Say(complaint != "" ? complaint : exact ? "Correct weight! I will come again." : "Thank you!");
        if (complaint == "")
        {
            ChangeStars((exact ? 0.06f : 0.03f) + (customer.Patience > 100f ? 0.02f : 0f));
            ChangeTrust(customer, exact ? 9f : 5f);
        }
        LeaveQueue(customer);
        WalkHomeSlowly(customer);
    }

    private void CollectPackMoney()
    {
        Customer customer = AtDisplay;
        if (customer == null || !customer.ToldPrice || customer.Offer > 0)
            return;
        ShowMoney(_packMoney, false);
        int bill = _packBill;
        string complaint = Judge(customer, customer.Pack.Age);
        Cash += bill;
        Today.Sales += bill;
        Today.Served++;
        Today.ReadySold++;
        Tell($"+ {Rupees(bill)}");
        customer.Say(complaint == "" ? "Thank you!" : complaint);
        Sfx.Play("cash");
        _dirt = Mathf.Min(100f, _dirt + 4f);
        if (complaint == "")
        {
            ChangeStars(0.03f);
            ChangeTrust(customer, 5f);
        }
        LeavePackLine(customer);
        WalkHomeSlowly(customer);
    }

    private static void WalkHomeSlowly(Customer customer) =>
        customer.Walk(0f, 1.2, () => WalkHome(customer, StreetZ), customer.Position + new Vector3(-0.7f, 0, -0.5f));

    // ---- Vendor and prices (used by the shop book) ----

    public float StockKg(MeatType type) => _bins[type].TotalKg;
    public string PackCount(MeatType type) => $"{_display.Count(type, 500)} + {_display.Count(type, 1000)}" +
        (_freezer.Packs.Any(p => p.Type == type) ? $"  (freezer {_freezer.Count(type, 500)} + {_freezer.Count(type, 1000)})" : "");
    public int OldestMeat(MeatType type) => _bins[type].Oldest;
    public int StockPieces(MeatType type) => _bins[type].Stock;
    public int Coming(MeatType type) => _coming[type];
    public int VendorPrice(MeatType type) => _vendorPrice[type];
    public int OrderCost(MeatType type) => Mathf.RoundToInt(type.WholeKg * type.PiecesPerOrder * _vendorPrice[type]);

    // Returns why it did not work, or an empty text when the order is placed.
    public string OrderFromVendor(MeatType type)
    {
        int cost = OrderCost(type);
        StorageBin bin = _bins[type];
        if (bin.Stock + _coming[type] + type.PiecesPerOrder > bin.Most)
            return $"The {type.DisplayName.ToLower()} storage is full";
        if (cost > Cash)
            return $"Not enough cash: {Rupees(cost)} needed";

        float kg = type.WholeKg * type.PiecesPerOrder;
        float had = bin.TotalKg + _coming[type] * type.WholeKg;
        _costPerKg[type] = (_costPerKg[type] * had + cost) / (had + kg);
        Cash -= cost;
        Today.Bought += cost;
        _coming[type] += type.PiecesPerOrder;
        if (!_van.Busy)
            _van.Deliver(VendorSeconds, Unload);
        Sfx.Play("cash");
        return "";
    }

    private void Unload()
    {
        var came = new List<string>();
        foreach (MeatType type in Menu)
        {
            if (_coming[type] == 0)
                continue;
            _bins[type].Add(_coming[type]);
            came.Add($"{_coming[type]} {type.DisplayName.ToLower()}");
            _coming[type] = 0;
        }
        if (came.Count > 0)
            Tell("Vendor delivered: " + string.Join(", ", came));
    }

    public void ChangePrice(MeatType type, int by)
    {
        type.PricePerKg = Mathf.Clamp(type.PricePerKg + by, 10f, _usualPrice[type] * 2f);
        ShowRates();
    }

    // A new shop starts with the normal prices again.
    public void ResetPrices()
    {
        foreach (MeatType type in Menu)
            type.PricePerKg = _usualPrice[type];
    }

    private void ShowRates()
    {
        _rates.Text = "TODAY'S RATE  (1 KG)\n\n" + string.Join("\n", Menu.Select(t => $"{t.DisplayName.ToUpper()}   {Rupees(t.PricePerKg)}"));
    }

    // ---- Closing ----

    private float StockValue() => Menu.Sum(t => (_bins[t].TotalKg + _coming[t] * t.WholeKg) * _costPerKg[t]) + _freezer.Packs.Sum(p => p.Kg * _costPerKg[p.Type]);

    // What would be thrown away if the shop closed now.
    public string LeftOutside()
    {
        float kg = GetChildren().OfType<MeatPiece>().Where(p => p.Visible && !p.IsQueuedForDeletion()).Sum(p => p.WeightKg);
        int packs = _display.Packs.Count + _hands.CarriedPacks.Count;
        return kg < 0.01f && packs == 0 ? "" : $"Still outside: {kg:0.0} kg cut meat and {packs} packs. They will be thrown away!";
    }

    public void CloseShop()
    {
        // Meat left outside the cold storage is spoiled by the morning.
        foreach (MeatPiece piece in GetChildren().OfType<MeatPiece>().Where(p => p.Visible && !p.IsQueuedForDeletion()).ToList())
        {
            Today.Wasted += piece.WeightKg * _costPerKg[piece.Type];
            piece.QueueFree();
        }
        foreach (MeatPacket pack in _hands.CarriedPacks)
            Today.Wasted += pack.Kg * _costPerKg[pack.Type];
        foreach (MeatPacket pack in _display.Packs.ToList())
        {
            Today.Wasted += pack.Kg * _costPerKg[pack.Type];
            _display.Remove(pack);
            pack.QueueFree();
        }
        _hands.Empty();
        Weigher.Pieces.Clear();

        Today.ClosingStock = StockValue();
        Today.Rent = RentPerDay;
        Today.Power = PowerPerDay;
        Today.Wages = HasHelper ? HelperWage : 0f;
        Cash -= RentPerDay + PowerPerDay + Today.Wages;
        DaysDone++;
        TotalProfit += Today.Profit;
        bool closedDown = Cash < ClosedDownAt;
        if (closedDown) DeleteSave();
        else SaveGame();
        _book.ShowReport(Today, closedDown);
    }

    public void NextDay()
    {
        Today = new Ledger { Day = Today.Day + 1, OpeningStock = StockValue() };
        _hour = PrepareHour;
        _wasOpen = false;
        _nextCustomer = 4;
        foreach (RivalShop rival in Rivals)
            rival.NewDay();
        foreach (MeatType type in Menu)
            _vendorPrice[type] = Mathf.RoundToInt(type.VendorPricePerKg * (float)GD.RandRange(0.92, 1.1) * (FestivalOn(Today.Day) != null ? 1.12f : 1f));
        NightPasses();
    }

    // ---- Small helpers ----

    private void ChangeStars(float by) => Stars = Mathf.Clamp(Stars + by, 1f, 5f);

    private static void ShowMoney(Node3D money, bool show)
    {
        money.Visible = show;
        ((CollisionObject3D)money).CollisionLayer = show ? 1u : 0u;
    }

    private void Tell(string text)
    {
        _message.Text = text;
        _messageTime = 5;
    }

    public static string Rupees(float amount) => amount < 0 ? $"-₹{Mathf.RoundToInt(-amount):N0}" : $"₹{Mathf.RoundToInt(amount):N0}";

    private static string Written(int grams) => grams >= 1000 ? $"{grams / 1000f:0.##} kg" : $"{grams} g";

    private static string Spoken(int grams) => grams switch
    {
        250 => "quarter kg",
        500 => "half kg",
        1000 => "one kg",
        _ => $"{grams} grams of",
    };
}
