using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ToxicDepths
{
    internal static class GameSettings
    {
        internal const string MasterVolumeKey = "MasterVolume";
        internal const string FieldOfViewKey = "FieldOfView";
        internal const string AntiAliasingKey = "AntiAliasing";
        internal const string VSyncKey = "VSync";
        internal const string FullScreenKey = "FullScreen";
        internal const float DefaultFieldOfView = 60f;
        internal const float MinFieldOfView = 55f;
        internal const float MaxFieldOfView = 100f;
        internal const float DefaultSensitivity = 5f;

        internal static float MasterVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));
        internal static float FieldOfView => Mathf.Clamp(PlayerPrefs.GetFloat(FieldOfViewKey,
            DefaultFieldOfView), MinFieldOfView, MaxFieldOfView);
        internal static int AntiAliasing => Mathf.Clamp(PlayerPrefs.GetInt(AntiAliasingKey), 0, 2);
        internal static bool ShowHud => PlayerPrefs.GetInt("ShowHUD", 1) != 0;
        internal static bool ShowTooltips => PlayerPrefs.GetInt("ToolTips", 1) != 0;
        internal static bool StatusEffects => PlayerPrefs.GetInt("CameraEffects", 1) != 0;
        internal static bool Hardcore => PlayerPrefs.GetInt("HardCoreDifficulty") != 0;

        internal static bool Inverted => PlayerPrefs.GetInt("Inverted") != 0;
        internal static bool FullScreen => PlayerPrefs.GetInt(FullScreenKey, Screen.fullScreen ? 1 : 0) != 0;
        internal static bool VSync => PlayerPrefs.GetInt(VSyncKey, QualitySettings.vSyncCount) != 0;
        internal static int TextureQuality => Mathf.Clamp(
            PlayerPrefs.GetInt("Textures", 2 - QualitySettings.globalTextureMipmapLimit), 0, 2);

        internal static float Sensitivity(string key) =>
            Mathf.Clamp(PlayerPrefs.GetFloat(key, DefaultSensitivity), 0.5f, 10f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadPreferences()
        {
            AudioListener.volume = MasterVolume;
            if (PlayerPrefs.HasKey(FullScreenKey)) ApplyDisplaySetting(FullScreenKey);
            if (PlayerPrefs.HasKey(VSyncKey)) ApplyDisplaySetting(VSyncKey);
            if (PlayerPrefs.HasKey("Textures")) ApplyDisplaySetting("Textures");
        }

        internal static void SetChoice(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            if (key == "HardCoreDifficulty") PlayerPrefs.SetInt("NormalDifficulty", 1 - value);
            ApplyDisplaySetting(key);
        }

        private static void ApplyDisplaySetting(string key)
        {
            switch (key)
            {
                case FullScreenKey:
                    Screen.fullScreen = FullScreen;
                    break;
                case VSyncKey:
                    QualitySettings.vSyncCount = VSync ? 1 : 0;
                    break;
                case "Textures":
                    int mipLimit = 2 - TextureQuality;
                    if (QualitySettings.globalTextureMipmapLimit != mipLimit)
                        QualitySettings.globalTextureMipmapLimit = mipLimit;
                    break;
            }
        }

        internal static void ApplyAntiAliasing(Camera camera)
        {
            if (camera == null || !camera.TryGetComponent(out UniversalAdditionalCameraData data)) return;

            data.antialiasing = AntiAliasing switch
            {
                1 => AntialiasingMode.FastApproximateAntialiasing,
                2 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                _ => AntialiasingMode.None
            };
        }
    }
}
