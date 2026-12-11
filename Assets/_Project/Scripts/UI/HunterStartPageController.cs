using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HunterOrPrey
{
    // Only actions live here. All visuals and layout are serialized in the scene/prefab.
    public sealed class HunterStartPageController : MonoBehaviour
    {
        [SerializeField] private string gameplayScene = "ToyDash_Playtest";
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject quitConfirmation;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Dropdown qualityDropdown;
        [Header("Authored settings panel")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource effectsSource;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider effectsSlider;
        [SerializeField] private Text musicPercent;
        [SerializeField] private Text effectsPercent;
        [SerializeField] private Text qualityValue;
        [SerializeField] private GameObject controlsPanel;
        [SerializeField, Min(0)] private float clickExitDelay = .16f;
        private bool leaving;
        private const string VolumeKey = "master-volume";

        private void Awake()
        {
            Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ClosePanels();
            AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, .8f);
            if (volumeSlider) volumeSlider.SetValueWithoutNotify(AudioListener.volume);
            if (qualityDropdown) qualityDropdown.SetValueWithoutNotify(QualitySettings.GetQualityLevel());
            float music = PlayerPrefs.GetFloat("hunter-menu-music-volume", musicSource ? musicSource.volume : .65f);
            float effects = PlayerPrefs.GetFloat("hunter-menu-effects-volume", .8f);
            if (musicSource) musicSource.volume = music;
            if (effectsSource) effectsSource.volume = effects;
            if (musicSlider) musicSlider.SetValueWithoutNotify(music);
            if (effectsSlider) effectsSlider.SetValueWithoutNotify(effects);
            UpdateSettingsLabels(music, effects);
        }

        public void StartGame()
        {
            if (leaving) return;
            if (Application.CanStreamedLevelBeLoaded(gameplayScene)) StartCoroutine(LoadAfterClick());
            else Debug.LogError("Add gameplay scene to Build Settings: " + gameplayScene, this);
        }
        private IEnumerator LoadAfterClick()
        {
            leaving = true;
            yield return new WaitForSecondsRealtime(clickExitDelay);
            SceneManager.LoadScene(gameplayScene);
        }
        public void OpenSettings() { ClosePanels(); if (settingsPanel) settingsPanel.SetActive(true); }
        public void OpenQuitConfirmation() { ClosePanels(); if (quitConfirmation) quitConfirmation.SetActive(true); }
        public void ClosePanels()
        {
            if (settingsPanel) settingsPanel.SetActive(false);
            if (quitConfirmation) quitConfirmation.SetActive(false);
            if (controlsPanel) controlsPanel.SetActive(false);
        }
        public void SetVolume(float value)
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat(VolumeKey, value);
            PlayerPrefs.Save();
        }
        public void SetQuality(int value) => QualitySettings.SetQualityLevel(value, true);
        public void SetMusicVolume(float value)
        {
            if (musicSource) musicSource.volume = value;
            if (musicPercent) musicPercent.text = Mathf.RoundToInt(value * 100) + "%";
            PlayerPrefs.SetFloat("hunter-menu-music-volume", value); PlayerPrefs.Save();
        }
        public void SetEffectsVolume(float value)
        {
            if (effectsSource) effectsSource.volume = value;
            if (effectsPercent) effectsPercent.text = Mathf.RoundToInt(value * 100) + "%";
            PlayerPrefs.SetFloat("hunter-menu-effects-volume", value); PlayerPrefs.Save();
        }
        private void UpdateSettingsLabels(float music, float effects)
        {
            if (musicPercent) musicPercent.text = Mathf.RoundToInt(music * 100) + "%";
            if (effectsPercent) effectsPercent.text = Mathf.RoundToInt(effects * 100) + "%";
            if (qualityValue) qualityValue.text = QualitySettings.names[QualitySettings.GetQualityLevel()].ToUpperInvariant();
        }
        public void LowerQuality() => ChangeQuality(-1);
        public void HigherQuality() => ChangeQuality(1);
        private void ChangeQuality(int direction)
        {
            int index = Mathf.Clamp(QualitySettings.GetQualityLevel() + direction, 0, QualitySettings.names.Length - 1);
            QualitySettings.SetQualityLevel(index, true);
            if (qualityValue) qualityValue.text = QualitySettings.names[index].ToUpperInvariant();
        }
        public void OpenControls() { if (controlsPanel) controlsPanel.SetActive(true); }
        public void CloseControls() { if (controlsPanel) controlsPanel.SetActive(false); }
        public void ConfirmQuit()
        {
            if (!leaving) StartCoroutine(QuitAfterClick());
        }
        private IEnumerator QuitAfterClick()
        {
            leaving = true;
            yield return new WaitForSecondsRealtime(clickExitDelay);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
