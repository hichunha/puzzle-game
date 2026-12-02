using UnityEditor;
using UnityEngine;

namespace LevelGen.EditorTools
{
    /// <summary>Imports the PNGs in Assets/UI/Game as sprites (4 px per design unit, 9-slice borders for the cards). Always applied, so "Reimport" fixes wrong settings.</summary>
    public class GameUIImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/UI/Game/")) return;

            TextureImporter ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 400f;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;

            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (name.StartsWith("ui_card_r"))
            {
                int radius;
                if (int.TryParse(name.Substring("ui_card_r".Length), out radius))
                {
                    float b = radius * 4f;
                    ti.spriteBorder = new Vector4(b, b, b, b);
                }
            }
        }
    }
}
