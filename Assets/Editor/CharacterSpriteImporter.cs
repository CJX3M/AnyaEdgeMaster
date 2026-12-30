using UnityEditor;
using UnityEngine;

// Imports everything under Assets/Art/Characters/<Name>/ as single sprites with a feet pivot,
// scaled so the character stands roughly 1.8 world units tall.
public class CharacterSpriteImporter : AssetPostprocessor
{
    const string Root = "Assets/Art/Characters/";

    void OnPreprocessTexture()
    {
        if (assetPath.StartsWith("Assets/Art/Backgrounds/")) { ImportBackground(); return; }
        if (assetPath.StartsWith("Assets/Resources/Anya/")) { ImportAnya(); return; }
        if (assetPath.StartsWith("Assets/Resources/Portraits/")) { ImportPortrait(); return; }
        if (!assetPath.StartsWith(Root)) return;
        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;

        // Pixels per unit and feet pivot (x, y as fraction of the canvas) measured from the pack's fixed canvas.
        float ppu = 175f; Vector2 pivot = new Vector2(0.5f, 0.18f);
        if (assetPath.StartsWith(Root + "Knight/")) { ppu = 158f; pivot = new Vector2(0.48f, 0.145f); }
        imp.spritePixelsPerUnit = ppu;

        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        imp.SetTextureSettings(settings);
    }

    // Background layers are full-screen images: PPU makes each one exactly 10 world units tall (the camera's view height).
    void ImportBackground()
    {
        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 4096;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.spritePixelsPerUnit = assetPath.Contains("/Seaview/") ? 216f : 144f; // 2160px / 10, 1440px / 10
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        imp.SetTextureSettings(settings);
    }

    // Anya's parts: 100 pixels per unit, centre pivot. AnyaRig places every part by its own pivot from the rig JSON.
    void ImportAnya()
    {
        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = true;   // the painted parts are larger than on screen: mipmaps keep them smooth
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.spritePixelsPerUnit = 100f;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        imp.SetTextureSettings(settings);
    }

    // Dialogue portraits: Resources/Portraits/<Name>/<mood>.png, drawn by DialogueRunner.
    void ImportPortrait()
    {
        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
    }
}
