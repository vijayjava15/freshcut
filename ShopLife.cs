using Godot;
using System.Collections.Generic;
using System.Linq;

// The part of the shop that goes beyond one order: neighbours, bargaining, clean hands, busy days, upgrades, the helper, saving.
public partial class ShopGame
{
    public const string SaveFile = "user://first_cut.save";
    private static readonly string[] Weekdays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
    private static readonly string[] Festivals = { "Pongal", "Ramzan", "Deepavali", "Christmas" };

    [Export] public float HelperWage = 250f;

    private Regular[] _regulars = Regular.Neighbours();
    private readonly HashSet<string> _bought = new();
    private readonly Dictionary<MeatType, int> _roomBefore = new();
    private MeatType _lastCut;
    private float _dirt;
    private Person _helper;
    private float _helperNext;
    private Node3D _water;
    private double _waterTime;
    private int _packBill, _packedAge;

    public int DaysDone { get; private set; }
    public float TotalProfit { get; private set; }

    // ---- Busy days ----

    public string DayName => FestivalOn(Today.Day) is { } festival ? $"{Weekdays[(Today.Day - 1) % 7]}, {festival}" : Weekdays[(Today.Day - 1) % 7];

    private static string FestivalOn(int day) => day % 12 == 0 ? Festivals[(day / 12 - 1) % Festivals.Length] : null;

    private static bool IsRush(int day) => day % 7 == 0 || FestivalOn(day) != null;

    private float RushFactor => FestivalOn(Today.Day) != null ? 0.45f : Today.Day % 7 == 0 ? 0.6f : 1f;

    // ---- Neighbours ----

    private void MakeItPersonal(Customer customer)
    {
        if (IsRush(Today.Day) && GD.Randf() < 0.35f)
            customer.Wants = Menu[1]; // mutton for the holiday
        customer.Haggles = GD.Randf() < 0.2f;
        customer.WantsWashed = GD.Randf() < 0.3f;

        List<Regular> free = _regulars.Where(r => !r.CameToday).ToList();
        if (free.Count == 0 || GD.Randf() > 0.4f)
            return;
        Regular regular = free[GD.RandRange(0, free.Count - 1)];
        regular.CameToday = true;
        customer.Regular = regular;
        customer.Wants = Menu[regular.Likes];
        customer.Grams = regular.Grams;
        customer.Haggles = regular.Trust < 65f && GD.Randf() < 0.25f;
    }

    private static string Hello(Customer customer) => customer.Regular == null ? "" :
        customer.Regular.Trust >= 60f ? $"Vanakkam! {customer.Regular.Name} here, the usual. " : $"Vanakkam, I am {customer.Regular.Name}. ";

    private static void ChangeTrust(Customer customer, float by)
    {
        if (customer.Regular != null)
            customer.Regular.Trust = Mathf.Clamp(customer.Regular.Trust + by, 0f, 100f);
    }

    public string NeighbourNews()
    {
        var friends = _regulars.Where(r => r.Trust >= 60f).Select(r => r.Name).ToList();
        var upset = _regulars.Where(r => r.Trust < 25f).Select(r => r.Name).ToList();
        string text = friends.Count > 0 ? "Trust you: " + string.Join(", ", friends) : "No loyal customers yet";
        return upset.Count > 0 ? text + "     Unhappy: " + string.Join(", ", upset) : text;
    }

    // What the customer thinks of the meat and of you. Empty when all is well.
    private string Judge(Customer customer, int age)
    {
        if (age >= 3)
        {
            ChangeStars(-0.12f);
            ChangeTrust(customer, -18f);
            return "This meat is old! I will remember.";
        }
        if (_dirt > 60f)
        {
            ChangeStars(-0.07f);
            ChangeTrust(customer, -8f);
            return "Your hands and knife are dirty. Please wash them.";
        }
        if (age == 2 && GD.Randf() < 0.35f)
        {
            ChangeStars(-0.03f);
            ChangeTrust(customer, -4f);
            return "Is this from today? Hmm...";
        }
        return "";
    }

    // ---- Bargaining ----

    public bool IsHaggling(Customer customer) => customer.Offer > 0 && (customer == Front || customer == AtDisplay);

    // Returns true when the customer starts to bargain instead of paying.
    private static bool StartsHaggling(Customer customer, int bill)
    {
        if (!customer.Haggles || bill < 60)
            return false;
        customer.Haggles = false;
        customer.Offer = Mathf.RoundToInt(bill * (float)GD.RandRange(0.84, 0.92) / 5f) * 5;
        customer.Say($"{Rupees(bill)}? Too much! Give it for {Rupees(customer.Offer)}.");
        return true;
    }

