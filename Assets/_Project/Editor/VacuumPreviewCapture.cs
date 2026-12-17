using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ToyDash;

[InitializeOnLoad]
internal static class VacuumPreviewCapture
{
    const string Request = "Temp/vacuum-preview-request";
    static bool testHandling;
    const string Qa = "VacuumPreview.QA";
    static bool Automated => SessionState.GetBool(Qa,false);
    static int moveShot, dashShot, hitShot, rewardShot, initial, expected;
    static float dashPrompt;
    static bool started;
    static Vector3 startPosition, rivalPosition;
    static bool urgent;
    static readonly string[] Languages={"ar","he","de","my","th","zh-CN"};
    static int sample;
    static int Fixture => battle>=8 ? battle : battle>=4 ? battle-2 : battle;
    static void SetLanguage(string code) =>
        typeof(SheepHud).Assembly.GetType("ToyDash.GameLanguage")
            .GetMethod("Initialize",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)
            .Invoke(null,new object[]{code});
    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException("Batch only");
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
        SessionState.SetBool(Qa,true);
        File.WriteAllText(Request,"start");
        EditorApplication.EnterPlaymode();
    }
    static void Verify(bool ok,string label)
    {
        if (!Automated || ok) return;
        Debug.LogError("Vacuum QA failed: "+label);
        EditorApplication.Exit(2);
    }
    static string Folder => Automated ? "Logs/VacuumScreens/" : testHandling ? "outputs/vacuum/handling/" : "outputs/vacuum/survival/";
    static bool entry, hit, result, landing;
    static int battle, captureFrame, lastFrame, lastCount;
    static bool record, dashSent, dashSeen, dashReady;

    static Vector3 origin;
    static Quaternion facing;
    static bool tracking, placed, verdict;
    static VacuumPreviewCapture() { EditorApplication.update += Check; }

    // Fix the last tick for both center decisions and the exact-distance tiebreak.
    static void PreviewFinalPositions(SheepArena arena, int fixture)
    {
        var host = GameObject.Find("Shepherd Vacuum").transform;
        var rival = GameObject.Find("Viewer Vacuum").transform;
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        float radius = (float)typeof(SheepArena).GetField("arenaRadius",flags).GetValue(arena);
        host.localPosition = Vector3.left*radius*(fixture == 3 ? 1.05f : fixture == 1 ? .83f : .4f);
        rival.localPosition = Vector3.right*radius*(fixture == 2 ? 1.05f : .1f);
        if (fixture>=8)
        {
            rival.localPosition = Vector3.right*radius*(fixture==8 ? .8f : .4f);
            typeof(SheepArena).GetField("viewerVelocity",flags).SetValue(arena,Vector3.zero);
        }
        typeof(SheepArena).GetField("vacuumSeconds",flags).SetValue(arena,fixture>=8 ? .000001f : fixture == 1 ? .48f : 3.5f);
    }
    static int contactCount;
    static string priorPhase;
    // Use the same eight directions available on a keyboard. Hold the middle and
    // counter when the opponent is close enough for a dash to connect.
    internal static Vector3 CounterDrive(SheepArena arena, Transform root, out bool attack)
    {
        var blue=root.Find("Shepherd Vacuum");
        var orange=root.Find("Viewer Vacuum");
        var gap=orange.localPosition-blue.localPosition;
        float width=arena.DuelDiscSize;
        attack=gap.magnitude<2.5f*width && arena.DuelCooldown<=0;
        Vector3 aim=attack ? gap : blue.localPosition.magnitude>1.9f*width ? -blue.localPosition : Vector3.zero;
        aim.Normalize();
        return new Vector3(Mathf.Abs(aim.x)>.38f ? Mathf.Sign(aim.x) : 0,0,
            Mathf.Abs(aim.z)>.38f ? Mathf.Sign(aim.z) : 0);
    }

    static void Check()
    {
        if (!File.Exists(Request)) return;
        Verify(Time.realtimeSinceStartup < 480 || !Application.isPlaying,"timeout");
        if (!EditorApplication.isPlaying && (EditorApplication.isCompiling || EditorApplication.isUpdating)) return;
        if (!EditorApplication.isPlaying)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPaused) EditorApplication.isPlaying = true;
            return;
        }
        if (EditorApplication.isPaused) EditorApplication.isPaused = false;
        if (!Application.isPlaying || Time.unscaledTime < 1) return;
        if (Time.timeScale == 0 && File.ReadAllText(Request).Trim()=="start") Time.timeScale = 1;
        if (File.ReadAllText(Request).Trim()=="restart")
        {
            File.WriteAllText(Request,"start");
            EditorApplication.ExitPlaymode();
            return;
        }
        var hud = Object.FindFirstObjectByType<SheepHud>();
        if (!hud || SceneManager.GetActiveScene().name != "ToyDash_Playtest")
        {
            if (SceneManager.GetActiveScene().name == "ToyDash_Playtest") return;
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode("Assets/_Project/Scenes/ToyDash_Playtest.unity", new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
        var arena = Object.FindFirstObjectByType<SheepArena>();
        if (!arena) return;
        if (arena.Round == null)
        {
            File.WriteAllText(Request,"start");
            EditorApplication.isPlaying = false;
            return;
        }
        string mode = File.ReadAllText(Request).Trim();
        if (mode == "start" || mode == "handling")
        {
            testHandling = mode == "handling";
            EditorApplication.isPaused = false;
            if (!Object.FindFirstObjectByType<Adventure.Player.ShepherdAnimator>())
                typeof(SelectedPlayerCharacter).GetMethod("ApplyToScene",System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(null,new object[] { arena.gameObject.scene,LoadSceneMode.Single });
            if (Automated)
            {
                Time.captureFramerate = 24;
                SetLanguage("zh-CN");
            }
            hud.StartRound();
            if (arena.Round.Status == RoundStatus.Paused) hud.Resume();
            hud.ReceiveLiveGift("RobotVacuum",1,"Orange",null);
            tracking = false;
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder+"check.txt","Start "+arena.Round.Score+"\n");
            File.WriteAllText(Request,"capture");
            battle = 0;
            record = File.Exists("Temp/record-vacuum");
            if (record)
            {
                File.WriteAllText(Folder+"hits.txt","");
                Directory.CreateDirectory("Temp/VacuumSurvivalShots");
                Time.captureFramerate = 30;
                captureFrame = 0;
            }

            entry = hit = result = false;
            return;
        }
        var motor = Object.FindFirstObjectByType<Adventure.Player.ThirdPersonMotor>();
        var stage = GameObject.Find("Robot Vacuum Duel");
        if (!stage)
        {
            if (!tracking)
            {
                if (Time.frameCount%60==0) File.AppendAllText(Folder+"check.txt",$"Waiting {arena.Round.Status} panel={SheepHud.GiftPanelOpen} scale={Time.timeScale} frame={Time.frameCount}\n");
                return;
            }
            File.AppendAllText(Folder+"check.txt",$"Return {motor.transform.position:F3} distance={Vector3.Distance(origin,motor.transform.position):F4} angle={Quaternion.Angle(facing,motor.transform.rotation):F2} motor={motor.enabled} score={arena.Round.Score}\n");
            Verify(motor.enabled && Vector3.Distance(origin,motor.transform.position)<.05f &&
                Quaternion.Angle(facing,motor.transform.rotation)<1 && arena.Round.SheepCount==expected,"return or payout");
            tracking = false;
            if (battle is >=1 and <=3) Verify(sample==Languages.Length*2,"locale coverage");
            if (++battle == (Automated ? 10 : 4))
            {
                if (record)
                {
                    Time.captureFramerate = 0;
                    File.Delete("Temp/record-vacuum");
                }
                arena.PreviewDrive = null;
                File.Delete(Request);
                if (Automated)
                {
                    Verify(moveShot==Languages.Length && dashShot==Languages.Length && hitShot==Languages.Length &&
                        rewardShot==Languages.Length && urgent && hit,"capture coverage");
                    SessionState.SetBool(Qa,false);
                    EditorApplication.Exit(0);
                }
                return;
            }
            motor.TeleportAndReset(new Vector3(-6.7f,.21f,.3f),Quaternion.Euler(0,120*battle,0));
            if (battle is 6 or 7) SheepArena.PreviewResetLesson();
            if (battle>=4)
            {
                // Exercise actual payment at both caps, including the return to main gameplay.
                int target = battle==4 ? SheepRound.MaxSheep-7 : battle==5 ? 9 : SheepRound.StartingSheep;
                typeof(SheepRound).GetMethod("ChangeSheep",System.Reflection.BindingFlags.NonPublic|
                    System.Reflection.BindingFlags.Instance).Invoke(arena.Round,new object[]{(long)target-arena.Round.SheepCount});
            }
            hud.ReceiveLiveGift("RobotVacuum",1,battle>=4 ? "Mia_牧场_1234567890" : "Orange",null);
            result = false;
            return;
        }
        if (!tracking)
        {
            tracking = true;
            contactCount=0;
            priorPhase=null;
            initial = arena.Round.SheepCount;
            if (battle==4) Verify(arena.DuelWinHint.Contains("7"),"win hint exceeds flock capacity");
            sample = 0;
            File.AppendAllText(Folder+"check.txt",$"battle={battle} start={arena.DuelStartTime} sheep={initial}\n");
            Verify(arena.DuelTeaching==(battle is 0 or 6 or 7),"lesson frequency");
            started=false;
            dashPrompt=0;
            lastCount = 4;
            dashSent = dashSeen = dashReady = false;
            verdict = landing = placed = false;
            var music = stage.GetComponent<AudioSource>();
            File.AppendAllText(Folder+"check.txt",$"Track={music.clip.name} playing={music.isPlaying} duration={music.clip.length}\n");
            origin = arena.DuelOrigin;
            facing = arena.DuelFacing;
            File.AppendAllText(Folder+"check.txt",$"From {origin:F3} yaw={facing.eulerAngles.y:F2} center={stage.transform.position:F3} forward={stage.transform.forward:F2}\n");
        }
        float age = arena.DuelAge;
        float driving = age-arena.DuelStartTime;
        if (Automated)
        {
            if (battle==6 || (battle==0 && arena.DuelContacts==0))
                Verify(!arena.DuelShowingHit && !arena.DuelShowingReward && !arena.DuelRulesVisible,"reward before player hit");
            if (battle is >=1 and <=5 || arena.DuelResult!=null)
                Verify(!arena.DuelShowingHit && !arena.DuelShowingReward,"lesson leaked outside first duel");
            // The phase transition already requests a screenshot. Unity saves only one per frame.
            if (battle==0 && hit && priorPhase==arena.DuelRivalMove && arena.DuelShowingHit && hitShot<Languages.Length)
            {
                Verify(arena.DuelContacts==1 && rewardShot==0,"incorrect first contact");
                SetLanguage(Languages[hitShot]);
                ScreenCapture.CaptureScreenshot(Folder+Languages[hitShot++]+"-hit.png");
            }
            if (battle==0 && priorPhase==arena.DuelRivalMove && arena.DuelShowingReward && rewardShot<Languages.Length)
            {
                Verify(hitShot==Languages.Length && arena.Round.SheepCount==initial,"premature reward");
                SetLanguage(Languages[rewardShot]);
                Verify(arena.DuelWinHint.Contains("100"),"incorrect reward in "+Languages[rewardShot]);
                File.AppendAllText(Folder+"check.txt",$"reward {driving:F3} {arena.DuelWinHint}\n");
                ScreenCapture.CaptureScreenshot(Folder+Languages[rewardShot++]+"-reward.png");
            }
        }
        if (driving<0)
            Verify(arena.DuelSecondsLeft==10 && arena.DuelResult==null && arena.DuelCooldown==0 &&
                arena.Round.SheepCount==initial,"pre-match simulation");
        if (arena.DuelTeaching && age>=1.55f)
        {
            var host=stage.transform.Find("Shepherd Vacuum");
            var rival=stage.transform.Find("Viewer Vacuum");
            if (!started)
            {
                started=true;
                startPosition=host.localPosition;
                rivalPosition=rival.localPosition;
            }
            Verify(Vector3.Distance(rival.localPosition,rivalPosition)<.001f,"AI moved during lesson");
            if (battle==6 || age<2.6f)
                Verify(Vector3.Distance(host.localPosition,startPosition)<.001f,"automatic movement");
            if (arena.DuelAwaitDash && dashPrompt==0)
            {
                dashPrompt=age;
                Verify(host.localPosition.x>startPosition.x && battle!=6,"dash before movement");
                File.AppendAllText(Folder+"check.txt",$"D approach complete {age:F2} host={host.localPosition:F3}\n");
            }
            if (Automated && battle==0)
            {
                if (moveShot<Languages.Length && age>=1.6f+.15f*moveShot)
                {
                    SetLanguage(Languages[moveShot]);
                    ScreenCapture.CaptureScreenshot(Folder+Languages[moveShot++]+"-move.png");
                }
                if (dashPrompt>0 && dashShot<Languages.Length && age>=dashPrompt+.16f*dashShot)
                {
                    SetLanguage(Languages[dashShot]);
                    ScreenCapture.CaptureScreenshot(Folder+Languages[dashShot++]+"-dash.png");
                }
            }
        }
        if (started && !arena.DuelTeaching)
        {
            started=false;
            File.AppendAllText(Folder+"check.txt",$"live {age:F3} shift={dashSent} cooldown={arena.DuelCooldown:F2}\n");
            Verify(battle==0 ? dashSent && arena.DuelCooldown>0 :
                arena.DuelCooldown==0 && (battle==6 ? age>=6.49f && age<6.65f :
                dashPrompt>0 && Mathf.Abs(age-dashPrompt-3)<.1f),"lesson transition");
        }
        if (Automated && battle is >=1 and <=3 && sample<2*Languages.Length)
        {
            bool receipt = sample>=Languages.Length;
            int n = sample%Languages.Length;
            if (receipt ? arena.DuelResult!=null && arena.ResultTime<.92f-.115f*n :
                driving > -2.85f+.35f*n)
            {
                SetLanguage(Languages[n]);
                ScreenCapture.CaptureScreenshot(Folder+Languages[n]+(receipt ? "-result" : "-count")+battle+".png");
                sample++;
            }
        }
        if (Automated && battle==4 && lastCount==4 && driving > -1.7f)
        {
            lastCount=3;
            ScreenCapture.CaptureScreenshot(Folder+"long-name.png");
        }
        if (Automated && !urgent && arena.DuelResult==null && arena.DuelSecondsLeft<3)
        {
            urgent=true;
            ScreenCapture.CaptureScreenshot(Folder+"urgent.png");
        }
        int count = Mathf.Max(0,Mathf.CeilToInt(-driving));
        if (battle == 0 && !arena.DuelTeaching && count < lastCount)
        {
            lastCount = count;
            var host = stage.transform.Find("Shepherd Vacuum");
            var viewer = stage.transform.Find("Viewer Vacuum");
            File.AppendAllText(Folder+"check.txt",$"count={count} age={age:F3} clock={arena.DuelSecondsLeft:F3} host={host.localPosition:F3} viewer={viewer.localPosition:F3}\n");
            ScreenCapture.CaptureScreenshot(Folder+"count"+count+".png",count==0 ? 3 : 1);
        }
        if (record && battle == 0 && lastFrame != Time.frameCount)
        {
            lastFrame = Time.frameCount;
            if (arena.DuelHit > 0) File.AppendAllText(Folder+"hits.txt",$"{captureFrame} {arena.DuelHit}\n");
            ScreenCapture.CaptureScreenshot($"Temp/VacuumSurvivalShots/shot{captureFrame++:D4}.png");
        }
        if ((battle is >0 and <6 || battle>=8) && !placed && driving >= 0)
        {
            PreviewFinalPositions(arena,Fixture);
            placed = true;
        }

        arena.PreviewDrive = (battle==0 || battle==7) && age>=2.65f ? Vector3.right : Vector3.zero;
        if (driving>=0 && arena.DuelResult==null)
        {
            if (battle==0 && !testHandling)
            {
                arena.PreviewDrive=CounterDrive(arena,stage.transform,out bool attack);
                arena.PreviewDash=attack;
            }
            if (contactCount!=arena.DuelContacts || priorPhase!=arena.DuelRivalMove)
            {
                contactCount=arena.DuelContacts;
                priorPhase=arena.DuelRivalMove;
                File.AppendAllText(Folder+"check.txt",$"t={driving:F3} {priorPhase} contacts={contactCount} margins={arena.DuelMargins}\n");
                Verify(priorPhase=="Approach" || priorPhase=="Recoil" || priorPhase=="Recover","unexpected viewer boost");
                if (battle==0 && (priorPhase=="Recover" || priorPhase=="Recoil"))
                    ScreenCapture.CaptureScreenshot(Folder+priorPhase+contactCount+".png");
            }
        }
        if (battle==0 && arena.DuelAwaitDash && dashPrompt>0 && age-dashPrompt>=1.35f && !dashSent)
        {
            arena.PreviewDash=true;
            dashSent=true;
        }
        if (battle == 0 && !testHandling && arena.DuelResult == null)
        {
            if (!dashSeen && arena.DuelCooldown > 0)
            {
                dashSeen = true;
                File.AppendAllText(Folder+"check.txt",$"dash {driving:F3} cooldown={arena.DuelCooldown:F3} difficulty={arena.DuelDifficulty:F2}\n");
                ScreenCapture.CaptureScreenshot(Folder+"dash.png");
            }
            if (dashSeen && !dashReady && arena.DuelCooldown <= 0)
            {
                dashReady = true;
                File.AppendAllText(Folder+"check.txt",$"ready {driving:F3}\n");
            }
        }
        if (testHandling && battle == 0 && driving >= 0 && driving < 1.3f)
        {
            arena.PreviewDrive = driving < .4f ? Vector3.forward :
                driving < .7f ? Vector3.zero : driving < 1.08f ? Vector3.back : Vector3.forward;
            var car = stage.transform.Find("Shepherd Vacuum");
            File.AppendAllText(Folder+"check.txt",$"age={age:F3} z={car.localPosition.z:F4} input={arena.PreviewDrive.Value.z}\n");
        }
        if (!entry && age>.66f) { entry=true; ScreenCapture.CaptureScreenshot(Folder+"arrival.png"); }
        if (battle==0 && driving>=0 && !hit && arena.DuelHit>.2f && arena.DuelResult==null) { hit=true; ScreenCapture.CaptureScreenshot(Folder+"impact.png"); }
        if (!verdict && arena.DuelResult != null && arena.ResultTime < 2.48f)
        {
            verdict = true;
            ScreenCapture.CaptureScreenshot(Folder+"verdict"+battle+".png");
        }
        if (!landing && arena.DuelResult != null && arena.ResultTime < (Automated ? .24f : .76f))
        {
            landing = true;
            ScreenCapture.CaptureScreenshot(Folder+"landing"+battle+".png");
        }
        if (!result && arena.DuelResult!=null && arena.ResultTime < 1.46f)
        {
            result=true;
            float elapsed=10-arena.DuelSecondsLeft;
            File.AppendAllText(Folder+"check.txt",$"battle {battle} {arena.DuelResult} playing={elapsed:F2}s hits={arena.DuelContacts}\n");
            if (battle==0) Verify(elapsed>=5 && arena.DuelContacts>=3,"opening ended too early");
            Verify(arena.DuelResult is "WIN" or "LOSE","missing winner");
            Verify(battle is 0 or 6 or 7 || arena.DuelResult==(Fixture is 2 or 8 or 9 ? "WIN" : "LOSE"),"verdict");
            if (battle is 1 or 8 or 9)
                Verify(arena.DuelSecondsLeft<=0 && arena.DuelEqualDecision==(battle==9),"clock verdict");
            expected=Mathf.Clamp(initial+(arena.DuelResult=="WIN" ? 100 : -100),0,SheepRound.MaxSheep);
            Verify(arena.Round.SheepCount==initial,"early payment");
            File.AppendAllText(Folder+"check.txt",(battle==0 ? (testHandling ? "Handling " : "Counter drive ") : "Survival fixture ")+battle+" "+arena.DuelResult+" time="+age+" margins="+arena.DuelMargins+" score before="+arena.Round.Score+"\n");
            ScreenCapture.CaptureScreenshot(Folder+"finish"+battle+".png");
        }
    }
}
