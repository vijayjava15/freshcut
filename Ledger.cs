using System.Collections.Generic;

// One day's money. Meat used is worked out like a real shop does it:
// stock in the morning + bought from the vendor - stock at closing.
public class Ledger
{
    public int Day;
    public float Sales, OpeningStock, Bought, ClosingStock, Wasted, Rent, Power, Wages, Improvements;
    public int Served, ReadySold, LostSlow, LostNoStock, WentOpposite, ExtraGrams;

    public float MeatUsed => OpeningStock + Bought - ClosingStock;
    public float Profit => Sales - MeatUsed - Rent - Power - Wages - Improvements;
}