    public void AnswerOffer(Customer customer, bool agree)
    {
        bool atDisplay = customer == AtDisplay;
        int bill = atDisplay ? _packBill : _bill;
        if (agree)
        {
            bill = customer.Offer;
            customer.Say($"Good! {Rupees(bill)}, take it.");
            ChangeTrust(customer, 5f);
        }
        else if (GD.Randf() < 0.7f)
        {
            customer.Say("Okay, okay. Take the full amount.");
            ChangeTrust(customer, -2f);
        }
        else
        {
            customer.Say("So strict! Fine, take it.");
            ChangeTrust(customer, -7f);
            ChangeStars(-0.04f);
        }
        customer.Offer = 0;
        if (atDisplay)
        {
            _packBill = bill;
            ShowMoney(_packMoney, true);
        }
        else
        {
            _bill = bill;
            ShowMoney(_money, true);
        }
    }

    // ---- Clean hands ----

    public string HandsState => _dirt > 60f ? "DIRTY, wash at the tap" : _dirt > 30f ? "used" : "clean";

    public void KnifeTouched(MeatType type)
    {
        bool mixed = _lastCut != null && _lastCut != type; // chicken on the knife, then beef: that is how people get ill
        _dirt = Mathf.Min(100f, _dirt + (mixed ? 16f : 3.5f));
        _lastCut = type;
    }

    public void Wash(IReadOnlyList<MeatPiece> held)
    {
        _dirt = 0f;
        _lastCut = null;
        foreach (MeatPiece piece in held)
            piece.Washed = true;
        _waterTime = 1.6;
        Sfx.Play("water");
        Tell(held.Count > 0 ? "Meat, hands and knife washed" : "Hands and knife washed");
    }

    // ---- Upgrades ----

    public float KnifeEffort => _bought.Contains("knife") ? 0.6f : 1f;
    private float SignPull => _bought.Contains("sign") ? 1.25f : 1f;
    public bool HasHelper => _helper != null;

    public static readonly (string Id, string Name, string Does, int Price)[] Upgrades =
    {
        ("knife", "Sharper knives", "less effort for every cut", 2500),
        ("storage", "Bigger storage", "half as much again in each box", 4000),
        ("sign", "New signboard", "more people notice you", 3000),
    };

    public bool Owns(string id) => _bought.Contains(id);

    public string BuyUpgrade(string id, int price)
    {
        if (Cash < price)
            return $"Not enough cash: {Rupees(price)} needed";
        Cash -= price;
        Today.Improvements += price;
        _bought.Add(id);
        ApplyUpgrades();
        Sfx.Play("cash");
        return "";
    }

    private void ApplyUpgrades()
    {
        foreach (MeatType type in Menu)
        {
            _roomBefore.TryAdd(type, _bins[type].Most);
            _bins[type].Most = Owns("storage") ? Mathf.CeilToInt(_roomBefore[type] * 1.5f) : _roomBefore[type];
        }
    }

    // The helper turns whole pieces into ready packs, at his own pace. He is paid every evening he worked.
    public void HireHelper(bool hire)
    {
        if (hire == HasHelper)
            return;
        if (!hire)
        {
            _helper.QueueFree();
            _helper = null;
            return;
        }
        _helper = Person.Make(true, seed: 404);
        _helper.Position = new Vector3(2.45f, 0, -0.25f);
        _helper.Rotation = new Vector3(0, Mathf.Pi, 0);
        AddChild(_helper);
        _helperNext = _hour + 0.7f;
    }

    private void HelperWorks()
    {
        if (!HasHelper || _hour < _helperNext || _hour >= CloseHour - 1f)
            return;
        _helperNext = _hour + 1.25f;
        MeatType type = Menu.Where(t => _bins[t].Stock > 1).OrderBy(t => _display.Packs.Count(p => p.Type == t)).FirstOrDefault();
        if (type == null || _display.Room < 4)
            return;

        (float kg, int age) = _bins[type].TakeWholeForPacking();
        int made = 0;
        while (kg >= 0.5f && _display.Room > 0)
        {
            int label = kg >= 1f && made % 2 == 1 ? 1000 : 500;
            MeatPacket pack = MeatPacket.Make(type, label, label);
            pack.Age = age;
            _display.Put(pack);
            kg -= label / 1000f;
            made++;
        }
        Today.Wasted += kg * _costPerKg[type]; // trimmings
        Sfx.Play("chop", -10f);
        Tell($"Your helper packed {made} {type.DisplayName.ToLower()} packs");
    }

    private void LifeGoesOn(double delta)
    {
        HelperWorks();
        _waterTime -= delta;
        _water.Visible = _waterTime > 0;
    }

