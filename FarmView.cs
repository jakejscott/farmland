using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal sealed partial class Farm
{
    private static readonly Color Ink = new(35, 42, 38);
    private static readonly Color Paper = new(255, 241, 200);
    private static readonly Color MutedPaper = new(195, 199, 163);
    private static readonly Color Gold = new(248, 194, 101);
    private static readonly Color Leaf = new(125, 166, 78);
    private static readonly Color MownGrass = new(132, 172, 83);
    private static readonly Color PathEdge = new(164, 132, 79);
    private static readonly Color PathFill = new(203, 171, 109);
    private static readonly Color Water = new(51, 128, 146);
    private static readonly Vector2[] Lamps = [new(218, 160), new(463, 160), new(610, 160), new(765, 173), new(536, 336), new(341, 430)];
    private static readonly Vector2[] WildTrees =
    [
        new(31, 80), new(71, 68), new(195, 76), new(223, 64), new(447, 64), new(594, 70), new(798, 97), new(842, 124),
        new(41, 224), new(64, 265), new(36, 281), new(37, 421), new(64, 447), new(42, 520), new(88, 535),
        new(310, 526), new(579, 516), new(611, 534), new(722, 495), new(783, 460), new(824, 479), new(833, 239)
    ];
    private static readonly (Vector2 From, Vector2 To)[] Paths =
    [
        (new(83, 172), new(785, 172)),
        (new(336, 171), new(336, 438)),
        (new(106, 392), new(335, 392)),
        (new(334, 311), new(486, 311)),
        (new(486, 311), new(546, 328)),
        (new(335, 390), new(412, 411)),
        (new(412, 411), new(454, 455))
    ];
    private static readonly (int Left, int Right, int Y)[] Fences =
    [
        (351, 404, 446), (440, 552, 446), (354, 554, 536), (112, 293, 532),
        (126, 290, 202), (126, 276, 324)
    ];
    private static readonly (Vector2 Position, int Kind)[] Grass = CreateGrass();

    public void Draw(Vector2 mouse)
    {
        ClearBackground(Ink);
        Vector2 topLeft = new(
            MathF.Round(Math.Clamp(player.X - Program.Width / 2f, 0, MapWidth - Program.Width)),
            MathF.Round(Math.Clamp(player.Y - Program.Height * 0.62f, 0, MapHeight - Program.Height)));
        var target = FindTarget();

        if (swimDepth == SwimDepth.Underwater)
            DrawUnderwater();
        else
        {
            BeginMode2D(new Camera2D { Target = topLeft, Zoom = 1 });
            DrawGround();
            DrawLake();
            DrawPlots(target);
            DrawScenery();
            EndMode2D();
        }

        if (Night)
        {
            DrawRectangle(0, 0, Program.Width, Program.Height, new Color(16, 30, 71, 133));
            if (swimDepth != SwimDepth.Underwater)
                DrawNightLights(topLeft);
        }

        if (fishing != Fishing.None)
            DrawCast(topLeft);
        DrawHud(target);
        if (menu != Menu.None)
            DrawMenu(mouse);
    }

    private static (Vector2 Position, int Kind)[] CreateGrass()
    {
        var random = new Random(9303);
        var scatter = new (Vector2 Position, int Kind)[1150];
        for (int i = 0; i < scatter.Length; i++)
        {
            var position = new Vector2(random.Next(MapWidth), random.Next(MapHeight));
            scatter[i] = (position, random.Next(14));
        }
        return scatter;
    }

    private static void DrawGround()
    {
        DrawRectangle(0, 0, MapWidth, MapHeight, Leaf);
        DrawEllipse(217, 259, 125, 95, MownGrass);
        DrawEllipse(216, 452, 123, 96, MownGrass);
        DrawEllipse(455, 490, 112, 57, MownGrass);
        DrawEllipse(442, 144, 352, 84, new Color(139, 174, 92));
        foreach (var (p, kind) in Grass)
        {
            int x = (int)p.X;
            int y = (int)p.Y;
            if (kind < 10)
            {
                var color = kind % 3 == 0 ? new Color(151, 184, 93) : new Color(107, 149, 68);
                DrawRectangle(x, y, 3 + kind % 3, 1, color);
                if (kind < 4)
                    DrawRectangle(x + 2, y - 2, 1, 3, color);
            }
            else if (kind < 13)
            {
                DrawRectangle(x, y, 2, 3, new Color(90, 130, 67));
                DrawRectangle(x - 1, y - 2, 3, 2, kind == 11 ? new Color(247, 195, 100) : new Color(230, 215, 162));
            }
            else
                DrawRectangle(x, y, 2, 1, new Color(173, 181, 119));
        }

        foreach (var (from, to) in Paths)
            Trail(from, to, 25, PathEdge);
        foreach (var (from, to) in Paths)
            Trail(from, to, 20, PathFill);

        foreach (var (p, kind) in Grass)
        {
            if (kind > 10 || !Paths.Any(path => DistanceToSegment(p, path.From, path.To) < 8))
                continue;
            DrawRectangle((int)p.X, (int)p.Y, 2 + kind % 3, 1,
                kind % 2 == 0 ? new Color(225, 193, 131) : new Color(184, 152, 94));
        }
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var edge = b - a;
        return Vector2.Distance(p, a + edge * Math.Clamp(Vector2.Dot(p - a, edge) / edge.LengthSquared(), 0, 1));
    }

    private static void Trail(Vector2 from, Vector2 to, int width, Color color)
    {
        DrawLineEx(from, to, width, color);
        DrawCircleV(from, width / 2f, color);
        DrawCircleV(to, width / 2f, color);
    }

    private static void LakeLayer(float boundary, Color color)
    {
        for (int y = 193; y < 453; y += 2)
        {
            float v = (y - Lake.Y) / 113;
            float radius = boundary - v * v;
            if (radius <= 0)
                continue;
            float middle = Lake.X + 9 * v - 11 * v * v;
            float width = 135 * MathF.Sqrt(radius);
            int x = (int)MathF.Round((middle - width) / 2) * 2;
            int right = (int)MathF.Round((middle + width) / 2) * 2;
            DrawRectangle(x, y, right - x, 2, color);
        }
    }

    private void DrawLake()
    {
        LakeLayer(1.16f, new Color(94, 132, 74));
        LakeLayer(1.09f, new Color(196, 176, 111));
        LakeLayer(1.02f, new Color(105, 174, 147));
        LakeLayer(0.95f, new Color(67, 150, 153));
        LakeLayer(0.83f, Water);
        LakeLayer(0.53f, new Color(47, 118, 140));

        for (int i = 0; i < 67; i++)
        {
            float x = 555 + i * 103 % 264 + MathF.Sin(i * 2 + worldTime * 0.9f) * 4;
            float y = 215 + i * 71 % 221;
            if (LakeDistance(x, y) > 0.91f)
                continue;
            var tint = i % 3 == 0 ? new Color(138, 193, 179, 145) : new Color(105, 167, 165, 120);
            DrawRectangle((int)x, (int)y, 5 + i % 13, 1, tint);
            if (i % 4 == 0)
                DrawRectangle((int)x + 4, (int)y + 2, 7, 1, tint);
        }

        for (int i = 0; i < 45; i++)
        {
            float angle = i * MathF.Tau / 45;
            float y = Lake.Y + 113 * MathF.Sin(angle);
            float v = (y - Lake.Y) / 113;
            float x = Lake.X + 135 * MathF.Cos(angle) + 9 * v - 11 * v * v;
            if (i is >= 20 and <= 24 || i % 4 == 1)
                continue;
            int h = 3 + i % 8;
            DrawRectangle((int)x, (int)y - h, 2, h + 2, new Color(62, 114, 76));
            DrawRectangle((int)x + 4, (int)y - h + 2, 1, h, new Color(85, 138, 75));
            if (i % 3 == 0)
                DrawRectangle((int)x - 1, (int)y - h - 2, 3, 3, new Color(140, 104, 65));
        }

        foreach (var animal in Animals)
        {
            if (animal.Sprite != Art.Duck)
                continue;
            var p = animal.Position(worldTime);
            DrawEllipse((int)p.X, (int)p.Y + 1, 10, 3, new Color(136, 183, 164));
            art.Draw(Art.Duck, new Rectangle((int)(worldTime * 4 + animal.Phase) % 4 * 16, 16, 16, 16),
                p.X, p.Y, 1, animal.FacesLeft(worldTime));
        }

        DrawRectangle(545, 319, 56, 24, new Color(88, 64, 49, 150));
        DrawRectangle(543, 317, 57, 22, new Color(103, 72, 48));
        for (int x = 544; x < 599; x += 5)
        {
            DrawRectangle(x, 318, 4, 19, new Color(167, 120, 73));
            DrawRectangle(x, 318, 1, 19, new Color(197, 150, 88));
        }
        foreach (int x in new[] { 547, 576, 597 })
        {
            DrawRectangle(x, 314, 3, 5, PathEdge);
            DrawRectangle(x, 337, 3, 6, new Color(101, 70, 49));
        }
        Sign("Zizzle Lake", 505, 301);
    }

    private void DrawPlots(Target? target)
    {
        foreach (var plot in plots)
        {
            int x = (int)plot.Position.X;
            int y = (int)plot.Position.Y;
            DrawRectangle(x - 11, y - 4, 23, 13, new Color(124, 99, 64));
            DrawRectangle(x - 10, y - 5, 21, 12, plot.Wet ? new Color(123, 89, 76) : new Color(169, 111, 74));
            for (int i = -3; i <= 5; i += 4)
                DrawRectangle(x - 8, y + i, 17, 1, plot.Wet ? new Color(143, 106, 90) : new Color(188, 131, 84));
            if (plot.Crop.HasValue && plot.Ripe)
            {
                int sparkle = (int)(worldTime * 4 + x) % 9;
                if (sparkle < 4)
                    Spark(x + 6, y - 10 - sparkle, Gold);
            }
            if (target?.Position == plot.Position)
                DrawRectangleLines(x - 12, y - 6, 25, 16, Gold);
        }
    }

    private void DrawScenery()
    {
        var objects = new List<(float Y, Action Draw)>();
        foreach (var b in Buildings)
        {
            objects.Add((b.Base.Y, () =>
            {
                DrawEllipse((int)b.Base.X + 2, (int)b.Base.Y - 3, b.Source.Width * b.Scale * 0.48f, 8, new Color(58, 78, 50, 83));
                art.Draw(b.Sprite, b.Source, b.Base.X, b.Base.Y, b.Scale);
                Sign(b.Name, (int)b.Base.X, (int)b.Base.Y + 9);
            }));
        }
        objects.Add((Barn.Y, () => art.Draw(Art.Barn, new Rectangle(5, 2, 82, 83), Barn.X, Barn.Y, 1.1f)));
        objects.Add((Coop.Y, () => art.Draw(Art.Coop, new Rectangle(0, 0, 80, 74), Coop.X, Coop.Y)));
        objects.Add((207, () => art.Draw(Art.Scarecrow, new Rectangle(0, 0, 32, 32), 117, 207)));
        foreach (var lamp in Lamps)
            objects.Add((lamp.Y, () => art.Draw(Art.Lamp, new Rectangle(Night ? 32 : 0, 0, 32, 40), lamp.X, lamp.Y)));
        for (int i = 0; i < WildTrees.Length; i++)
        {
            int frame = 2 + i % 2;
            var p = WildTrees[i];
            objects.Add((p.Y, () => DrawTree(p, Art.Tree, new Rectangle(frame * 32, 0, 32, 48), 1.55f)));
        }

        foreach (var tree in orchard)
            objects.Add((tree.Position.Y, () => DrawFruitTree(tree)));
        foreach (var plot in plots)
            if (plot.Crop.HasValue)
                objects.Add((plot.Position.Y, () => DrawCrop(plot)));
        foreach (var animal in Animals)
        {
            if (!Visible(animal) || animal.Sprite == Art.Duck)
                continue;
            var p = animal.Position(worldTime);
            objects.Add((p.Y, () => DrawAnimal(animal, p)));
        }

        foreach (var fence in Fences)
            objects.Add((fence.Y, () => Fence(fence.Left, fence.Right, fence.Y)));
        if (!mounted)
            objects.Add((horse.Y, () => DrawHorse(horse, false)));
        objects.Add((player.Y, DrawPlayer));
        foreach (var item in objects.OrderBy(item => item.Y))
            item.Draw();

        Sign("Summer fields", 212, 190);
        Sign("Fruit orchard", 218, 397);
        Sign("Meadow", 395, 432);
    }

    private void DrawTree(Vector2 p, Art sprite, Rectangle source, float scale)
    {
        DrawEllipse((int)p.X + 2, (int)p.Y - 3, 13 * scale, 5, new Color(54, 85, 45, 95));
        art.Draw(sprite, source, p.X, p.Y, scale);
    }

    private void DrawFruitTree(FruitTree tree)
    {
        var p = tree.Position;
        int frame = tree.Sprite == Art.Tree ? 3 : tree.Bearing ? 5 : 3;
        DrawTree(p, tree.Sprite, new Rectangle(frame * 32, 0, 32, 48), 1.25f);
        if (tree.Sprite != Art.Tree || !tree.Bearing)
            return;
        foreach (var offset in new[] { new Vector2(-9, -27), new Vector2(7, -19), new Vector2(2, -35) })
        {
            int x = (int)(p.X + offset.X);
            int y = (int)(p.Y + offset.Y);
            DrawRectangle(x, y, 3, 4, new Color(44, 99, 57));
            DrawRectangle(x, y + 1, 1, 2, new Color(181, 197, 86));
        }
    }

    private void DrawCrop(Plot plot)
    {
        int crop = (int)plot.Crop!.Value;
        int last = crop switch { 0 => 7, 1 => 6, _ => 5 };
        int frame = plot.Ripe ? last : (int)(plot.Growth * last);
        int height = crop == (int)Crop.Tomato ? 16 : 32;
        art.Draw(SeedSprites[crop], new Rectangle(frame * 16, 0, 16, height), plot.Position.X, plot.Position.Y + 3);
    }

    private void DrawAnimal(Animal animal, Vector2 p)
    {
        if (animal.Sprite == Art.Shadow)
        {
            DrawShadow(p);
            return;
        }
        int size = animal.Sprite == Art.Chicken ? 16 : 32;
        int frame = animal.Sprite == Art.Horse
            ? 4 + (int)(worldTime * 2 + animal.Phase) % 2
            : (int)(worldTime * 4 + animal.Phase) % 4;
        DrawEllipse((int)p.X, (int)p.Y, size * 0.26f, 3, new Color(62, 91, 55, 125));
        art.Draw(animal.Sprite, new Rectangle(frame * size, 0, size, size), p.X, p.Y, 1.1f, animal.FacesLeft(worldTime));
    }

    private void DrawShadow(Vector2 p)
    {
        var towardPlayer = player - p;
        float distance = towardPlayer.Length();
        var reach = towardPlayer / Math.Max(distance, 1) * Math.Min(distance, 28);
        for (int i = 5; i >= 0; i--)
        {
            var wisp = p + reach * (i / 5f);
            DrawEllipse((int)wisp.X, (int)wisp.Y - 2, 9 - i, 4 - i * 0.45f, new Color(37, 17, 53, 105));
        }

        const float scale = 1.5f;
        int frame = (int)(worldTime * 2) % 4;
        bool faceRight = player.X > p.X;
        art.Draw(Art.Shadow, new Rectangle(frame * 32, 0, 32, 32), p.X, p.Y, scale, faceRight, new Color(170, 144, 194));
        if (worldTime % 4.8f < 0.15f)
            return;
        int eyeY = (int)MathF.Round(p.Y - (10 - frame % 2) * scale);
        foreach (int offset in new[] { 4, 10 })
        {
            int eyeX = (int)MathF.Round(p.X) + (faceRight ? offset : -offset);
            DrawCircleGradient(new Vector2(eyeX, eyeY), 4, new Color(250, 70, 46, 154), new Color(236, 62, 49, 0));
            DrawRectangle(eyeX, eyeY, 1, 2, new Color(255, 206, 104));
        }
    }

    private void DrawHorse(Vector2 p, bool ridden)
    {
        bool flip = ridden && direction == 3;
        DrawEllipse((int)p.X, (int)p.Y, 14, 4, new Color(49, 71, 47, 126));
        int idleFrame = 4 + (int)(worldTime * 2) % 2;
        int runFrame = (int)(worldTime * 10) % 6;
        bool running = ridden && moving;
        art.Draw(running ? Art.HorseRun : Art.Horse, new Rectangle((running ? runFrame : idleFrame) * 32, running ? 64 : 0, 32, 32),
            p.X, p.Y, 1, flip);
    }

    private void DrawPlayer()
    {
        if (Swimming)
        {
            int bob = (int)MathF.Round(MathF.Sin(worldTime * (moving ? 7 : 3)));
            int swimFrame = direction * 4 + (int)(worldTime * 3) % 4;
            var ripple = new Color(150, 204, 194);
            DrawEllipseLines((int)player.X, (int)player.Y, (moving ? 12 : 9) + bob, 3, ripple);
            DrawFarmer(false, new Rectangle(swimFrame * 32, 0, 32, 21), player.X, player.Y + bob, 1.2f, Wetness);
            return;
        }
        if (mounted)
            DrawHorse(player, true);
        else
            DrawEllipse((int)player.X, (int)player.Y, 7, 3, new Color(49, 71, 47, 126));
        int count = moving && !mounted ? 6 : 4;
        int frame = direction * count + (int)(worldTime * (moving ? 10 : 3)) % count;
        float feetY = player.Y + (mounted ? -15 : 0);
        DrawFarmer(count == 6, new Rectangle(frame * 32, 0, 32, 32), player.X, feetY + 7, 1.2f, Wetness);
        if (dryingTimeLeft > 0)
            DrawWaterDrops(feetY);
    }

    private void DrawWaterDrops(float feetY)
    {
        float elapsed = DryingSeconds - dryingTimeLeft;
        for (int i = 0; i < 4; i++)
        {
            float fall = (elapsed * 1.25f + i * 0.31f) % 1;
            int x = (int)MathF.Round(player.X) + (i % 2 == 0 ? -1 : 1) * (i < 2 ? 5 : 3);
            float startY = feetY - (i < 2 ? 16 : 7);
            int y = (int)MathF.Round(startY + (feetY + 2 - startY) * fall * fall);
            var drop = new Color((byte)173, (byte)230, (byte)252, (byte)(245 * Wetness * (1 - fall * 0.5f)));
            DrawRectangle(x, y, 1, fall < 0.25f ? 1 : 2, drop);
        }
    }

    private static void Fence(int left, int right, int y)
    {
        DrawRectangle(left, y - 8, right - left, 7, new Color(105, 81, 54));
        DrawRectangle(left, y - 8, right - left, 2, new Color(201, 159, 104));
        DrawRectangle(left, y - 4, right - left, 1, new Color(171, 125, 78));
        for (int x = left; x <= right; x += 14)
        {
            DrawRectangle(x, y - 12, 4, 13, new Color(117, 83, 51));
            DrawRectangle(x, y - 12, 3, 11, new Color(183, 140, 85));
        }
    }

    private void DrawNightLights(Vector2 origin)
    {
        BeginBlendMode(BlendMode.Additive);
        foreach (var lamp in Lamps)
        {
            var p = lamp - origin - new Vector2(0, 20);
            DrawCircleGradient(p, 32, new Color(244, 161, 61, 75), new Color(244, 161, 61, 0));
        }
        foreach (var b in Buildings)
        {
            var p = b.Base - origin - new Vector2(15, 29);
            DrawCircleGradient(p, 18, new Color(250, 157, 67, 75), new Color(250, 157, 67, 0));
        }
        EndBlendMode();

        for (int i = 0; i < 34; i++)
        {
            int x = 33 + i * 287 % 791 + (int)(5 * MathF.Sin(worldTime + i)) - (int)origin.X;
            int y = 190 + i * 97 % 346 + (int)(6 * MathF.Sin(worldTime * 0.8f + i)) - (int)origin.Y;
            int alpha = (int)(105 + 90 * MathF.Sin(worldTime * 1.8f + i));
            DrawRectangle(x, y, 2, 2, new Color((byte)234, (byte)223, (byte)125, (byte)alpha));
        }
    }

    private void DrawCast(Vector2 origin)
    {
        var p = player - origin;
        var bob = Bobber - origin + new Vector2(0, MathF.Sin(worldTime * 9) * (fishing == Fishing.Bite ? 3 : 1));
        DrawLineV(p - new Vector2(-3, 11), bob, Paper);
        DrawEllipse((int)bob.X, (int)bob.Y + 2, 6, 2, new Color(137, 193, 177));
        DrawRectangle((int)bob.X - 2, (int)bob.Y - 3, 4, 3, Paper);
        DrawRectangle((int)bob.X - 2, (int)bob.Y, 4, 2, new Color(213, 89, 67));
        if (fishing == Fishing.Bite)
            Spark((int)bob.X, (int)bob.Y - 12, Gold);
    }

    private static void Spark(int x, int y, Color color)
    {
        DrawRectangle(x - 2, y, 5, 1, color);
        DrawRectangle(x, y - 2, 1, 5, color);
    }

    private void Sign(string name, int x, int y)
    {
        int width = (int)MathF.Ceiling(TextWidth(name)) + 10;
        Box(x - width / 2, y - 5, width, 12, new Color(87, 63, 42), new Color(161, 120, 72));
        Center(name, x, y - 3, Paper);
    }
}
