using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal sealed partial class Farm
{
    private static readonly Color Panel = new(38, 53, 45);
    private static readonly Color Edge = new(99, 113, 75);
    private static readonly Color Button = new(54, 69, 52);
    private static readonly Color Active = new(83, 91, 57);
    private static readonly string[] Tools = ["Corn", "Tomato", "Sunflower", "Water", "Rod"];
    private static readonly string[] Items =
        ["Corn", "Tomato", "Sunflower", "Peach", "Orange", "Avocado", "Silverfin", "Zizzlefish"];

    private void OpenMenu(Menu next, bool click = true)
    {
        menu = next;
        selectedMenuItem = 0;
        if (click)
            audio.Play(Cue.Menu);
    }

    private Choice[] Choices() => menu switch
    {
        Menu.Pause =>
        [
            new("Resume", () => OpenMenu(Menu.None)),
            new("Customise farmer", () => OpenMenu(Menu.Wardrobe)),
            new("Controls", () => OpenMenu(Menu.Help)),
            new(IsWindowState(ConfigFlags.BorderlessWindowMode) ? "Windowed mode" : "Fullscreen", ToggleBorderlessWindowed),
            new(audio.Muted ? "Turn sound on" : "Turn sound off", audio.ToggleMute),
            new("Quit to desktop", () => Quit = true)
        ],
        Menu.Help => [new("Back", () => OpenMenu(Menu.Pause))],
        Menu.Wardrobe => WardrobeChoices(),
        Menu.Satchel => [new("Close satchel", () => OpenMenu(Menu.None))],
        Menu.Counter => CounterChoices(),
        Menu.Lake =>
        [
            new("Swim", Swim),
            new("Go fishing", Cast),
            new("Stay on the pier", () => OpenMenu(Menu.None))
        ],
        _ => []
    };

    private Choice[] CounterChoices()
    {
        var leave = new Choice("Leave", () => OpenMenu(Menu.None));
        return counter switch
        {
            Place.Home => [new("Sleep until morning", () => NextMorning(true)), leave],
            Place.Bakery =>
            [
                new("Sell produce and flowers", () => Sell(false)),
                new("Buy mixed seeds (12c)", () => Buy(12, () =>
                {
                    for (int i = 0; i < seeds.Length; i++)
                        seeds[i] += 3;
                }, "Added three seeds of each crop.")),
                leave
            ],
            Place.Coffee =>
            [
                new("Buy coffee (5c)", () => Buy(5, () => coffeeTime = 30, "A warm coffee. Move faster for 30 seconds.")),
                leave
            ],
            Place.Smith when !upgradedCan =>
            [
                new("Upgrade watering can (35c)", () => Buy(35, () => upgradedCan = true,
                    "Your watering can now reaches neighboring crops.")),
                leave
            ],
            Place.Smith => [leave],
            Place.Pub when Night =>
            [
                new("Sell your catch", () => Sell(true)),
                new("Rest until morning (8c)", () => Buy(8, () => NextMorning(true), "A quiet night at the Lantern.")),
                leave
            ],
            Place.Pub => [new("Sell your catch", () => Sell(true)), leave],
            _ => [leave]
        };
    }

    private int FirstButtonY => menu switch
    {
        Menu.Pause => 128,
        Menu.Help => 269,
        Menu.Satchel => 272,
        _ => 176
    };

    private Rectangle ButtonAt(int i) => menu == Menu.Wardrobe
        ? new(291, 120 + i * 25, 203, 20)
        : new(175, FirstButtonY + i * 25, 290, 20);

    private void UpdateMenu(Vector2 mouse)
    {
        var choices = Choices();
        if (IsKeyPressed(KeyboardKey.Up) || IsKeyPressed(KeyboardKey.W))
        {
            selectedMenuItem = (selectedMenuItem + choices.Length - 1) % choices.Length;
            audio.Play(Cue.Menu);
        }
        if (IsKeyPressed(KeyboardKey.Down) || IsKeyPressed(KeyboardKey.S))
        {
            selectedMenuItem = (selectedMenuItem + 1) % choices.Length;
            audio.Play(Cue.Menu);
        }

        if (IsMouseButtonPressed(MouseButton.Left))
        {
            for (int i = 0; i < choices.Length; i++)
            {
                if (!CheckCollisionPointRec(mouse, ButtonAt(i)))
                    continue;
                selectedMenuItem = i;
                choices[i].Use();
                return;
            }
        }
        if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.E) || IsKeyPressed(KeyboardKey.Space))
            choices[selectedMenuItem].Use();
    }

    private void DrawHud(Target? target)
    {
        Box(10, 10, 161, 39, Panel, Edge);
        DrawRectangle(10, 10, 3, 39, Gold);
        Label("FARMLAND", 21, 16, Paper, 16);
        Label("Zizzle Lake", 22, 36, MutedPaper);

        Box(473, 10, 157, 39, Panel, Edge);
        int sunX = 488;
        if (Night)
        {
            DrawCircle(sunX, 22, 5, Paper);
            DrawCircle(sunX + 2, 20, 4, Panel);
        }
        else
        {
            DrawCircle(sunX, 22, 4, Gold);
            DrawRectangle(sunX - 7, 22, 15, 1, Gold);
            DrawRectangle(sunX, 15, 1, 15, Gold);
        }
        Label($"Summer {day}", 500, 18, Paper);
        Label($"{(Night ? "Night" : "Daytime")}  {coins}c", 484, 34, MutedPaper);
        float phase = Night ? (clock - DaySeconds) / NightSeconds : clock / DaySeconds;
        DrawRectangle(474, 46, (int)(155 * phase), 2, Gold);

        if (menu == Menu.None)
        {
            if (noticeTime > 0)
                HudMessage(notice, target == null ? 299 : 278, false);
            if (target != null)
                HudMessage("E  " + target.Prompt, 303, true);
            if (fishing == Fishing.Waiting && noticeTime <= 0)
                HudMessage("Wait for a bite.", 278, false);
        }

        Box(10, 333, 620, 39, Panel, Edge);
        if (Swimming)
        {
            Label(swimDepth == SwimDepth.Surface ? "F  Dive underwater" : "F  Swim to surface", 22, 342, Gold);
            Label("WASD / arrows to swim. Return to the pier to climb out.", 22, 356, Paper);
        }
        else
        {
            for (int i = 0; i < Tools.Length; i++)
                DrawTool(i);
        }
        Label("TAB Satchel", 508, 343, Paper);
        Label("ESC Menu", 508, 356, MutedPaper);
    }

    private void DrawTool(int index)
    {
        int x = 16 + index * 96;
        bool selected = (int)tool == index;
        Box(x, 337, 92, 31, selected ? Active : Button, selected ? Gold : Edge);
        Label((index + 1).ToString(), x + 5, 342, selected ? Gold : MutedPaper);
        Label(Tools[index], x + 21, 341, Paper);
        if (index < seeds.Length)
            Label($"{seeds[index]} seeds", x + 21, 354, MutedPaper);
        else
            Label(index == 3 ? (upgradedCan ? "Wide can" : "Can") : "Lake pier", x + 21, 354, MutedPaper);
    }

    private void HudMessage(string message, int y, bool action)
    {
        int width = (int)MathF.Ceiling(TextWidth(message)) + 18;
        Box((Program.Width - width) / 2, y, width, 19, Panel, action ? Gold : Edge);
        Center(message, Program.Width / 2, y + 5, action ? Gold : Paper);
    }

    private void DrawMenu(Vector2 mouse)
    {
        DrawRectangle(0, 0, Program.Width, Program.Height, new Color(18, 26, 25, 146));
        const int x = 124;
        const int y = 63;
        const int width = 392;
        const int height = 250;
        DrawRectangle(x + 4, y + 5, width, height, new Color(15, 24, 21, 152));
        Box(x, y, width, height, Panel, Gold);
        DrawRectangleLines(x + 4, y + 4, width - 8, height - 8, Edge);
        string title = menu switch
        {
            Menu.Pause => "Game paused",
            Menu.Help => "Controls",
            Menu.Satchel => "Farm satchel",
            Menu.Lake => "Zizzle Lake",
            Menu.Wardrobe => "Customise farmer",
            _ => Buildings.Single(b => b.Place == counter).Name
        };
        Center(title, 320, 80, Paper, 16);
        DrawRectangle(x + 24, 108, width - 48, 1, Edge);

        if (menu == Menu.Help)
            DrawHelp();
        if (menu == Menu.Satchel)
            DrawSatchel();
        if (menu == Menu.Counter)
            DrawCounter();
        if (menu == Menu.Wardrobe)
            DrawWardrobe();

        var choices = Choices();
        for (int i = 0; i < choices.Length; i++)
        {
            var rect = ButtonAt(i);
            bool highlighted = i == selectedMenuItem || CheckCollisionPointRec(mouse, rect);
            Box((int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height,
                highlighted ? Active : Button, highlighted ? Gold : Edge);
            Center(choices[i].Label, (int)(rect.X + rect.Width / 2), (int)rect.Y + 5, highlighted ? Gold : Paper);
        }

        if (menu == Menu.Pause)
            Center("Pixel art by EmanuelleDev", 320, 279, MutedPaper);
    }

    private void DrawHelp()
    {
        (string Key, string Meaning)[] lines =
        [
            ("WASD / Arrows", "Move"),
            ("E / Space", "Interact or reel in"),
            ("1, 2, 3", "Corn, tomato, sunflower"),
            ("4 / 5", "Watering can / fishing rod"),
            ("Tab", "Satchel"),
            ("F11 / M", "Fullscreen / sound"),
            ("Esc", "Pause or close menu")
        ];
        for (int i = 0; i < lines.Length; i++)
        {
            Label(lines[i].Key, 151, 124 + i * 19, Gold);
            Label(lines[i].Meaning, 275, 124 + i * 19, Paper);
        }
    }

    private void DrawSatchel()
    {
        Label($"Coins  {coins}", 155, 123, Gold);
        for (int i = 0; i < Items.Length; i++)
        {
            string item = Items[i];
            int x = i < 4 ? 154 : 324;
            int y = 149 + i % 4 * 24;
            Box(x, y, 162, 19, Button, Edge);
            Label(item, x + 7, y + 5, Paper);
            string count = satchel.GetValueOrDefault(item).ToString();
            Label(count, x + 154 - (int)TextWidth(count), y + 5, Gold);
        }
    }

    private void DrawCounter()
    {
        string[] lines = counter switch
        {
            Place.Home => ["Rest here to start a fresh summer day.", "Watered crops finish growing overnight."],
            Place.Bakery => ["We buy fruit, crops and sunflowers.", "Need seeds for your next planting?"],
            Place.Coffee => ["One cup puts a spring in your step.", "The effect lasts 30 seconds outdoors."],
            Place.Smith when upgradedCan => ["Your can already waters nearby rows."],
            Place.Smith => ["Upgrade your can to water nearby", "crops in one pass."],
            Place.Pub when Night => ["Come in, traveler. There's a bed free.", "We pay extra for fresh Zizzlefish."],
            Place.Pub => ["We'll buy your catch any time.", "Beds are available after dark."],
            _ => ["Bramble usually waits by the stable.", "Approach him and press E to ride."]
        };
        for (int i = 0; i < lines.Length; i++)
            Center(lines[i], 320, 122 + 15 * i, MutedPaper);
        Center($"{coins}c", 320, 153, Gold);
        if (noticeTime > 0)
            Center(notice, 320, 270, Paper);
    }

    private static void Box(int x, int y, int w, int h, Color fill, Color edge)
    {
        DrawRectangle(x, y, w, h, fill);
        DrawRectangleLines(x, y, w, h, edge);
    }

    private float TextWidth(string text, int size = 8) => MeasureTextEx(art.Font, text, size, 1).X;

    private void Center(string text, int x, int y, Color color, int size = 8) =>
        Label(text, x - (int)MathF.Round(TextWidth(text, size) / 2), y, color, size);

    private void Label(string text, int x, int y, Color color, int size = 8) =>
        DrawTextEx(art.Font, text, new Vector2(x, y), size, 1, color);
}
