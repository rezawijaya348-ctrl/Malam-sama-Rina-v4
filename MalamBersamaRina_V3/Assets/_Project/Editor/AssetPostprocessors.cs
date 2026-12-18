using System.IO;
using UnityEditor;
using UnityEngine;

namespace MRezStudio.EditorTools
{
    /// <summary>Pengaturan impor otomatis: audio (Android), tekstur UI/ikon, dan FBX animasi Rina (Humanoid).</summary>
    public class AssetPostprocessors : AssetPostprocessor
    {
        // ---------------- audio ----------------
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool streamed = n.Contains("backsound") || n.Contains("mengejar");
            bool mono3d = n.Contains("mengejar") || n.Contains("menjerit") || n.Contains("footstep") || n == "sfx_door";
            imp.forceToMono = mono3d;
            imp.preloadAudioData = !streamed;
            var s = new AudioImporterSampleSettings
            {
                loadType = streamed ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = 0.5f,
                sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate
            };
            imp.defaultSampleSettings = s;
            imp.SetOverrideSampleSettings("Android", s);
        }

        // ---------------- tekstur ----------------
        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (assetPath.StartsWith("Assets/Art/UI/") || assetPath.StartsWith("Assets/Art/Icons/"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.maxTextureSize = 2048;
                if (assetPath.EndsWith("/panel.png")) ti.spriteBorder = new Vector4(70, 70, 70, 70);
            }
            else if (assetPath == "Assets/Art/Icon/AppIcon.png")
            {
                ti.textureType = TextureImporterType.Default;
                ti.isReadable = true;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 1024;
            }
        }

        // ---------------- model / animasi Rina ----------------
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith("Assets/Animations/Rina/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith("Assets/Animations/Rina/")) return;
            var mi = (ModelImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            bool loop = n.ToLowerInvariant().Contains("walk") || n.ToLowerInvariant().Contains("idle") || n.ToLowerInvariant().Contains("run")
                        || n.ToLowerInvariant().Contains("search") || n.ToLowerInvariant().Contains("look");
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].name = i == 0 ? n : n + "_" + i;
                clips[i].loopTime = loop;
                clips[i].loopPose = loop;
                clips[i].lockRootPositionXZ = true;
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionXZ = false;
            }
            mi.clipAnimations = clips;
        }
    }
}
