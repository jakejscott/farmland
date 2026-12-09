using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal sealed partial class Farm
{
    private void DrawUnderwater()
    {
        ClearBackground(new Color(36, 60, 58));
        var focus = Vector2.Clamp(player, Lake - new Vector2(52, 63), Lake + new Vector2(52, 63));
        BeginMode2D(new Camera2D
        {
            Target = focus,
            Offset = new Vector2(Program.Width / 2, Program.Height / 2),
            Zoom = 2.5f
        });
        LakeLayer(1.12f, new Color(86, 103, 82));
        LakeLayer(1.02f, new Color(126, 150, 115));
        LakeLayer(0.89f, new Color(87, 147, 131));
        LakeLayer(0.68f, new Color(56, 129, 131));
        LakeLayer(0.37f, new Color(42, 110, 123));

        for (int i = 0; i < 170; i++)
        {
            int x = 552 + i * 97 % 273;
            int y = 210 + i * 79 % 227;
            if (LakeDistance(x, y) >= 1)
                continue;

            int sway = (int)MathF.Round(MathF.Sin(worldTime * 1.4f + i));
            if (i % 5 == 0)
            {
                for (int stem = 0; stem < 4; stem++)
                {
                    int h = 4 + (i + stem * 3) % 9;
                    int baseX = x + stem * 2;
                    DrawLine(baseX, y, baseX - 1, y - h / 2, new Color(42, 99, 87));
                    DrawLine(baseX - 1, y - h / 2, baseX + sway, y - h, new Color(111, 165, 120));
                }
            }
            else if (i % 7 == 0)
            {
                DrawEllipse(x, y, 5, 3, new Color(54, 94, 95));
                DrawEllipse(x - 1, y - 1, 3, 2, new Color(125, 156, 143));
            }
            else
            {
                DrawRectangle(x + sway, y, 3 + i % 8, 1, new Color(173, 213, 175, 85));
            }
        }

        foreach (int x in new[] { 576, 597 })
        foreach (int y in new[] { 318, 338 })
        {
            DrawEllipse(x + 3, y + 2, 6, 2, new Color(47, 101, 98));
            DrawRectangle(x - 1, y - 7, 3, 9, new Color(93, 92, 67));
            DrawRectangle(x - 1, y - 7, 1, 8, new Color(155, 145, 95));
        }

        for (int i = 0; i < 12; i++)
        {
            float phase = worldTime * 0.47f + i / 4 * 2.1f + i % 4 * 0.2f;
            int x = (int)(Lake.X - 62 + i / 4 * 54 + i % 4 * 5 + 21 * MathF.Sin(phase));
            int y = (int)(Lake.Y + (i / 4 - 1) * 36 + i % 4 * 4 + 6 * MathF.Sin(phase * 1.8f));
            int facing = MathF.Cos(phase) >= 0 ? 1 : -1;
            var scales = i / 4 == 1 ? new Color(235, 186, 108) : new Color(172, 207, 192);
            DrawEllipse(x + 2, y + 5, 5, 1, new Color(33, 80, 88, 100));
            DrawRectangle(x - facing * 6 - 1, y - 2, 2, 5, scales);
            DrawEllipse(x, y, 5, 2, scales);
            DrawPixel(x + facing * 3, y, Ink);
        }

        int frames = moving ? 6 : 4;
        int frame = direction * frames + (int)(worldTime * (moving ? 6 : 2)) % frames;
        int bob = (int)MathF.Round(MathF.Sin(worldTime * 2));
        DrawEllipse((int)player.X + 3, (int)player.Y + 6, 7, 2, new Color(33, 80, 88, 120));
        DrawFarmer(moving, new Rectangle(frame * 32, 0, 32, 32),
            player.X, player.Y + 7 + bob, 1, Wetness, new Color(197, 232, 223));
        for (int i = 0; i < 3; i++)
        {
            float rise = (worldTime * 9 + i * 7) % 21;
            int x = (int)(player.X + 4 + 2 * MathF.Sin(rise * 0.4f));
            DrawCircleLines(x, (int)(player.Y - 11 - rise), 1 + i % 2, new Color(185, 226, 217, 180));
        }
        EndMode2D();
    }
}
