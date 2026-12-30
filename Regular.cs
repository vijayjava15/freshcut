// A neighbour who comes back, and remembers how you treated them.
public class Regular
{
    public string Name;
    public bool Woman;
    public int Seed;        // always the same face
    public int Likes;       // place in the menu
    public int Grams;
    public float Trust = 40f; // 0 to 100
    public bool CameToday;

    public static Regular[] Neighbours() => new Regular[]
    {
        new() { Name = "Murugan", Seed = 11, Likes = 1, Grams = 500 },
        new() { Name = "Lakshmi", Seed = 23, Woman = true, Likes = 0, Grams = 1000 },
        new() { Name = "Ibrahim", Seed = 35, Likes = 2, Grams = 1000 },
        new() { Name = "Mary", Seed = 47, Woman = true, Likes = 2, Grams = 500 },
        new() { Name = "Selvam", Seed = 59, Likes = 0, Grams = 450 },
        new() { Name = "Fathima", Seed = 61, Woman = true, Likes = 1, Grams = 750 },
        new() { Name = "Kumar", Seed = 73, Likes = 0, Grams = 500 },
        new() { Name = "Priya", Seed = 89, Woman = true, Likes = 0, Grams = 300 },
    };
}
