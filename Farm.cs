using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal sealed partial class Farm(FarmArt art, FarmAudio audio)
{
    private const int MapWidth = 864;
    private const int MapHeight = 560;
    private const float DaySeconds = 125;
    private const float DryingSeconds = 20;
    private const float NightSeconds = 65;
    private static readonly Vector2 Lake = new(688, 325);
    private static readonly Vector2 Dock = new(588, 328);
    private static readonly Vector2 Bobber = new(617, 331);
    private static readonly Vector2 Start = new(298, 278);
    private static readonly Vector2 HorseHome = new(101, 388);

    private enum Crop { Corn, Tomato, Sunflower }
    private enum Tool { Corn, Tomato, Sunflower, Water, Rod }
    private enum Place { Home, Bakery, Coffee, Smith, Pub, Stable }
    private enum Menu { None, Pause, Help, Satchel, Counter, Lake, Wardrobe }
    private enum Fishing { None, Waiting, Bite }
    private enum SwimDepth { Dry, Surface, Underwater }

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
    private sealed record Animal(string Name, Art Sprite, Vector2 Home, Vector2 Range, float Phase, params string[] Comments)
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

    private static readonly string[] DuckComments =
    [
        "Race you to the reeds!", "Your feet look funny underwater.",
        "Head down, tail up. That's how you find the good weeds.",
        "That ripple was me.", "Shh. I'm sneaking up on my reflection."
    ];
    private static readonly string[] BrambleComments =
    [
        "Which path shall we take?", "I can smell apples in that pocket.",
        "Mind my mane, it took ages to untangle.", "I'll race my shadow to the gate.",
        "Let's take the long way home."
    ];
    private static readonly Animal[] Animals =
    [
        new("Kittabug", Art.Kittabug, new(342, 235), new(29, 34), 1.9f,
            "Scratch behind my left ear. Yes, there.", "I kept your pillow warm.",
            "That sunbeam was mine first.", "Carry me past the puddle?", "I caught a leaf. It put up a fight."),
        new("Shadow", Art.Shadow, new(396, 469), new(25, 12), 0.9f,
            "You can stop walking. The footsteps will keep going.",
            "The scarecrow turned its head when you blinked.",
            "Count your shadows again. I'll wait.",
            "If my voice comes from the well, keep the lid on.",
            "I sat by your empty bed. Something under it purred."),
        new("Hazel", Art.Cow, new(489, 466), new(31, 14), 1,
            "Try that clover by the fence. Sweet as anything.", "A little to the left. That's the itch!",
            "Come sit. There's room in the shade.", "Was that the hay cart?", "Poppy saved me the soft grass."),
        new("Poppy", Art.Cow, new(520, 497), new(22, 12), 4,
            "Hang on. Still chewing.", "I like the daisies with the pink tips.",
            "Hazel says I talk with my mouth full.", "Hear that bee in the buttercups?", "Seconds? Don't mind if I do."),
        new("Truffle", Art.Pig, new(455, 503), new(24, 15), 2,
            "Stand back. This puddle needs testing.", "Smell that? Something good down here.",
            "Mud behind my ears again?", "Your boots make excellent scratching posts.", "I saved you a patch of squish."),
        new("Fig", Art.Pig, new(527, 518), new(14, 7), 3,
            "I buried an acorn right here. Probably.", "Found a button! Is it yours?",
            "Truffle snores loud enough to shake the gate.", "One more sniff and I'll find it.", "Oh. I ate the acorn."),
        new("Clover", Art.Horse, new(75, 410), new(15, 13), 2.1f,
            "Got an apple to spare?", "Watch me clear this twig.",
            "Bramble says my mane sticks up. Does it?", "I can hear the bakery cart.", "One nose rub before you go?"),
        new("Pip", Art.Chicken, new(375, 501), new(16, 10), 3,
            "Worm at two o'clock!", "That scarecrow hasn't blinked all day.",
            "I scratched this whole patch myself.", "Was that a seed on your boot?", "Button! The worm got away!"),
        new("Button", Art.Chicken, new(397, 518), new(17, 11), 5,
            "I've picked the roundest egg for you.", "Pip thinks every twig is a worm.",
            "One feather out of place. How embarrassing.", "The top perch has the best breeze.", "Sit still. I'll fluff up beside you."),
        new("Duck", Art.Duck, new(689, 291), new(42, 22), 1, DuckComments),
        new("Duck", Art.Duck, new(729, 349), new(35, 24), 3, DuckComments),
        new("Duck", Art.Duck, new(665, 366), new(30, 16), 5, DuckComments)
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
    private readonly Dictionary<string, int> nextComment = [];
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
    private SwimDepth swimDepth;
    private float dryingTimeLeft;
    private bool Swimming => swimDepth != SwimDepth.Dry;
    private float Wetness => Swimming ? 1 : dryingTimeLeft / DryingSeconds;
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
            OpenMenu(menu is Menu.None or Menu.Help or Menu.Wardrobe ? Menu.Pause : Menu.None);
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
        dryingTimeLeft = Math.Max(0, dryingTimeLeft - dt);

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
        if (Swimming && IsKeyPressed(KeyboardKey.F))
        {
            swimDepth = swimDepth == SwimDepth.Surface ? SwimDepth.Underwater : SwimDepth.Surface;
            audio.Play(Cue.Water);
        }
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
        float speed = Swimming ? 64 : mounted ? 151 : coffeeTime > 0 ? 124 : 98;
        var delta = Vector2.Normalize(input) * speed * dt;
        var previous = player;
        var horizontal = player + new Vector2(delta.X, 0);
        if (CanMove(horizontal))
            player = horizontal;
        var vertical = player + new Vector2(0, delta.Y);
        if (CanMove(vertical))
            player = vertical;

        moving = player != previous;
        if (moving && !Swimming)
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

    private bool CanMove(Vector2 p) => Swimming
        ? LakeDistance(p.X, p.Y) < 0.98f && !OnDock(p)
        : CanWalk(p);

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

        if (Swimming)
        {
            Offer(Dock, 32, "Climb onto the pier", LeaveWater);
            if (swimDepth == SwimDepth.Surface)
                foreach (var duck in Animals.Where(a => a.Sprite == Art.Duck))
                    Offer(duck.Position(worldTime), 19, "Talk to duck", () => TalkTo(duck));
            return best;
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
            if (animal.Sprite != Art.Duck && Visible(animal))
                Offer(animal.Position(worldTime), 19, $"Talk to {animal.Name}", () => TalkTo(animal));
        }

        if (mounted)
            Offer(player, 1, "Dismount Bramble", Ride);
        else
            Offer(horse, 22, "Ride Bramble", Ride);
        Offer(Dock, 24, "Swim or go fishing", () => OpenMenu(Menu.Lake));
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

    private void TalkTo(Animal animal)
    {
        audio.Play(animal.Sprite == Art.Shadow ? Cue.Shadow : Cue.Pet);
        Speak(animal.Name, animal.Comments);
    }

    private void Speak(string name, string[] comments)
    {
        int index = nextComment.GetValueOrDefault(name);
        Tell($"{name}: \"{comments[index]}\"");
        nextComment[name] = (index + 1) % comments.Length;
    }

    private void Ride()
    {
        mounted = !mounted;
        if (!mounted)
            horse = player;
        audio.Play(Cue.Pet);
        Speak("Bramble", BrambleComments);
    }

    private void Swim()
    {
        OpenMenu(Menu.None, false);
        swimDepth = SwimDepth.Surface;
        player = Dock + new Vector2(22, 0);
        direction = 2;
        audio.Play(Cue.Water);
        noticeTime = 0;
    }

    private void LeaveWater()
    {
        swimDepth = SwimDepth.Dry;
        dryingTimeLeft = DryingSeconds;
        player = Dock;
        audio.Play(Cue.Water);
        noticeTime = 0;
    }

    private void Cast()
    {
        OpenMenu(Menu.None, false);
        tool = Tool.Rod;
        Tell("Watch the bobber. Reel in when it dips!");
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
            dryingTimeLeft = 0;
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
