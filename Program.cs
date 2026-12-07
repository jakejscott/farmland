using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal static class Program
{
    internal const int Width = 640;
    internal const int Height = 384;

    [STAThread]
    private static void Main()
    {
        SetConfigFlags(ConfigFlags.ResizableWindow);
        InitWindow(1280, 768, "Farmland | Zizzle Lake");
        SetWindowMinSize(640, 384);
        SetExitKey(KeyboardKey.Null);
        SetTargetFPS(60);
        InitAudioDevice();

        try
        {
            using var art = new FarmArt();
            using var audio = new FarmAudio();
            var farm = new Farm(art, audio);
            var canvas = LoadRenderTexture(Width, Height);
            SetTextureFilter(canvas.Texture, TextureFilter.Point);

            try
            {
                while (!WindowShouldClose() && !farm.Quit)
                {
                    var view = Viewport();
                    var scale = new Vector2(view.Width / Width, view.Height / Height);
                    var mouse = (GetMousePosition() - new Vector2(view.X, view.Y)) / scale;
                    farm.Update(Math.Min(GetFrameTime(), 0.05f), mouse);

                    BeginTextureMode(canvas);
                    farm.Draw(mouse);
                    EndTextureMode();

                    BeginDrawing();
                    ClearBackground(new Color(20, 29, 29));
                    DrawTexturePro(canvas.Texture, new Rectangle(0, 0, Width, -Height),
                        Viewport(), Vector2.Zero, 0, Color.White);
                    EndDrawing();
                }
            }
            finally
            {
                UnloadRenderTexture(canvas);
            }
        }
        finally
        {
            if (IsAudioDeviceReady())
                CloseAudioDevice();
            CloseWindow();
        }
    }

    private static Rectangle Viewport()
    {
        int width = GetScreenWidth();
        int height = GetScreenHeight();
        float scale = Math.Min(width / (float)Width, height / (float)Height);
        int displayWidth = (int)MathF.Round(Width * scale);
        int displayHeight = (int)MathF.Round(Height * scale);
        return new Rectangle((width - displayWidth) / 2, (height - displayHeight) / 2,
            displayWidth, displayHeight);
    }
}
