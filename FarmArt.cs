using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal enum Art
{
    Corn, Tomato, Sunflower, Peach, Orange, Tree, Houses, Home, Smith,
    Stable, Barn, Coop, Lamp, Scarecrow, Horse, HorseRun, Chicken, Cow, Pig, Duck, Kittabug, Shadow
}

internal enum FarmerLayer { LightSkin, DeepSkin, GreenEyes, DarkEyes, WorkShirt, WhiteShirt, Togs, Hair, Hat }

internal sealed class FarmArt : IDisposable
{
    private readonly Dictionary<Art, Texture2D> textures = [];
    private readonly Dictionary<FarmerLayer, (Texture2D Idle, Texture2D Walk)> farmerLayers = [];
    public Font Font { get; }

    public FarmArt()
    {
        Font = LoadFontEx(Asset("fonts/PixelOperator8.ttf"), 8, [], 0);
        SetTextureFilter(Font.Texture, TextureFilter.Point);
        LoadFarmerLayer(FarmerLayer.LightSkin, "Skins/Vanilla.png");
        LoadFarmerLayer(FarmerLayer.DeepSkin, "Skins/Chocolate.png");
        LoadFarmerLayer(FarmerLayer.GreenEyes, "Eyes/Green.png");
        LoadFarmerLayer(FarmerLayer.DarkEyes, "Eyes/Black.png");
        LoadFarmerLayer(FarmerLayer.WorkShirt, "Clothers/Farmer.png");
        LoadFarmerLayer(FarmerLayer.WhiteShirt, "Clothers/Farmer 2.png");
        LoadFarmerLayer(FarmerLayer.Togs, "Clothers/Togs.png");
        LoadFarmerLayer(FarmerLayer.Hair, "Hair's/Gray.png");
        LoadFarmerLayer(FarmerLayer.Hat, "Acc/Farm.png");
        Load(Art.Corn, "Crops/Fall/Corn.png");
        Load(Art.Tomato, "Crops/Summer/Tomato.png");
        Load(Art.Sunflower, "Crops/Summer/Sunflower.png");
        Load(Art.Peach, "Crops/Fruits Tree/Summer/Peach Tree.png");
        Load(Art.Orange, "Crops/Fruits Tree/Summer/Orange Tree.png");
        Load(Art.Tree, "Objects/Tree/Common/No Shadow/Maple Tree.png");
        Load(Art.Houses, "Objects/Exterior/Houses/NPCS houses/Base houses.png");
        Load(Art.Home, "Objects/Exterior/Houses/Upgrade House.png");
        Load(Art.Smith, "Objects/Exterior/Houses/NPCS houses/Blacksmith/Blacksmith house.png");
        Load(Art.Stable, "Objects/Exterior/Houses/Farm Buildings/Stable/Stable.png");
        Load(Art.Barn, "Objects/Exterior/Houses/Farm Buildings/Barn/Barn.png");
        Load(Art.Coop, "Objects/Exterior/Houses/Farm Buildings/Chicken Coop/Chicken Coop.png");
        Load(Art.Lamp, "Objects/Exterior/Street Lamp.png");
        Load(Art.Scarecrow, "Objects/Exterior/Scarescrow.png");
        Load(Art.Horse, "Animals/Farm/Horse/1/idle.png");
        Load(Art.HorseRun, "Animals/Farm/Horse/1/Run.png");
        Load(Art.Chicken, "Animals/Farm/Chicken/Chicken White.png");
        Load(Art.Cow, "Animals/Farm/Cow/Common Cow/Female Cow Black.png");
        Load(Art.Pig, "Animals/Farm/Pig/Pig Pink.png");
        Load(Art.Duck, "Animals/Farm/Ducks/Duck Mallad.png");
        Load(Art.Kittabug, "Animals/Pets/Cats/1/Ginger.png");
        Load(Art.Shadow, "Animals/Pets/Cats/1/Black.png");
    }

    internal static string Asset(string path) => Path.Combine(AppContext.BaseDirectory, "assets", path);

    private void LoadFarmerLayer(FarmerLayer layer, string path)
    {
        const string root = "Character/NPC'S/Farmer/Character - Spritesheet and Aseprite/";
        farmerLayers.Add(layer, (LoadSprite(root + "Idle/" + path), LoadSprite(root + "Walk/" + path)));
    }

