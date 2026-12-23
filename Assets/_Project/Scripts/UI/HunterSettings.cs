using UnityEngine;
using ToyDash;

namespace HunterOrPrey
{
    internal static class HunterSettings
    {
        internal const string MasterKey = "master-volume";
        internal const string MusicKey = "hunter-menu-music-volume";
        internal const string EffectsKey = "hunter-menu-effects-volume";
        private const string QualityKey = "hunter-graphics-quality";

        const string OutfitWinsKey = "forest-outfit-wins";
        const string OutfitKey = "forest-outfit";
        internal const int ChristmasOutfit = 3;
        private static readonly int[] OutfitThresholds = { 0, 2, 3, 5 };
        internal static int WinsRequired(int index) => OutfitThresholds[index];
        private static bool Unlocked(int index) =>
            index >= 0 && index < OutfitThresholds.Length && OutfitWins >= WinsRequired(index);
        internal static int OutfitWins => Mathf.Clamp(PlayerPrefs.GetInt(OutfitWinsKey), 0, OutfitThresholds[^1]);
        internal static int SelectedOutfit
        {
            get
            {
                int saved = PlayerPrefs.GetInt(OutfitKey);
                return Unlocked(saved) ? saved : 0;
            }
        }

        internal static int RecordOutfitWin()
        {
            int wins = OutfitWins;
            if (wins >= OutfitThresholds[^1]) return 0;
            PlayerPrefs.SetInt(OutfitWinsKey, wins + 1);
            int unlocked = System.Array.IndexOf(OutfitThresholds, wins + 1);
            if (unlocked == ChristmasOutfit) PlayerPrefs.SetInt(OutfitKey, unlocked);
            PlayerPrefs.Save();
            return unlocked > 0 ? unlocked : 0;
        }

        internal static void EquipOutfit(int index)
        {
            if (!Unlocked(index) || index == SelectedOutfit) return;
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            PlayerPrefs.SetInt(OutfitKey, index);
            PlayerPrefs.Save();
        }

        const string NightKey = "forest-timed-night";
        static string NightPreference(GameDifficulty difficulty) => NightKey+"-"+difficulty;
        internal static bool NightFor(GameDifficulty difficulty)
        {
            var mode = GameBalance.For(difficulty);
            return !mode.CanToggleNight || PlayerPrefs.GetInt(NightPreference(difficulty),mode.NightEnabled ? 1 : 0)!=0;
        }
        internal static bool TimedNight => NightFor(Difficulty);
        internal static void SetTimedNight(bool enabled)
        {
            if (!GameBalance.For(Difficulty).CanToggleNight) return;
            PlayerPrefs.SetInt(NightPreference(Difficulty),enabled ? 1 : 0);
            PlayerPrefs.Save();
            LiveMetrics.Current?.SettingsChanged();
        }

        const string LikesKey = "forest-likes-per-box";
        internal const int MinLikes = 100, LikesStep = 10, MaxLikes = 300, DefaultLikes = 300;
        internal static int LikesPerBox { get; private set; } = DefaultLikes;
        internal static void SetLikesPerBox(int value)
        {
            value = Mathf.Clamp(value, MinLikes, MaxLikes);
            if (value == LikesPerBox) return;
            LikesPerBox = value;
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            PlayerPrefs.SetInt(LikesKey, value);
            PlayerPrefs.Save();
        }

        const string GoalKey = "forest-goal";
        const string DifficultyKey = "forest-difficulty";
        internal static GameDifficulty Difficulty
        {
            get
            {
                if (!PlayerPrefs.HasKey(DifficultyKey))
                {
                    bool existing = PlayerPrefs.HasKey(GoalKey) || PlayerPrefs.HasKey(OutfitWinsKey) ||
                        PlayerPrefs.HasKey(OutfitKey) || PlayerPrefs.HasKey(MusicKey) || PlayerPrefs.HasKey(EffectsKey) ||
                        PlayerPrefs.HasKey(MasterKey) || PlayerPrefs.HasKey(QualityKey) || PlayerPrefs.HasKey("ToyDash.Language");
                    var initial = existing ? GameDifficulty.Hard : GameDifficulty.Normal;
                    if (Application.isPlaying)
                    {
                        PlayerPrefs.SetInt(DifficultyKey, (int)initial);
                        PlayerPrefs.Save();
                    }
                    return initial;
                }
                return (GameDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(DifficultyKey), 0, 2);
            }
        }

        internal static void SelectDifficulty(GameDifficulty value, bool paused)
        {
            var previous = Difficulty;
            if (value == previous) return;
            PlayerPrefs.SetInt(DifficultyKey, (int)value);
            PlayerPrefs.Save();
            LiveMetrics.Current?.DifficultyChanged(previous, value, paused ? "pause" : "setup");
        }

        static string GoalPreference(GameDifficulty mode) => GoalKey+"-"+mode;
        internal static int GoalFor(GameDifficulty mode) => Mathf.Clamp(
            PlayerPrefs.GetInt(GoalPreference(mode), SheepRound.DefaultGoalFor(mode)),
            SheepRound.MinGoal, SheepRound.MaxGoal);

        internal static void Goal(int value)
        {
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            ToyDash.SheepRound.SetGoal(value);
            PlayerPrefs.SetInt(GoalPreference(Difficulty),SheepRound.MaxSheep);
            PlayerPrefs.Save();
        }
        internal static float Music => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, .65f));
        internal static float Effects => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, .8f));

        internal static void Apply()
        {
            LikesPerBox = Mathf.Clamp(PlayerPrefs.GetInt(LikesKey, DefaultLikes), MinLikes, MaxLikes);
            var mode = Difficulty;
            if (Application.isPlaying && PlayerPrefs.HasKey(GoalKey))
            {
                int oldGoal = PlayerPrefs.GetInt(GoalKey);
                const int legacyDefaultGoal = 5000;
                if (oldGoal != legacyDefaultGoal && !PlayerPrefs.HasKey(GoalPreference(mode)))
                    PlayerPrefs.SetInt(GoalPreference(mode),oldGoal);
                PlayerPrefs.DeleteKey(GoalKey);
                PlayerPrefs.Save();
            }
            SheepRound.SetGoal(GoalFor(mode));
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
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            PlayerPrefs.SetString(QualityKey, names[index]);
            PlayerPrefs.Save();
        }
    }
}
