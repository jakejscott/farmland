using Raylib_cs;
using static Raylib_cs.Raylib;

namespace Farmland;

internal sealed partial class Farm
{
    private static readonly (string Name, Color Tint)[] HairColors =
    [
        ("Silver", Color.White), ("Chestnut", new(153, 99, 74)),
        ("Copper", new(233, 135, 83)), ("Blond", new(254, 221, 145)),
        ("Midnight", new(78, 76, 100))
    ];
    private static readonly (string Name, FarmerLayer Shirt, Color Tint)[] Outfits =
    [
        ("Harvest", FarmerLayer.WorkShirt, Color.White), ("Linen", FarmerLayer.WhiteShirt, Color.White),
        ("Bluebell", FarmerLayer.WhiteShirt, new(132, 184, 249)), ("Berry", FarmerLayer.WhiteShirt, new(244, 144, 171))
    ];
    private bool deepSkin;
    private bool darkEyes;
    private bool wearHat = true;
    private int hairColor;
    private int outfit;

    private Choice[] WardrobeChoices() =>
    [
        new($"Skin tone   {(deepSkin ? "Deep" : "Light")}", () => deepSkin = !deepSkin),
        new($"Eyes   {(darkEyes ? "Dark" : "Green")}", () => darkEyes = !darkEyes),
        new($"Hair   {HairColors[hairColor].Name}", () => hairColor = (hairColor + 1) % HairColors.Length),
        new($"Outfit   {Outfits[outfit].Name}", () => outfit = (outfit + 1) % Outfits.Length),
        new($"Hat   {(wearHat ? "Straw hat" : "None")}", () => wearHat = !wearHat),
        new("Done", () => OpenMenu(Menu.None))
    ];

    private void DrawFarmer(bool walking, Rectangle frame, float x, float y, float scale, float wetness = 0, Color? tint = null)
    {
        Color light = tint ?? Color.White;
        void Layer(FarmerLayer layer, Color color) => art.DrawFarmerLayer(layer, walking, frame, x, y, scale, color);
        var damp = ColorTint(light, ColorLerp(Color.White, new Color(205, 224, 235), wetness));
        Layer(deepSkin ? FarmerLayer.DeepSkin : FarmerLayer.LightSkin, damp);
        Layer(darkEyes ? FarmerLayer.DarkEyes : FarmerLayer.GreenEyes, light);
        if (wetness > 0)
            Layer(FarmerLayer.Togs, damp);
        else
            Layer(Outfits[outfit].Shirt, ColorTint(Outfits[outfit].Tint, light));
        var hair = ColorTint(HairColors[hairColor].Tint, light);
        Layer(FarmerLayer.Hair, ColorTint(hair, ColorLerp(Color.White, new Color(143, 164, 183), wetness)));
        if (wearHat && wetness == 0)
            Layer(FarmerLayer.Hat, light);
    }

    private void DrawWardrobe()
    {
        Box(145, 120, 132, 145, Button, Edge);
        DrawEllipse(211, 229, 25, 5, Panel);
        int frame = (int)(GetTime() * 3) % 4;
        DrawFarmer(false, new Rectangle(frame * 32, 0, 32, 32), 211, 254, 4.5f);
        Center("Select a feature to change it.", 320, 282, MutedPaper);
    }
}
