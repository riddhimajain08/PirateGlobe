using UnityEditor;

namespace PirateGlobe.EditorTools
{
    /// <summary>
    /// Import settings for the Poly Haven ground textures in Assets/Resources/PG/PolyHaven:
    /// *_nor_gl_* as normal maps (OpenGL convention, which Unity uses), *_arm_* as linear data,
    /// all repeat-wrapped, trilinear, 1024 max.
    /// </summary>
    public class PolyHavenImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/PG/PolyHaven/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
            ti.filterMode = UnityEngine.FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.mipmapEnabled = true;
            if (assetPath.Contains("_nor_gl_"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (assetPath.Contains("_arm_"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
            }
        }
    }
}
