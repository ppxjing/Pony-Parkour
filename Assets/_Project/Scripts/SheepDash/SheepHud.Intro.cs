using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepHud
    {
        private const string IntroSeen = "ToyDash.PhoneIntro.v1";
        private const string IntroPath = "TutorialCall/";
        private RectTransform callRoot, phoneGroup, dialogueGroup, guideRoot, moveKeys, sprintKeys;
        private RawImage bossFace, girlFace, speakerPlate, leftBolt, rightBolt;
        private Text speakerText, callText, hintText;
        private AudioSource telephone;
        private Font chinese;
        private int lineIndex = -1;
        private float callClock, guideClock, catchClock;
        private bool guiding, offeredPurification;

        private static readonly (bool girl, bool calm, string zh, string en)[] Script = {
            (false,false,"完了！牧场跑丢了1000只羊！","We've lost 1,000 sheep!"),
            (true,false,"一千只？！","A THOUSAND?!"),
            (false,true,"找齐就下班。全丢了嘛……","Find them all and clock out. Lose them all..."),
            (false,true,"你就得给我打一辈子工！","...and you work for me for LIFE!"),
            (true,true,"……那它们为什么在追我？","...Why are they chasing ME?"),
            (false,false,"羊群黑化了！快跑！","They're furious! RUN!"),
            (false,true,"记住了，不要吵醒主人，\n我们做玩具要有玩具的自觉。","Remember, don't wake the owner.\nWe're toys. Let's act like it.")
        };

        private string Local(string zh, string en) => chinese ? zh : en;

        private static RawImage Picture(Transform parent, string id, float x, float y, float w, float h)
        {
            var art = Artwork(parent, Resources.Load<Texture2D>(IntroPath + id), id);
            Place(art.rectTransform, x, y, w, h);
            return art;
        }

        private Text Caption(Transform parent, string text, float x, float y, float width, float height, int size)
        {
            var label = BoardLabel(parent, text, x, y, width, height, size);
            if (chinese) label.font = chinese;
            label.fontStyle = FontStyle.Bold;
            return label;
        }

        private static Button OnTap(Graphic art, UnityEngine.Events.UnityAction action)
        {
            art.raycastTarget = true;
            var button = art.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
            return button;
        }

        private void BuildIntro()
        {
            if (PlayerPrefs.GetInt(IntroSeen) != 0) return;
            foreach (var face in Font.GetOSInstalledFontNames())
                if (face == "Microsoft YaHei" || face == "PingFang SC" || face == "Noto Sans CJK SC")
                {
                    chinese = Font.CreateDynamicFontFromOSFont(face, 52);
                    break;
                }

            callRoot = Group(gameplay.transform.parent, "Incoming call", 0, 0, 0, 0);
            callRoot.anchorMin = Vector2.zero;
            callRoot.anchorMax = Vector2.one;
            var shade = callRoot.gameObject.AddComponent<Image>();
            shade.color = new Color32(8, 24, 33, 148);
            shade.raycastTarget = true;
            phoneGroup = Group(callRoot, "Phone", 0, 0, 0, 0);
            var caller = Picture(callRoot,"caller",0,220,316,67);
            Caption(caller.transform,Local("牧场老板来电","RANCH BOSS CALLING"),0,-2,228,50,26);
            leftBolt = Picture(phoneGroup,"ring",-207,52,106,120);
            rightBolt = Picture(phoneGroup,"ring-right",207,63,106,120);
            OnTap(Picture(phoneGroup,"phone",0,6,320,292), AdvanceCall);
            var answer = Picture(callRoot,"answer",0,-206,252,76);
            var button = OnTap(answer, AdvanceCall);
            button.transition = Selectable.Transition.ColorTint;
            Caption(answer.transform, Local("点击接听","ANSWER"),20,1,165,46,27);

            dialogueGroup = Group(callRoot, "Call dialogue", 0, 85, 1240, 300);
            Picture(dialogueGroup,"portrait-frame",-408,0,252,252);
            Picture(dialogueGroup,"portrait-frame",408,0,252,252);
            bossFace = Picture(dialogueGroup,"boss-panic",-408,0,226,226);
            girlFace = Picture(dialogueGroup,"girl-surprise",408,0,226,226);
            var dialogue = Picture(dialogueGroup,"dialogue",0,0,600,150);
            speakerPlate = Picture(dialogueGroup,"name-boss",-185,73,160,52);
            speakerText = Caption(speakerPlate.transform,"",0,1,137,36,21);
            callText = Caption(dialogue.transform,"",0,0,498,96,28);
            Picture(dialogue.transform,"continue",252,-38,32,29);
            dialogueGroup.gameObject.SetActive(false);
            var skip = Picture(callRoot,"skip",-85,-44,130,50);
            skip.rectTransform.anchorMin = skip.rectTransform.anchorMax = Vector2.one;
            Caption(skip.transform,Local("跳过","SKIP"),-17,0,76,36,19);
            OnTap(skip, () => AnswerDone(false));

            telephone = callRoot.gameObject.AddComponent<AudioSource>();
            telephone.playOnAwake = false;
            telephone.loop = true;
            telephone.volume = PlayerPrefs.GetFloat("hunter-menu-effects-volume", .8f) * .52f;
            telephone.clip = Resources.Load<AudioClip>(IntroPath+"ringtone");
            BuildOperationHints();
        }

        private void Start()
        {
            if (!configuring) return;
            if (!callRoot) { StartRound(); return; }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            telephone.Play();
        }

        private void AdvanceCall()
        {
            if (!configuring) return;
            if (++lineIndex == Script.Length) { AnswerDone(true); return; }
            if (lineIndex == 0)
            {
                telephone.Stop();
                telephone.PlayOneShot(Resources.Load<AudioClip>(IntroPath+"pickup"));
                phoneGroup.gameObject.SetActive(false);
                callRoot.Find("caller").gameObject.SetActive(false);
                callRoot.Find("answer").gameObject.SetActive(false);
                var shade = callRoot.GetComponent<Image>();
                shade.color = new Color32(8,24,33,40);
                OnTap(shade, AdvanceCall);
                dialogueGroup.gameObject.SetActive(true);
            }
            callClock = 0;
            var line = Script[lineIndex];
            bossFace.texture = Resources.Load<Texture2D>(IntroPath+(line.calm ? "boss-smug":"boss-panic"));
            girlFace.texture = Resources.Load<Texture2D>(IntroPath+(lineIndex >= 3 ? "girl-deadpan":"girl-surprise"));
            bossFace.color = line.girl ? Color.gray : Color.white;
            girlFace.color = line.girl ? Color.white : Color.gray;
            speakerPlate.texture = Resources.Load<Texture2D>(IntroPath+(line.girl ? "name-girl":"name-boss"));
            speakerPlate.rectTransform.anchoredPosition = new Vector2(line.girl ? 185 : -185,73);
            speakerText.text = line.girl ? Local("牧羊女","Shepherdess") : Local("牧场老板","Ranch Boss");
            callText.text = Local(line.zh,line.en);
        }

        private void AnswerDone(bool teach)
        {
            StartRound();
            if (configuring) return;
            guiding = teach;
            PlayerPrefs.SetInt(IntroSeen, 1);
            PlayerPrefs.Save();
        }

        private void CloseCall()
        {
            if (callRoot) callRoot.gameObject.SetActive(false);
            if (guideRoot) guideRoot.gameObject.SetActive(false);
            guiding = false;
        }

        private void DisposeIntro()
        {
            if (callRoot) Destroy(callRoot.gameObject);
            if (chinese) Destroy(chinese);
        }

        private void BuildOperationHints()
        {
            guideRoot = Group(gameplay.transform, "First round controls",0,0,0,0);
            guideRoot.anchorMin = Vector2.zero;
            guideRoot.anchorMax = Vector2.one;
            var tip = Group(guideRoot,"Coach",-250,-90,0,0);
            tip.anchorMin = tip.anchorMax = Vector2.one;
            Picture(tip,"guide",-55,0,345,96);
            Picture(tip,"boss-panic",153,0,140,140);
            hintText = Caption(tip,"",-68,1,278,65,21);
            var strip = Picture(guideRoot,"keys-base",0,150,480,76);
            strip.rectTransform.anchorMin = strip.rectTransform.anchorMax = new Vector2(.5f,0);
            moveKeys = Group(strip.transform,"Move",0,0,0,0);
            sprintKeys = Group(strip.transform,"Sprint",0,0,0,0);
            for(int i=0;i<4;i++) Picture(moveKeys,"key-"+"WASD"[i],-198+i*45,0,46,48);
            Caption(moveKeys,Local("移动","Move"),-4,0,78,42,21).color = Color.white;
            Picture(moveKeys,"mouse",79,0,63,48);
            Caption(moveKeys,Local("转视角","Look"),164,0,98,42,21).color = Color.white;
            Picture(sprintKeys,"key-Shift",-168,0,94,54);
            Caption(sprintKeys,Local("按住加速","Hold to run"),-60,0,117,44,20).color = Color.white;
            Picture(sprintKeys,"key-Space",69,0,111,54);
            Caption(sprintKeys,Local("跳跃","Jump"),174,0,90,44,21).color = Color.white;
            guideRoot.gameObject.SetActive(false);
        }

        private void UpdateIntro(SheepRound round)
        {
            if (configuring && callRoot)
            {
                callClock += Time.unscaledDeltaTime;
                if (lineIndex < 0)
                {
                    float beat = callClock % 1.6f;
                    bool ringing = beat < .36f || (beat > .49f && beat < .85f);
                    float shake = ringing ? Mathf.Sin(beat*55f) : 0;
                    phoneGroup.localRotation = Quaternion.Euler(0,0,shake*7);
                    phoneGroup.anchoredPosition = new Vector2(shake*6, Mathf.Abs(shake)*10);
                    leftBolt.enabled = rightBolt.enabled = ringing;
                }
                else if (callClock >= (lineIndex == Script.Length-1 ? 4f : 2.6f)) AdvanceCall();
                return;
            }
            if (!guiding) return;
            bool playing = round.Status == RoundStatus.Playing;
            if (!playing && round.Status != RoundStatus.Paused) CloseCall();
            guideRoot.gameObject.SetActive(playing && !arena.ClawActive && !arena.VacuumActive);
            if (!guideRoot.gameObject.activeSelf) return;
            guideClock += Time.deltaTime;
            bool chase = round.Side == Polarity.Chase;
            if (!chase) catchClock += Time.deltaTime;
            if (guideClock >= 34 || catchClock >= 10) { CloseCall(); return; }

            // Only nudge an untouched first round. Live changes and the regular warning take precedence.
            if (!offeredPurification && guideClock >= 13)
            {
                offeredPurification = true;
                if (chase && round.GiftBalance == -SheepRound.StartingBalanceLimit / 2 && round.SwitchRemaining <= 0)
                    round.Push(0, SheepRound.StartingBalanceLimit / 2 + 100);
            }
            bool move = guideClock < 6 || (!chase && catchClock < 5);
            moveKeys.gameObject.SetActive(move);
            sprintKeys.gameObject.SetActive(!move);
            hintText.text = !chase
                ? (arena.LastContactWasCatch ? Local("抓到了！它会跟着你。","Caught! It follows you now.")
                    : Local("羊冷静了！碰到就能抓。","They're calm! Touch to catch."))
                : round.SwitchRemaining > 0 ? Local("净化中，等切换再抓！","Wait for CATCH to grab sheep!")
                : guideClock < 6 ? Local("羊群黑化了，先躲开！","RUN! Dodge the angry sheep!")
                : Local("被撞会掉羊，撞得越狠掉得越多！","Harder hits cost more sheep!");
        }
    }
}
