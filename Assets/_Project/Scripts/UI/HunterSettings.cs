using UnityEngine;

namespace HunterOrPrey
{
    internal static class HunterSettings
    {
        internal const string MasterKey = "master-volume";
        internal const string MusicKey = "hunter-menu-music-volume";
        internal const string EffectsKey = "hunter-menu-effects-volume";
        private const string QualityKey = "hunter-graphics-quality";

        internal static float Music => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .65f));
        internal static float Effects => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, .8f));

        internal static void Apply()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, .8f));
            // Platform builds can omit quality levels, so match the saved preset by name.
            string preset = PlayerPrefs.GetString(QualityKey, "");
            int index = System.Array.IndexOf(QualitySettings.names, preset);
            if (index >= 0 && index != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(index, true);
        }

        internal static void SetQuality(int index)
        {
            string[] names = QualitySettings.names;
            index = Mathf.Clamp(index, 0, names.Length - 1);
            QualitySettings.SetQualityLevel(index, true);
            PlayerPrefs.SetString(QualityKey, names[index]);
            PlayerPrefs.Save();
        }
    }
}