    private void Load(Art id, string path) => textures.Add(id, LoadSprite(path));

    private static Texture2D LoadSprite(string path)
    {
        var texture = LoadTexture(Asset("sprites/farmassetpack/" + path));
        SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }

    public void Draw(Art id, Rectangle source, float x, float y, float scale = 1,
        bool flip = false, Color? tint = null) =>
        DrawSprite(textures[id], source, x, y, scale, flip, tint ?? Color.White);

    public void DrawFarmerLayer(FarmerLayer layer, bool walking, Rectangle source, float x, float y, float scale, Color tint)
    {
        var sheets = farmerLayers[layer];
        DrawSprite(walking ? sheets.Walk : sheets.Idle, source, x, y, scale, false, tint);
    }

    private static void DrawSprite(Texture2D texture, Rectangle source, float x, float y, float scale, bool flip, Color tint)
    {
        float width = source.Width * scale;
        float height = source.Height * scale;
        if (flip)
            source.Width *= -1;
        DrawTexturePro(texture, source, new Rectangle(MathF.Round(x - width / 2),
            MathF.Round(y - height), width, height), Vector2.Zero, 0, tint);
    }

    public void Dispose()
    {
        foreach (var texture in textures.Values)
            UnloadTexture(texture);
        foreach (var sheets in farmerLayers.Values)
        {
            UnloadTexture(sheets.Idle);
            UnloadTexture(sheets.Walk);
        }
        UnloadFont(Font);
    }
}

internal enum Cue { Menu, Step, Plant, Water, Harvest, Door, Coin, Cast, Bite, Catch, Pet, Shadow }

internal sealed class FarmAudio : IDisposable
{
    private readonly Dictionary<Cue, Sound> sounds = [];
    private readonly bool ready = IsAudioDeviceReady();
    private Music music;
    private bool musicPaused;
    public bool Muted { get; private set; }

    public FarmAudio()
    {
        if (!ready)
            return;

        Load(Cue.Menu, "interface/click_001.ogg", 0.42f);
        Load(Cue.Step, "rpg/footstep02.ogg", 0.24f);
        Load(Cue.Plant, "interface/drop_002.ogg", 0.45f);
        Load(Cue.Water, "interface/glass_003.ogg", 0.43f);
        Load(Cue.Harvest, "interface/pluck_001.ogg", 0.55f);
        Load(Cue.Door, "rpg/doorOpen_1.ogg", 0.46f);
        Load(Cue.Coin, "rpg/handleCoins.ogg", 0.5f);
        Load(Cue.Cast, "interface/drop_004.ogg", 0.5f);
        Load(Cue.Bite, "interface/tick_004.ogg", 0.65f);
        Load(Cue.Catch, "interface/confirmation_002.ogg", 0.57f);
        Load(Cue.Pet, "interface/select_005.ogg", 0.44f);
        Load(Cue.Shadow, "rpg/creak2.ogg", 0.3f);
        music = LoadMusicStream(FarmArt.Asset("music/time_for_adventure.mp3"));
        PlayMusicStream(music);
    }

    private void Load(Cue key, string file, float volume)
    {
        var sound = LoadSound(FarmArt.Asset("audio/" + file));
        SetSoundVolume(sound, volume);
        sounds.Add(key, sound);
    }

    public void Play(Cue key)
    {
        if (ready && !Muted)
            PlaySound(sounds[key]);
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        if (ready)
            SetMasterVolume(Muted ? 0 : 1);
    }

    public void Update(bool paused, bool night)
    {
        if (!ready)
            return;

        if (paused != musicPaused)
        {
            if (paused)
                PauseMusicStream(music);
            else
                ResumeMusicStream(music);
            musicPaused = paused;
        }

        SetMusicVolume(music, night ? 0.13f : 0.24f);
        if (!paused)
            UpdateMusicStream(music);
    }

    public void Dispose()
    {
        if (!ready)
            return;
        UnloadMusicStream(music);
        foreach (var sound in sounds.Values)
            UnloadSound(sound);
    }
}
