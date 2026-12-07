using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal sealed partial class Farm(FarmArt art, FarmAudio audio)
{
    private const int MapWidth = 864;
    private const int MapHeight = 560;
    private const float DaySeconds = 125;
    private const float NightSeconds = 65;
    private static readonly Vector2 Lake = new(688, 325);
    private static readonly Vector2 Dock = new(588, 328);
    private static readonly Vector2 Bobber = new(617, 331);
    private static readonly Vector2 Start = new(298, 278);
    private static readonly Vector2 HorseHome = new(101, 388);

    private enum Crop { Corn, Tomato, Sunflower }
    private enum Tool { Corn, Tomato, Sunflower, Water, Rod }
    private enum Place { Home, Bakery, Coffee, Smith, Pub, Stable }
    private enum Menu { None, Pause, Help, Satchel, Counter }
    private enum Fishing { None, Waiting, Bite }

    private sealed class Plot(Vector2 position, Crop? crop = null, float growth = 0)
    {
        public readonly Vector2 Position = position;
        public Crop? Crop = crop;
        public float Growth = growth;
        public bool Wet;
        public bool Ripe => Growth >= 1;
    }

    private sealed class FruitTree(Vector2 position, Art sprite, string fruit)
    {
        public readonly Vector2 Position = position;
        public readonly Art Sprite = sprite;
        public readonly string Fruit = fruit;
        public bool Bearing = true;
    }

    private sealed record Building(Place Place, string Name, Vector2 Base, Art Sprite, Rectangle Source, float Scale)
    {
        public Rectangle Footprint => new(Base.X - Source.Width * Scale / 2 + 5, Base.Y - 27,
            Source.Width * Scale - 10, 28);
        public Vector2 Door => Base + new Vector2(0, 13);
    }

    private sealed record Target(Vector2 Position, string Prompt, Action Use);
    private sealed record Choice(string Label, Action Use);
    private sealed record Animal(string Name, Art Sprite, Vector2 Home, Vector2 Range, float Phase, string Greeting)
    {
        public Vector2 Position(float time) => Home + new Vector2(
            MathF.Sin(time * 0.39f + Phase) * Range.X,
            MathF.Sin(time * 0.28f + Phase * 1.7f) * Range.Y);
        public bool FacesLeft(float time) => MathF.Cos(time * 0.39f + Phase) < 0;
    }

    private static readonly Building[] Buildings =
    [
        new(Place.Home, "Farmhouse", new(133, 155), Art.Home, new(18, 10, 173, 155), 0.75f),
        new(Place.Bakery, "Crumb Bakery", new(282, 150), Art.Houses, new(333, 0, 100, 146), 0.9f),
        new(Place.Coffee, "Fern Coffee", new(402, 150), Art.Houses, new(541, 0, 112, 146), 0.9f),
        new(Place.Smith, "Blacksmith", new(533, 150), Art.Smith, new(0, 0, 144, 96), 0.82f),
        new(Place.Pub, "The Lantern Pub", new(681, 150), Art.Houses, new(15, 0, 179, 145), 0.8f),
        new(Place.Stable, "Stable", new(106, 370), Art.Stable, new(22, 8, 79, 69), 1.15f)
    ];

    private static readonly Animal[] Animals =
    [
        new("Kittabug", Art.Kittabug, new(342, 235), new(29, 34), 1.9f, "Kittabug leans into your hand and purrs."),
        new("Shadow", Art.Shadow, new(396, 469), new(25, 12), 0.9f, "Shadow blinks. For a moment, her eyes look like stars."),
        new("Hazel", Art.Cow, new(489, 466), new(31, 14), 1, "Hazel gives a low, contented moo."),
        new("Poppy", Art.Cow, new(520, 497), new(22, 12), 4, "Poppy is busy chewing her supper."),
        new("Truffle", Art.Pig, new(455, 503), new(24, 15), 2, "Truffle snuffles around your boots."),
        new("Fig", Art.Pig, new(527, 518), new(14, 7), 3, "Fig is hunting for something in the clover."),
        new("Clover", Art.Horse, new(75, 410), new(15, 13), 2.1f, "Clover nudges your hand, looking for an apple."),
        new("Pip", Art.Chicken, new(375, 501), new(16, 10), 3, "Pip clucks and goes back to scratching."),
        new("Button", Art.Chicken, new(397, 518), new(17, 11), 5, "Button ruffles her feathers."),
        new("Duck", Art.Duck, new(689, 291), new(42, 22), 1, ""),
        new("Duck", Art.Duck, new(729, 349), new(35, 24), 3, ""),
        new("Duck", Art.Duck, new(665, 366), new(30, 16), 5, "")
    ];

    private static readonly string[] SeedNames = ["Corn", "Tomato", "Sunflower"];
    private static readonly Art[] SeedSprites = [Art.Corn, Art.Tomato, Art.Sunflower];
    private static readonly KeyboardKey[] ToolKeys =
        [KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three, KeyboardKey.Four, KeyboardKey.Five];
    private readonly Plot[] plots = CreatePlots();
    private readonly FruitTree[] orchard =
    [
        new(new(153, 447), Art.Peach, "Peach"),
        new(new(212, 447), Art.Orange, "Orange"),
        new(new(274, 447), Art.Tree, "Avocado"),
        new(new(153, 516), Art.Orange, "Orange"),
        new(new(212, 516), Art.Tree, "Avocado"),
        new(new(274, 516), Art.Peach, "Peach")
    ];
    private readonly Dictionary<string, int> satchel = [];
    private readonly int[] seeds = [8, 8, 8];
    private readonly Random random = new();
    private Vector2 player = Start;
    private Vector2 horse = HorseHome;
    private int direction;
    private int day = 1;
    private int coins = 30;
    private int caught;
    private int selectedMenuItem;
    private float clock;
    private float worldTime;
    private float stepTime;
    private float coffeeTime;
    private float fishTimer;
    private float noticeTime = 8;
    private string notice = "Tend the starter crops or head east to the fishing pier.";
    private Tool tool;
    private Menu menu;
    private Place counter;
    private Fishing fishing;
    private bool moving;
    private bool mounted;
    private bool upgradedCan;
    public bool Quit { get; private set; }
    private bool Night => clock >= DaySeconds;
    private bool Visible(Animal animal) => animal.Sprite != Art.Shadow || Night;
    private static readonly Vector2 Barn = new(489, 436);
    private static readonly Vector2 Coop = new(379, 467);

    private static Plot[] CreatePlots()
    {
        var result = new List<Plot>();
        for (int row = 0; row < 4; row++)
        for (int column = 0; column < 6; column++)
        {
            var position = new Vector2(145 + column * 27, 219 + row * 28);
            bool starter = column >= 3 && row >= 1 && row <= 2;
            result.Add(starter
                ? new Plot(position, (Crop)(column - 3), row == 1 ? 1 : 0.43f)
                : new Plot(position));
        }
        return [.. result];
    }

    public void Update(float dt, Vector2 mouse)
    {
        if (IsKeyPressed(KeyboardKey.F11))
            ToggleBorderlessWindowed();

        if (IsKeyPressed(KeyboardKey.Escape))
        {
            OpenMenu(menu == Menu.None ? Menu.Pause : menu == Menu.Help ? Menu.Pause : Menu.None);
            audio.Update(menu != Menu.None, Night);
            return;
        }

        if (IsKeyPressed(KeyboardKey.Tab) && menu is Menu.None or Menu.Satchel)
        {
            OpenMenu(menu == Menu.None ? Menu.Satchel : Menu.None);
            audio.Update(menu != Menu.None, Night);
            return;
        }

        if (IsKeyPressed(KeyboardKey.M))
            audio.ToggleMute();

        if (menu != Menu.None)
        {
            UpdateMenu(mouse);
            audio.Update(menu != Menu.None, Night);
            return;
        }

        UpdateWorld(dt);
        UpdatePlayer(dt);
        if (IsKeyPressed(KeyboardKey.E) || IsKeyPressed(KeyboardKey.Space))
            FindTarget()?.Use();
        audio.Update(menu != Menu.None, Night);
    }

    private void UpdateWorld(float dt)
    {
        worldTime += dt;
        clock += dt;
        if (clock >= DaySeconds + NightSeconds)
            NextMorning(false);

        noticeTime = Math.Max(0, noticeTime - dt);
        coffeeTime = Math.Max(0, coffeeTime - dt);

        foreach (var plot in plots)
        {
            if (plot.Crop is Crop crop && plot.Wet && !plot.Ripe)
                plot.Growth = Math.Min(1, plot.Growth + dt / (19 + 4 * (int)crop));
        }

        if (fishing == Fishing.None)
            return;

        fishTimer -= dt;
        if (fishTimer > 0)
            return;

        if (fishing == Fishing.Waiting)
        {
            fishing = Fishing.Bite;
            fishTimer = 1.65f;
            audio.Play(Cue.Bite);
        }
        else
        {
            fishing = Fishing.None;
            Tell("The fish slipped away. Cast again from the pier.");
        }
    }

    private void UpdatePlayer(float dt)
    {
        for (int i = 0; i < ToolKeys.Length; i++)
        {
            if (IsKeyPressed(ToolKeys[i]) && tool != (Tool)i)
            {
                tool = (Tool)i;
                audio.Play(Cue.Menu);
                if (fishing != Fishing.None)
                    CancelCast();
            }
        }

        var input = new Vector2(
            Axis(KeyboardKey.D, KeyboardKey.Right) - Axis(KeyboardKey.A, KeyboardKey.Left),
            Axis(KeyboardKey.S, KeyboardKey.Down) - Axis(KeyboardKey.W, KeyboardKey.Up));
        moving = false;
        if (input == Vector2.Zero)
        {
            stepTime = 0;
            return;
        }

        if (fishing != Fishing.None)
            CancelCast();

        direction = Math.Abs(input.X) >= Math.Abs(input.Y) ? (input.X < 0 ? 3 : 2) : (input.Y < 0 ? 1 : 0);
        float speed = mounted ? 151 : coffeeTime > 0 ? 124 : 98;
        var delta = Vector2.Normalize(input) * speed * dt;
        var previous = player;
        var horizontal = player + new Vector2(delta.X, 0);
        if (CanWalk(horizontal))
            player = horizontal;
        var vertical = player + new Vector2(0, delta.Y);
        if (CanWalk(vertical))
            player = vertical;

        moving = player != previous;
        if (moving)
        {
            stepTime -= dt;
            if (stepTime <= 0)
            {
                stepTime = mounted ? 0.19f : 0.28f;
                audio.Play(Cue.Step);
            }
        }
    }

    private static int Axis(KeyboardKey first, KeyboardKey second) =>
        IsKeyDown(first) || IsKeyDown(second) ? 1 : 0;

    private static bool OnDock(Vector2 p) => p.X is >= 543 and <= 600 && p.Y is >= 317 and <= 340;

    private static float LakeDistance(float x, float y)
    {
        float normalizedY = (y - Lake.Y) / 113;
        float centerX = Lake.X + 9 * normalizedY - 11 * normalizedY * normalizedY;
        float normalizedX = (x - centerX) / 135;
        return normalizedX * normalizedX + normalizedY * normalizedY;
    }

    private bool CanWalk(Vector2 p)
    {
        if (p.X < 26 || p.X > MapWidth - 26 || p.Y < 26 || p.Y > MapHeight - 24)
            return false;
        if (LakeDistance(p.X, p.Y) < 1.03f && !OnDock(p))
            return false;
        if (Buildings.Any(b => CheckCollisionPointRec(p, b.Footprint)))
            return false;
        if (CheckCollisionPointRec(p, new Rectangle(Barn.X - 35, Barn.Y - 27, 70, 28))
            || CheckCollisionPointRec(p, new Rectangle(Coop.X - 22, Coop.Y - 16, 44, 17)))
            return false;
        if (Fences.Any(fence => p.X >= fence.Left && p.X <= fence.Right && Math.Abs(p.Y - fence.Y) < 3))
            return false;
        return !orchard.Any(tree => Vector2.DistanceSquared(tree.Position, p) < 45);
    }

    private Target? FindTarget()
    {
        if (fishing != Fishing.None)
            return new Target(Dock, fishing == Fishing.Bite ? "Reel in!" : "Pull in the line", Reel);

        Target? best = null;
        float nearest = float.MaxValue;
        void Offer(Vector2 position, float radius, string prompt, Action action)
        {
            float distance = Vector2.DistanceSquared(player, position);
            if (distance <= radius * radius && distance < nearest)
            {
                best = new Target(position, prompt, action);
                nearest = distance;
            }
        }

        foreach (var plot in plots)
        {
            if (Vector2.DistanceSquared(player, plot.Position) <= 22 * 22)
                Offer(plot.Position, 22, PlotPrompt(plot), () => Tend(plot));
        }
        foreach (var tree in orchard)
        {
            if (Vector2.DistanceSquared(player, tree.Position) <= 26 * 26)
                Offer(tree.Position, 26, tree.Bearing ? $"Pick {tree.Fruit.ToLowerInvariant()}" : "Check tree", () => Pick(tree));
        }
        foreach (var building in Buildings)
            Offer(building.Door, 27, $"Visit {building.Name}", () => Visit(building.Place));
        foreach (var animal in Animals)
        {
            if (animal.Greeting.Length > 0 && Visible(animal))
                Offer(animal.Position(worldTime), 19, $"Pet {animal.Name}", () => Pet(animal));
        }

        if (mounted)
            Offer(player, 1, "Dismount Bramble", Ride);
        else
            Offer(horse, 22, "Ride Bramble", Ride);
        Offer(Dock, 24, tool == Tool.Rod ? "Cast fishing line" : "Fish here with tool 5", Cast);
        return best;
    }

    private string PlotPrompt(Plot plot)
    {
        if (plot.Crop is Crop crop)
        {
            if (plot.Ripe)
                return $"Harvest {SeedNames[(int)crop].ToLowerInvariant()}";
            return plot.Wet ? "Check growing crop" : tool == Tool.Water ? "Water crop" : "Water with tool 4";
        }
        return tool <= Tool.Sunflower ? $"Plant {SeedNames[(int)tool].ToLowerInvariant()}" : "Select a seed with 1-3";
    }

    private void Tend(Plot plot)
    {
        if (mounted)
            return;

        if (plot.Crop is Crop crop)
        {
            if (plot.Ripe)
            {
                Add(SeedNames[(int)crop]);
                seeds[(int)crop]++;
                plot.Crop = null;
                plot.Growth = 0;
                plot.Wet = false;
                audio.Play(Cue.Harvest);
                Tell($"{SeedNames[(int)crop]} harvested. You saved a seed for next time.");
            }
            else if (plot.Wet)
                Tell($"{SeedNames[(int)crop]} is growing ({Math.Max(1, (int)(100 * plot.Growth))}%).");
            else if (tool == Tool.Water)
            {
                plot.Wet = true;
                if (upgradedCan)
                {
                    foreach (var neighbor in plots)
                    {
                        if (neighbor.Crop.HasValue && !neighbor.Ripe
                            && Vector2.DistanceSquared(neighbor.Position, plot.Position) <= 28 * 28)
                            neighbor.Wet = true;
                    }
                }
                audio.Play(Cue.Water);
                Tell(upgradedCan ? "You watered this crop and its neighbors." : "Watered. This crop will grow on its own.");
            }
            else
                Tell("This crop needs water. Press 4 for the watering can.");
            return;
        }

        if (tool > Tool.Sunflower)
        {
            Tell("Choose a seed with 1, 2, or 3.");
            return;
        }
        int index = (int)tool;
        if (seeds[index] == 0)
        {
            Tell("You're out of those seeds. The bakery sells a mixed pouch.");
            return;
        }
        seeds[index]--;
        plot.Crop = (Crop)index;
        audio.Play(Cue.Plant);
        Tell($"{SeedNames[index]} planted. Press 4 and water it to start growth.");
    }

    private void Pick(FruitTree tree)
    {
        if (!tree.Bearing)
        {
            Tell("This tree will have more fruit in the morning.");
            return;
        }
        tree.Bearing = false;
        Add(tree.Fruit);
        audio.Play(Cue.Harvest);
        Tell($"Picked {tree.Fruit.ToLowerInvariant()}. The bakery buys orchard fruit.");
    }

    private void Pet(Animal animal)
    {
        audio.Play(Cue.Pet);
        Tell(animal.Greeting);
    }

    private void Ride()
    {
        mounted = !mounted;
        if (!mounted)
            horse = player;
        audio.Play(Cue.Pet);
        Tell(mounted ? "Bramble is ready to ride. Press E to dismount." : "Bramble settles in to graze.");
    }

    private void Cast()
    {
        if (tool != Tool.Rod)
        {
            Tell("Press 5 for the fishing rod, then cast from the pier.");
            return;
        }
        fishing = Fishing.Waiting;
        fishTimer = 1.6f + random.NextSingle() * 2.2f;
        audio.Play(Cue.Cast);
    }

    private void Reel()
    {
        if (fishing != Fishing.Bite)
        {
            CancelCast();
            return;
        }
        string fish = caught == 0 || random.NextSingle() < (Night ? 0.65f : 0.3f) ? "Zizzlefish" : "Silverfin";
        caught++;
        Add(fish);
        audio.Play(Cue.Catch);
        Tell($"Caught a {fish}! The Lantern Pub buys fresh fish.");
        fishing = Fishing.None;
    }

    private void CancelCast()
    {
        fishing = Fishing.None;
        Tell("You reeled in the line.");
    }

    private void Visit(Place place)
    {
        counter = place;
        noticeTime = 0;
        audio.Play(Cue.Door);
        OpenMenu(Menu.Counter, false);
    }

    private void NextMorning(bool rested)
    {
        day++;
        clock = 0;
        foreach (var tree in orchard)
            tree.Bearing = true;

        if (rested)
        {
            foreach (var plot in plots)
                if (plot.Wet)
                    plot.Growth = 1;
            if (mounted)
            {
                mounted = false;
                horse = player;
            }
            player = Start;
            fishing = Fishing.None;
            OpenMenu(Menu.None, false);
            Tell($"Summer day {day}. Orchard fruit is ready to pick.");
        }
    }

    private void Add(string item) => satchel[item] = satchel.GetValueOrDefault(item) + 1;

    private void Sell(bool fish)
    {
        int total = 0;
        foreach (var (item, quantity) in satchel.ToArray())
        {
            int price = item switch
            {
                "Zizzlefish" when fish => 28,
                "Silverfin" when fish => 12,
                "Corn" or "Tomato" when !fish => 5,
                "Sunflower" when !fish => 7,
                "Avocado" or "Peach" or "Orange" when !fish => 8,
                _ => 0
            };
            if (price == 0)
                continue;
            total += price * quantity;
            satchel.Remove(item);
        }
        coins += total;
        if (total > 0)
            audio.Play(Cue.Coin);
        Tell(total > 0 ? $"Sold for {total} coins." : fish ? "You have no fish to sell." : "You have no produce to sell.");
    }

    private void Buy(int price, Action purchase, string message)
    {
        if (coins < price)
        {
            Tell("You need more coins for that.");
            return;
        }
        coins -= price;
        purchase();
        audio.Play(Cue.Coin);
        Tell(message);
    }

    private void Tell(string text)
    {
        notice = text;
        noticeTime = 4.5f;
    }
}
