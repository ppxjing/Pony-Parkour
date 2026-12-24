using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HunterOrPrey
{
    // The forest partial supplies the menu artwork and the pre-round options.
    public sealed partial class HunterStartPageController : MonoBehaviour
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartAtDisplayResolution()
        {
            if (Application.isBatchMode) return;
            // Override both saved window geometry and launcher-supplied portrait dimensions.
            var display = Screen.mainWindowDisplayInfo;
            var native = Screen.currentResolution;
            int width = display.width > 0 ? display.width : native.width;
            int height = display.height > 0 ? display.height : native.height;
            Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
        }
#endif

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
        public const string SetupScene = "HunterRoundSettings";
        private bool IsSetup => !pausedHud && gameObject.scene.name == SetupScene;
        private bool leaving;

        private void Start()
        {
            if (IsSetup) OpenSettings();
        }

        internal Transform SettingsLayout => qualityValue.transform.parent;
        internal GameObject LanguagePanel { get; set; }
        private ToyDash.SheepHud pausedHud;

        internal void ConfigurePause(ToyDash.SheepHud hud)
        {
            pausedHud=hud;
            foreach(Transform child in transform)
                if(child.gameObject!=settingsPanel && child.gameObject!=controlsPanel && child.gameObject!=quitConfirmation)
                    child.gameObject.SetActive(false);
            var canvas=GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=1000;
            GetComponent<CanvasScaler>().screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            SettingsLayout.Find("BACK TO GAME_Button").GetComponent<Button>().onClick.AddListener(hud.Resume);
            SettingsLayout.Find("MAIN MENU_Button").GetComponent<Button>().onClick.AddListener(
                () => SceneManager.LoadScene("HunterStartPage"));
        }

        internal void Back()
        {
            if (maps && maps.activeSelf) { CloseMaps(); return; }
            if(LanguagePanel && LanguagePanel.activeSelf) LanguagePanel.SetActive(false);
            else if(controlsPanel.activeSelf) CloseControls();
            else if(quitConfirmation.activeSelf && returnToSettings) OpenSettings();
            else ClosePanels();
        }

        private void Awake()
        {
            if (!pausedHud && gameObject.scene.name == "HunterStartPage") ToyDash.SheepHud.CancelReplay();
            if (!pausedHud) Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            HidePanels();
            if (!pausedHud) HunterSettings.Apply();
            if (volumeSlider) volumeSlider.SetValueWithoutNotify(AudioListener.volume);
            if (qualityDropdown) qualityDropdown.SetValueWithoutNotify(QualitySettings.GetQualityLevel());
            float music = HunterSettings.Music;
            float effects = HunterSettings.Effects;
            if (musicSource) musicSource.volume = music;
            if (effectsSource) effectsSource.volume = effects;
            if (musicSlider) musicSlider.SetValueWithoutNotify(music);
            if (effectsSlider) effectsSlider.SetValueWithoutNotify(effects);
            UpdateSettingsLabels(music, effects);
        }

        internal void RefreshLabels()
        {
            UpdateSettingsLabels(HunterSettings.Music,HunterSettings.Effects);
        }

        private void Update()
        {
            if (ToyDash.LiveMetrics.Current != null)
                ToyDash.LiveMetrics.Current.Screen(controlsPanel && controlsPanel.activeSelf ? "controls" :
                    quitConfirmation && quitConfirmation.activeSelf ? "quit_dialog" :
                    LanguagePanel && LanguagePanel.activeSelf ? "language" :
                    maps && maps.activeSelf ? "maps" : pausedHud ? "pause_settings" : IsSetup ? "setup" : "menu");
            if(!pausedHud && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                Back();
        }

        public void StartGame()
        {
            if (leaving) return;
            ToyDash.LiveMetrics.Current?.Funnel(IsSetup ? "start_click" : "enter_setup",Time.realtimeSinceStartupAsDouble);
            if (IsSetup) ShowMaps();
            else Navigate(SetupScene);
        }

        private void Navigate(string target)
        {
            if (leaving) return;
            if (Application.CanStreamedLevelBeLoaded(target)) StartCoroutine(LoadAfterClick(target));
            else
            {
                ToyDash.LiveMetrics.Current?.Funnel("missing_scene",Time.realtimeSinceStartupAsDouble);
                Debug.LogError("Missing scene in Build Settings: " + target, this);
            }
        }

        private IEnumerator LoadAfterClick(string target)
        {
            leaving = true;
            yield return new WaitForSecondsRealtime(clickExitDelay);
            SceneManager.LoadScene(target);
        }

        public void OpenSettings()
        {
            if(Application.isPlaying && !pausedHud && !IsSetup)
            {
                Navigate(SetupScene);
                return;
            }
            HidePanels();
            if(forestActions) forestActions.gameObject.SetActive(false);
            if(settingsPanel) settingsPanel.SetActive(true);
        }
        public void OpenQuitConfirmation()
        {
            returnToSettings=settingsPanel.activeSelf;
            HidePanels();
            if(forestActions) forestActions.gameObject.SetActive(false);
            if(quitConfirmation) quitConfirmation.SetActive(true);
        }
        public void ClosePanels()
        {
            if(IsSetup && Application.isPlaying)
            {
                if(quitConfirmation.activeSelf || controlsPanel.activeSelf) OpenSettings();
                else Navigate("HunterStartPage");
                return;
            }
            if(pausedHud && quitConfirmation.activeSelf && returnToSettings) { OpenSettings(); return; }
            HidePanels();
            if(forestActions) forestActions.gameObject.SetActive(true);
            if(pausedHud) gameObject.SetActive(false);
        }
        private void HidePanels()
        {
            if(LanguagePanel) LanguagePanel.SetActive(false);
            if (settingsPanel) settingsPanel.SetActive(false);
            if (quitConfirmation) quitConfirmation.SetActive(false);
            if (controlsPanel) controlsPanel.SetActive(false);
        }
        public void SetVolume(float value)
        {
            AudioListener.volume = value;
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            PlayerPrefs.SetFloat(HunterSettings.MasterKey, value);
            PlayerPrefs.Save();
        }
        public void SetQuality(int value)
        {
            HunterSettings.SetQuality(value);
            int index = QualitySettings.GetQualityLevel();
            if (qualityDropdown) qualityDropdown.SetValueWithoutNotify(index);
            if (qualityValue) qualityValue.text = ToyDash.GameLanguage.T(QualitySettings.names[index].ToUpperInvariant());
        }
        public void SetMusicVolume(float value)
        {
            if (musicSource) musicSource.volume = value;
            if (musicPercent) musicPercent.text = Mathf.RoundToInt(value * 100) + "%";
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            PlayerPrefs.SetFloat(HunterSettings.MusicKey, value); PlayerPrefs.Save();
            if(pausedHud) pausedHud.ApplyAudioSettings();
        }
        public void SetEffectsVolume(float value)
        {
            if (effectsSource) effectsSource.volume = value;
            if (effectsPercent) effectsPercent.text = Mathf.RoundToInt(value * 100) + "%";
            ToyDash.LiveMetrics.Current?.SettingsChanged();
            PlayerPrefs.SetFloat(HunterSettings.EffectsKey, value); PlayerPrefs.Save();
            if(pausedHud) pausedHud.ApplyAudioSettings();
        }
        private void UpdateSettingsLabels(float music, float effects)
        {
            if (musicPercent) musicPercent.text = Mathf.RoundToInt(music * 100) + "%";
            if (effectsPercent) effectsPercent.text = Mathf.RoundToInt(effects * 100) + "%";
            if (qualityValue) { ToyDash.GameLanguage.Fit(qualityValue); qualityValue.text = ToyDash.GameLanguage.T(QualitySettings.names[QualitySettings.GetQualityLevel()].ToUpperInvariant()); }
        }
        public void LowerQuality() => ChangeQuality(-1);
        public void HigherQuality() => ChangeQuality(1);
        private void ChangeQuality(int direction)
        {
            int index = Mathf.Clamp(QualitySettings.GetQualityLevel() + direction, 0, QualitySettings.names.Length - 1);
            SetQuality(index);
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
            ToyDash.LiveMetrics.Current?.ConfirmQuit();
            Application.Quit();
#endif
        }
    }
}
