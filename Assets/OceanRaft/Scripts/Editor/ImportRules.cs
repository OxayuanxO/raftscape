using System.IO;
using UnityEditor;
using UnityEngine;

namespace OceanRaft.EditorTools
{
    /// 依檔名後綴自動套用貼圖與模型的匯入設定，重建專案時不需要手動調整。
    public class ImportRules : AssetPostprocessor
    {
        const string ThirdParty = "Assets/OceanRaft/ThirdParty/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/OceanRaft/")) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            if (!assetPath.StartsWith(ThirdParty) && !assetPath.Contains("/Generated/Birds/")) return;
            ti.mipmapEnabled = true;
            ti.streamingMipmaps = true;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 2048;
            ti.wrapMode = TextureWrapMode.Repeat;
            if (assetPath.Contains("/Generated/Birds/")) { ti.maxTextureSize = 2048; ti.mipMapsPreserveCoverage = n.EndsWith("_BC"); ti.alphaTestReferenceValue = .4f; }
            if (n.EndsWith("_N")) ti.textureType = TextureImporterType.NormalMap;
            else if (n.EndsWith("_M")) { ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; }
            else if (n.EndsWith("_BC"))
            {
                ti.sRGBTexture = true;
                bool alpha = assetPath.EndsWith(".png");
                ti.alphaIsTransparency = alpha;
                ti.mipMapsPreserveCoverage = alpha;
                ti.alphaTestReferenceValue = 0.45f;
            }
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ThirdParty)) return; var ai = (AudioImporter)assetImporter; bool loop = Path.GetFileName(assetPath).StartsWith("loop_"); ai.forceToMono = !loop; ai.loadInBackground = false; var d = ai.defaultSampleSettings; d.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; d.compressionFormat = AudioCompressionFormat.Vorbis; d.quality = .62f; d.preloadAudioData = true; ai.defaultSampleSettings = d;
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ThirdParty)) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; // 只取材質名稱，實際材質由 MaterialFactory 指定
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.bakeAxisConversion = true;
        }
    }
}