    // ---- Night and saving ----

    private void NightPasses()
    {
        float bad = 0f;
        foreach (MeatType type in Menu)
        {
            float kg = _bins[type].Night();
            Today.Wasted += kg * _costPerKg[type];
            bad += kg;
        }
        foreach (MeatPacket pack in _freezer.Packs.ToList())
        {
            pack.Age++;
            if (pack.Age < StorageBin.SpoiledAt)
                continue;
            Today.Wasted += pack.Kg * _costPerKg[pack.Type];
            bad += pack.Kg;
            _freezer.Remove(pack);
            pack.QueueFree();
        }
        foreach (Regular regular in _regulars)
            regular.CameToday = false;
        _dirt = 0f;
        _helperNext = OpenHour;

        string news = $"{DayName}, 6 AM. Put the packs out and prepare more before 7";
        if (bad > 0.05f)
            news = $"{bad:0.0} kg of old meat went bad and was thrown away. {news}";
        else if (IsRush(Today.Day))
            news = $"{DayName}! Many people will come today. Prepare plenty";
        else if (IsRush(Today.Day + 1))
            news = $"Tomorrow is {FestivalOn(Today.Day + 1) ?? "Sunday"}: order extra meat today";
        Tell(news);
    }

    public static bool HasSave => FileAccess.FileExists(SaveFile);

    public static void DeleteSave()
    {
        if (HasSave)
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SaveFile));
    }

    // Written every evening when the day is closed.
    private void SaveGame()
    {
        var types = new Godot.Collections.Array();
        foreach (MeatType type in Menu)
            types.Add(new Godot.Collections.Dictionary { ["price"] = type.PricePerKg, ["cost"] = _costPerKg[type], ["coming"] = _coming[type], ["bin"] = _bins[type].ToData() });
        var packs = new Godot.Collections.Array();
        foreach (MeatPacket pack in _freezer.Packs)
            packs.Add(new Vector4I(System.Array.IndexOf(Menu, pack.Type), pack.Label, pack.Grams, pack.Age));
        var data = new Godot.Collections.Dictionary
        {
            ["version"] = 1, ["day"] = Today.Day, ["cash"] = Cash, ["stars"] = Stars, ["days_done"] = DaysDone, ["profit"] = TotalProfit,
            ["types"] = types, ["packs"] = packs, ["bought"] = _bought.ToArray(), ["helper"] = HasHelper, ["trust"] = _regulars.Select(r => r.Trust).ToArray(),
        };
        using FileAccess file = FileAccess.Open(SaveFile, FileAccess.ModeFlags.Write);
        if (file == null)
            Tell("The game could not be saved");
        else
            file.StoreVar(data);
    }

    // Puts the saved evening back and starts the next morning. False when there is nothing usable.
    public bool LoadGame()
    {
        using FileAccess file = FileAccess.Open(SaveFile, FileAccess.ModeFlags.Read);
        if (file == null || file.GetVar().Obj is not Godot.Collections.Dictionary data || data["version"].AsInt32() != 1)
            return false;

        foreach (MeatPiece piece in GetChildren().OfType<MeatPiece>().ToList())
            piece.QueueFree();
        Cash = data["cash"].AsSingle();
        Stars = data["stars"].AsSingle();
        DaysDone = data["days_done"].AsInt32();
        TotalProfit = data["profit"].AsSingle();
        Today = new Ledger { Day = data["day"].AsInt32() };

        var types = data["types"].AsGodotArray();
        for (int i = 0; i < Menu.Length; i++)
        {
            var saved = types[i].AsGodotDictionary();
            Menu[i].PricePerKg = saved["price"].AsSingle();
            _costPerKg[Menu[i]] = saved["cost"].AsSingle();
            _bins[Menu[i]].FromData(saved["bin"].AsGodotDictionary());
            if (saved["coming"].AsInt32() > 0)
                _bins[Menu[i]].Add(saved["coming"].AsInt32()); // the vendor came in the evening
        }
        foreach (Variant saved in data["packs"].AsGodotArray())
        {
            Vector4I p = saved.AsVector4I();
            MeatPacket pack = MeatPacket.Make(Menu[p.X], p.Y, p.Z);
            pack.Age = p.W;
            _freezer.Put(pack);
        }
        foreach (string id in data["bought"].AsStringArray())
            _bought.Add(id);
        ApplyUpgrades();
        float[] trust = data["trust"].AsFloat32Array();
        for (int i = 0; i < _regulars.Length && i < trust.Length; i++)
            _regulars[i].Trust = trust[i];
        _firstEver = false;
        ShowRates();
        NextDay();
        HireHelper(data["helper"].AsBool());
        return true;
    }
}
