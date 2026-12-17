using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HunterOrPrey
{
    // Only actions live here. All visuals and layout are serialized in the scene/prefab.
    public sealed class HunterStartPageController : MonoBehaviour
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartAtDisplayResolution()
        {
            if (Application.isBatchMode) return;
            foreach (var arg in System.Environment.GetCommandLineArgs())
                if (arg.Equals("-screen-width", System.StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-screen-height", System.StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-screen-fullscreen", System.StringComparison.OrdinalIgnoreCase)) return;

            // Unity may restore a previous build's window size before loading the first scene.
            var display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0)
                Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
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
        private bool leaving;

        internal Transform SettingsLayout => qualityValue.transform.parent;
        internal GameObject LanguagePanel { get; set; }
        private Text diagnostics;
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
            if(LanguagePanel && LanguagePanel.activeSelf) LanguagePanel.SetActive(false);
            else if(controlsPanel.activeSelf) CloseControls();
            else if(quitConfirmation.activeSelf) OpenSettings();
            else ClosePanels();
        }

        private void Awake()
        {
            if (!pausedHud) Time.timeScale = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            HidePanels();
            if (!pausedHud) HunterSettings.Apply();
            BuildDiagnosticLabel();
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

        private void BuildDiagnosticLabel()
        {
            if (settingsPanel && musicPercent)
            {
                var label = Instantiate(musicPercent, settingsPanel.transform);
                diagnostics=label;
                label.name = "Live performance diagnostics";
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
                rect.anchoredPosition = new Vector2(0, 16);
                rect.sizeDelta = new Vector2(520, 58);
                label.alignment = TextAnchor.MiddleCenter;
                label.fontSize = 24;
                label.color = Color.white;
                label.gameObject.AddComponent<Outline>().effectColor = Color.black;
                label.raycastTarget = true;
                ToyDash.GameLanguage.Fit(label);

                label.gameObject.AddComponent<Button>().onClick.AddListener(() => { LiveHitchAnalytics.ToggleSharing(); RefreshLabels(); });
                RefreshLabels();
            }
        }

        internal void RefreshLabels()
        {
            UpdateSettingsLabels(HunterSettings.Music,HunterSettings.Effects);
            if(diagnostics) diagnostics.text=ToyDash.GameLanguage.T("Live diagnostics")+" · "+
                ToyDash.GameLanguage.T(LiveHitchAnalytics.Share ? "Share with Unity" : "Off");
        }

        private void Update()
        {
            if(!pausedHud && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)
                Back();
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
        public void OpenSettings() { HidePanels(); if (settingsPanel) settingsPanel.SetActive(true); }
        public void OpenQuitConfirmation() { HidePanels(); if (quitConfirmation) quitConfirmation.SetActive(true); }
        public void ClosePanels()
        {
            HidePanels();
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
            PlayerPrefs.SetFloat(HunterSettings.MusicKey, value); PlayerPrefs.Save();
            if(pausedHud) pausedHud.ApplyAudioSettings();
        }
        public void SetEffectsVolume(float value)
        {
            if (effectsSource) effectsSource.volume = value;
            if (effectsPercent) effectsPercent.text = Mathf.RoundToInt(value * 100) + "%";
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
            Application.Quit();
#endif
        }
    }
}
