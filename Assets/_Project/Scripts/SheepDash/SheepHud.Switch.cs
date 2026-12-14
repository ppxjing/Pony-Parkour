using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private Material switchPanels;
        private RectTransform switchRoot, switchStage;
        private CanvasGroup switchGameplay;
        private RawImage runnerArt, sheepArt, switchBanner, switchArrows;
        private Text switchNumber;
        private float switchPhase;

        // Source coordinates use the top-left origin of the 1254px transparent atlases.
        private static Rect SwitchCell(float x, float y, float w, float h) =>
            new Rect(x / 1254f, 1f - (y+h) / 1254f, w / 1254f, h / 1254f);

        private void BuildSwitchHud()
        {
            if (!gameplay.TryGetComponent(out switchGameplay))
                switchGameplay = gameplay.AddComponent<CanvasGroup>();
            switchRoot = Group(hudRect.parent, "Mode switch", 0, 0, 1280, 720);
            switchRoot.gameObject.SetActive(false);
            var backdrop = Artwork(switchRoot, Texture2D.whiteTexture, "Speed lines");
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.sizeDelta = Vector2.zero;
            switchPanels = new Material(Resources.Load<Shader>("RoundResults/SwitchPanels"));
            backdrop.material = switchPanels;
            switchStage = Group(switchRoot, "Countdown", 0, 0, 1280, 720);
            var cast = RoundTexture("SwitchCharacters");
            var accents = RoundTexture("SwitchAccents");
            runnerArt = Artwork(switchStage, cast, "Shepherdess");
            sheepArt = Artwork(switchStage, cast, "Sheep");
            switchBanner = Artwork(switchStage, accents, "Mode title");
            var burst = Artwork(switchStage, accents, "Countdown burst");
            burst.uvRect = SwitchCell(48, 699, 536, 515);
            Place(burst.rectTransform, 0, -52, 223, 215);
            switchArrows = Artwork(switchStage, accents, "Chase direction");
            switchNumber = BoardLabel(switchStage, "2", -7, -45, 170, 170, 136);
            switchNumber.color = new Color32(255, 217, 36, 255);
            var outline = switchNumber.gameObject.AddComponent<Outline>();
            outline.effectColor = BoardInk;
            outline.effectDistance = new Vector2(7,-7);
        }

        private void DrawSwitchHud(SheepRound round)
        {
            bool feedback = round.SwitchFeedback > 0;
            bool visible = round.Status == RoundStatus.Playing && gameplay.activeSelf &&
                (round.SwitchRemaining > 0 || feedback);
#if UNITY_EDITOR
            visible &= !GiftPanelOpen;
#endif
            if (switchRoot.gameObject.activeSelf != visible)
            {
                switchRoot.gameObject.SetActive(visible);
                switchGameplay.alpha = visible ? 0 : 1;
                switchPhase = 0;
                if (visible) switchRoot.SetAsLastSibling();
            }
            if (!visible) return;

            // During the warning show the incoming side. At zero the switch has already happened.
            bool catchMode = feedback ? round.Side == Polarity.Catch : round.Side == Polarity.Chase;
            var size = hudRect.rect.size;
            switchRoot.anchorMin = hudRect.anchorMin;
            switchRoot.anchorMax = hudRect.anchorMax;
            switchRoot.sizeDelta = switchRoot.anchoredPosition = Vector2.zero;
            switchRoot.localScale = hudRect.localScale;
            switchStage.localScale = Vector3.one * Mathf.Min(size.x/1280, size.y/720);
            switchPhase += Time.deltaTime;
            switchPanels.SetFloat("_Phase", switchPhase);

            switchBanner.uvRect = catchMode ? SwitchCell(16,365,1222,330) : SwitchCell(98,16,1058,346);
            Place(switchBanner.rectTransform, 0, 169, catchMode ? 580 : 484, 158);
            runnerArt.uvRect = catchMode ? SwitchCell(26,630,600,604) : SwitchCell(42,10,584,604);
            sheepArt.uvRect = catchMode ? SwitchCell(645,646,564,570) : SwitchCell(665,49,562,562);
            var arrows = SwitchCell(654,840,512,245);
            switchArrows.uvRect = catchMode ? arrows : new Rect(arrows.xMax,arrows.y,-arrows.width,arrows.height);
            float stride = switchPhase * 15;
            float sign = catchMode ? 1 : -1;
            float offset = sign * 5 * Mathf.Sin(stride);
            Place(runnerArt.rectTransform, -308+offset,-87+8*Mathf.Sin(stride),330,336);
            float sheepSize = catchMode ? 285 : 314;
            Place(sheepArt.rectTransform, 308+offset,-90+10*Mathf.Sin(stride+1),sheepSize,sheepSize);
            Place(switchArrows.rectTransform, offset,-203,122,58);
            switchNumber.text = feedback ? "0" : round.SwitchRemaining > 1.00001f ? "2" : "1";
            float beat = feedback ? 1 : Mathf.Repeat(2f-round.SwitchRemaining,1);
            switchNumber.rectTransform.localScale = Vector3.one * (.5f + .045f*Mathf.Pow(1-beat,4));
        }
    }
}
