using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private readonly Queue<(string name, string avatar)> vacuumQueue = new();
        // Clear patch between the west ramp and the bedroom cartons.
        private static readonly Vector2 VacuumSite = new(-1.3f, 8.2f);
        private readonly List<Renderer> hiddenForDuel = new();
        private Transform vacuumRoot, hostDisc, viewerDisc;
        private Vector3 vacuumReturn, riderOffset, hostVelocity, viewerVelocity;
        private Quaternion vacuumFacing;
        private float discSize, arenaRadius, vacuumSeconds, vacuumResultTime;
        private string vacuumName, vacuumResult;
        private Texture2D vacuumPortrait;
        private Material vacuumLineMaterial;
        // Start disk reads before the first gift, including the HUD shown a second into the entrance.
        void PreloadVacuumAssets()
        {
            foreach (var name in new[] { "Ring", "FinalBlast", "Inferno", "Sparks", "Armor" })
                Resources.LoadAsync<Shader>("ToyDash/Vacuum"+name);
            foreach (var name in new[] { "Boom", "Cheer", "Crash", "Rally" })
                Resources.LoadAsync<AudioClip>("ToyDash/Vacuum"+name);
            foreach (var path in new[] { "RoundResults/Trophy", "HunterHUD/PK/Mood0", "HunterHUD/PK/Mood4",
                "HunterHUD/PK/ModeSheep", "ToyDash/ViewerAvatar" })
                Resources.LoadAsync<Texture2D>(path);
        }
        internal bool VacuumActive => vacuumRoot;
        internal void QueueVacuum(string sender, string avatar) => vacuumQueue.Enqueue((sender, avatar));

        private Transform VacuumPart(Transform parent, PrimitiveType type, Vector3 scale, Vector3 offset, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = offset;
            part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            part.GetComponent<Renderer>().SetPropertyBlock(tint);
            return part.transform;
        }

        private Transform MakeVacuum(string label, Color color, float side)
        {
            var body = new GameObject(label).transform;
            body.SetParent(vacuumRoot, false);
            body.localPosition = Vector3.right * (side * arenaRadius * .48f);
            VacuumPart(body, PrimitiveType.Cylinder, new Vector3(1,.09f,1)*discSize, Vector3.up*.1f*discSize, Color.black);
            VacuumPart(body, PrimitiveType.Cylinder, new Vector3(.98f,.07f,.98f)*discSize, Vector3.up*.21f*discSize, color);
            VacuumPart(body, PrimitiveType.Cylinder, new Vector3(.24f,.04f,.24f)*discSize, new Vector3(0,.3f,-.26f)*discSize, color);
            VacuumPart(body, PrimitiveType.Cube, new Vector3(.25f,.035f,.06f)*discSize, new Vector3(0,.23f,.47f)*discSize, Color.white);
            return body;
        }

        private void ClearVacuumSite()
        {
            // Exclude wandering sheep and loose toys without moving them or resetting their state.
            foreach (var sheep in flock)
                if (sheep.Agent) HideForVacuum(sheep.Agent.transform);
            // Clear the enlarged floor and the camera sight line for this duel only.
            float clearance = arenaRadius*3.6f;
            foreach (var part in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!part.enabled || part.forceRenderingOff || part.transform.IsChildOf(player.transform)) continue;
                var bounds = part.bounds;
                if (bounds.max.y <= vacuumRoot.position.y || bounds.min.y > vacuumRoot.position.y+arenaRadius*3) continue;
                float height = Mathf.Clamp(bounds.max.y-vacuumRoot.position.y,0,arenaRadius*2);
                var probe = vacuumRoot.position-vacuumRoot.forward*height*.8f;
                var nearest = bounds.ClosestPoint(probe);
                var delta = vacuumRoot.InverseTransformPoint(nearest);
                delta.y = 0;
                delta.z = Mathf.Max(0,delta.z);
                if (delta.sqrMagnitude > clearance*clearance || bounds.max.x < vacuumRoot.position.x-clearance) continue;
                part.forceRenderingOff = true;
                hiddenForDuel.Add(part);
            }
        }
        private void HideForVacuum(Transform item)
        {
            foreach (var part in item.GetComponentsInChildren<Renderer>())
            {
                if (part.forceRenderingOff) continue;
                part.forceRenderingOff = true;
                hiddenForDuel.Add(part);
            }
        }

        private void BeginVacuum()
        {
            LeaveToyStation();
            // Conversation updates pause during the duel, leaving existing bubbles frozen.
            HideConversationBubbles();
            var gift = vacuumQueue.Dequeue();
            GiftStarted?.Invoke(ToyGiftQueue.VacuumSlot, 1);
            vacuumName = gift.name;
            firstDuel = !lessonSeen;
            lesson = firstDuel ? LessonStep.Move : LessonStep.None;
            VacuumStart = firstDuel ? MovePromptAt+MoveWait : VacuumEntry+CountdownDuration;
            touching = false;
            vacuumReturn = player.transform.position;
            vacuumFacing = player.transform.rotation;
            riderOffset = vacuumReturn - player.FootPosition;
            discSize = Mathf.Clamp(playerCapsule.bounds.size.x * 2, .6f, .84f);
            arenaRadius = discSize * 6.6f;
            vacuumRoot = new GameObject("Robot Vacuum Duel").transform;
            vacuumRoot.SetParent(transform, true);
            vacuumRoot.position = new Vector3(VacuumSite.x, (roomFloorY ?? .15f) + .04f, VacuumSite.y);
            vacuumRoot.rotation = Quaternion.LookRotation(Vector3.left);
            ClearVacuumSite();
            hostDisc = MakeVacuum("Shepherd Vacuum", new Color(.18f,.48f,.94f), -1);
            viewerDisc = MakeVacuum("Viewer Vacuum", new Color(1,.48f,.1f), 1);
            viewerDisc.localScale = Vector3.one*ViewerScale;
            BuildVacuumStage();
            StartInferno();
            BuildViewerArmor();
            DetailDisc(hostDisc,new Color(.03f,.4f,1),0);
            DetailDisc(viewerDisc,new Color(1,.38f,.02f),2);
            duelAge = hitPulse = hitStop = hostRecoil = 0;
            vacuumResultTime = 1;
            rider = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (rider) rider.RidingVacuum = true;
            GiftCue(ToyGiftQueue.VacuumSlot);
            hostVelocity = viewerVelocity = Vector3.zero;
            vacuumSeconds = DuelDuration;
            dashLeft = dashCooldown = 0;
            timedOut = launched = landed = false;
            hostMargin = viewerMargin = arenaRadius*.52f;
            rivalMove = RivalMove.Approach;
            rivalTimer = 0;
            lessonHit = false;
            firstHitAt = -1;
            contacts = 0;
            BuildCheeringSection();
            vacuumResult = null;
            player.enabled = false;
            if (orbit) orbit.enabled = false;
            if (System.Uri.TryCreate(gift.avatar,System.UriKind.Absolute,out var uri) && uri.Scheme=="https")
                StartCoroutine(FetchVacuumPortrait(vacuumRoot,gift.avatar));
        }

        private IEnumerator FetchVacuumPortrait(Transform owner,string url)
        {
            using var request = UnityWebRequestTexture.GetTexture(url);
            yield return request.SendWebRequest();
            if (owner && owner == vacuumRoot && request.result == UnityWebRequest.Result.Success)
                vacuumPortrait = DownloadHandlerTexture.GetContent(request);
        }

        const float VacuumEntry = 1f, CountdownDuration = 3f;
        const float MovePromptAt = 1.5f, MoveWait = 5f, DashWait = 3f;
        static bool lessonSeen;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDuelLesson() => lessonSeen = false;

        enum LessonStep { None, Move, Dash }
        LessonStep lesson;
        float VacuumStart { get; set; }
        bool firstDuel;
        const float HitFeedbackTime = .72f, RewardHintTime = 2.1f;
        float firstHitAt;
        bool ShowingHit => firstHitAt >= 0 && duelAge-firstHitAt < HitFeedbackTime;
        bool ShowingReward => firstHitAt >= 0 && !ShowingHit && duelAge-firstHitAt < HitFeedbackTime+RewardHintTime;
        bool ShowRules => !firstDuel || (firstHitAt >= 0 && !ShowingHit && !ShowingReward);
        bool Teaching => lesson != LessonStep.None;

        void EnterLane()
        {
            float t = Mathf.SmoothStep(0,1,duelAge/VacuumEntry);
            var lane = new Vector3(Mathf.Lerp(1.13f,.48f,t),0,.27f*Mathf.Sin(t*Mathf.PI))*arenaRadius;
            hostDisc.localPosition = -lane;
            viewerDisc.localPosition = lane;
            hostDisc.forward = vacuumRoot.right;
            viewerDisc.forward = -vacuumRoot.right;
            SeatRider(Mathf.Sin(t*Mathf.PI));
        }

        // The clock and AI start from the current positions. The lesson never pays or simulates a hit.
        void GuideFirstDrive(float dt,ref Vector3 input,bool dash)
        {
            if (duelAge < MovePromptAt)
            {
                EnterLane();
                return;
            }
            bool launch = lesson==LessonStep.Dash && dash;
            if (launch || duelAge >= VacuumStart)
            {
                lessonSeen = true;
                lesson = LessonStep.None;
                VacuumStart = duelAge;
                if (launch)
                {
                    lessonHit = true;
                    input = Vector3.right;
                }
                return;
            }

            // Only a held right input closes the gap. Slow down within one dash of contact.
            float contact = discSize*(1+ViewerScale)*.5f;
            float gap = viewerDisc.localPosition.x-hostDisc.localPosition.x-contact;
            float advance = 0;
            if (input.x>0)
            {
                float speed = lesson==LessonStep.Move ? HostDriveSpeed : .22f;
                advance = Mathf.Min(speed*dt*discSize,Mathf.Max(0,gap-.95f*discSize));
                hostDisc.localPosition += Vector3.right*advance;
            }
            if (lesson==LessonStep.Move && gap-advance <= 1.7f*discSize)
            {
                lesson = LessonStep.Dash;
                VacuumStart = duelAge+DashWait;
            }
            hostMargin = arenaRadius-hostDisc.localPosition.magnitude;
            SeatRider(0);
        }

        private bool TickVacuum()
        {
            if (!vacuumRoot)
            {
                if (vacuumQueue.Count == 0 || !view) return false;
                BeginVacuum();
            }
            // The duel skips UpdateConversation, which normally advances these animations.
            UpdateCatchPops();
            if (orbit) orbit.enabled = false;
            player.enabled = false;
            float dt = Time.deltaTime;
            duelAge += dt;
            if (!Teaching && duelAge < VacuumStart)
            {
                EnterLane();
            }
            else if (vacuumResult == null)
            {
                var k = Keyboard.current;
                Vector3 input = k == null ? Vector3.zero : new Vector3(k.dKey.ReadValue()-k.aKey.ReadValue(),0,k.wKey.ReadValue()-k.sKey.ReadValue());
                bool dash = k != null && (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame);
#if UNITY_EDITOR
                if (PreviewDrive.HasValue)
                {
                    input = PreviewDrive.Value;
                    dash = PreviewDash;
                    PreviewDash = false;
                }
#endif
                if (Teaching)
                {
                    GuideFirstDrive(dt,ref input,dash);
                    if (Teaching)
                    {
                        ShowStage(dt);
                        return true;
                    }
                }
                if (dash && dashCooldown <= 0 && hitStop <= 0)
                {
                    dashHeading = input == Vector3.zero ? hostDisc.forward : vacuumRoot.TransformDirection(input.normalized);
                    dashLeft = .20f;
                    dashCooldown = DashInterval;
                    hostRecoil = 0;
                }
                float remaining = Mathf.Min(dt, Mathf.Min(vacuumSeconds, duelAge-VacuumStart));
                // Slow only the duel simulation. The coach and the rest of the game use real frame time.
                if (ShowingHit) remaining *= .5f;
                while (remaining>0 && vacuumResult == null)
                {
                    float step = Mathf.Min(remaining,1f/90);
                    MoveVacuums(step,input);
                    remaining -= step;
                }
                SeatRider(0);
            }
            else
            {
                vacuumResultTime = Mathf.Max(0,vacuumResultTime-dt);
                if (!timedOut) AnimateKnockout(dt);
                if (vacuumResultTime <= 0) { FinishVacuum(); return true; }
            }
            ShowStage(dt);
            return true;
        }

#if UNITY_EDITOR
        public Vector3? PreviewDrive;
        public bool PreviewDash;
        public float DuelCooldown => dashCooldown;
        public float DuelDifficulty => rivalDifficulty;
        public Vector3 DuelOrigin => vacuumReturn;
        public Quaternion DuelFacing => vacuumFacing;
        public string DuelMargins => $"{hostMargin:F4}/{viewerMargin:F4}";
        public float DuelAge => duelAge;
        public bool DuelTeaching => Teaching;
        public bool DuelAwaitDash => lesson==LessonStep.Dash;
        public string DuelWinHint => WinReward();
        public bool DuelShowingHit => ShowingHit && vacuumResult==null;
        public bool DuelShowingReward => ShowingReward && vacuumResult==null;
        public bool DuelRulesVisible => ShowRules && vacuumResult==null && vacuumSeconds>3 && !Teaching && duelAge>=VacuumEntry;
        public static void PreviewResetLesson() => ResetDuelLesson();
        public float DuelStartTime => VacuumStart;
        public float DuelSecondsLeft => vacuumSeconds;
        public float DuelDiscSize => discSize;
        public int DuelContacts => contacts;
        public string DuelRivalMove => rivalMove.ToString();
        public float DuelHit => hitPulse;
        public string DuelResult => vacuumResult;
        public bool DuelEqualDecision => timedOut && hostMargin==viewerMargin;
        public float ResultTime => vacuumResultTime;
#endif
        const float HostDriveSpeed = 4.5f; // disc widths per second
        const float DashInterval = 1.5f;
        float dashLeft, dashCooldown;
        Vector3 dashHeading;

        // One bounded adjustment per completed duel, local to this play session.
        float rivalDifficulty = .5f;
        readonly Queue<int> recentDuels = new();
        void RecordDuel(bool won)
        {
            int result = won ? 1 : -1;
            recentDuels.Enqueue(result);
            int expired = recentDuels.Count > 10 ? recentDuels.Dequeue() : 0;
            // Integrate the win/loss error plus the change in the last ten games' balance.
            rivalDifficulty = Mathf.Clamp01(rivalDifficulty + .055f*result + .015f*(result-expired));
        }
        float duelAge, hitStop, hostMargin, viewerMargin, hostRecoil;
        const float ViewerScale = 1.35f;
        const int DuelDuration = 10, RingOutSheep = 100;
        int duelPayout;
        bool timedOut;
        Transform loser, winner;
        Vector3 exitPoint, exitDirection;
        Quaternion exitRotation;
        Adventure.Player.ShepherdAnimator rider;

        void SeatRider(float jump)
        {
            var facing = hostDisc.rotation;
            if (loser == hostDisc) facing = exitRotation;
            var lean = Quaternion.Euler(10*hostVelocity.magnitude/discSize/HostDriveSpeed-18*hitPulse,0,0);
            player.transform.SetPositionAndRotation(hostDisc.position+riderOffset+Vector3.up*(.3f+jump)*discSize,facing*lean);
        }

        void MoveVacuums(float dt,Vector3 input)
        {
            vacuumSeconds -= dt;
            dashCooldown = Mathf.Max(0,dashCooldown-dt);
            if (hitStop > 0) hitStop -= dt;
            else
            {
                var target = vacuumRoot.TransformDirection(input.normalized)*discSize*HostDriveSpeed;
                float acceleration = input == Vector3.zero ? 18f :
                    Vector3.Dot(hostVelocity,target) < 0 ? 20f : 15f;
                // Retain the initial knockback before normal steering takes over.
                if (hostRecoil > 0)
                {
                    acceleration = 7f;
                    hostRecoil -= dt;
                }
                bool rushing = dashLeft > 0;
                if (rushing)
                {
                    hostVelocity = dashHeading*(10f*discSize);
                    dashLeft -= dt;
                }
                else hostVelocity = Vector3.MoveTowards(hostVelocity,target,dt*discSize*acceleration);
                SteerViewer(dt);
                hostDisc.position += hostVelocity*dt;
                viewerDisc.position += viewerVelocity*dt;
                if (hostVelocity.sqrMagnitude>.01f) hostDisc.forward = hostVelocity.normalized;
                if (viewerVelocity.sqrMagnitude>.01f) viewerDisc.forward = viewerVelocity.normalized;
                ResolveVacuumContact(rushing,input);
                if (dashLeft<=0) lessonHit = false;
                if (rushing && dashLeft <= 0 && !touching)
                    hostVelocity = Vector3.ClampMagnitude(hostVelocity,HostDriveSpeed*discSize);
            }
            hostMargin = arenaRadius-hostDisc.localPosition.magnitude;
            viewerMargin = arenaRadius-viewerDisc.localPosition.magnitude;
            bool lost = hostMargin < 0;
            timedOut = !lost && viewerMargin >= 0 && vacuumSeconds <= 0;
            if (!lost && viewerMargin >= 0 && !timedOut) return;

            // A ring-out takes precedence on the last tick. The host defends an exact tie.
            if (timedOut) lost = hostMargin < viewerMargin;
            duelPayout = lost ? -RingOutSheep : RingOutSheep;
            vacuumResult = lost ? "LOSE" : "WIN";
            winner = lost ? viewerDisc : hostDisc;
            vacuumResultTime = VerdictHold + (timedOut ? 0 : KnockoutDuration);
            if (crowdCheer && cheerAge>.18f) feedbackAudio.PlayOneShot(crowdCheer,.43f,2);
            // Leave loser unset on a clock decision so the knockout camera stays off.
            if (timedOut) return;
            loser = lost ? hostDisc : viewerDisc;
            exitPoint = loser.position;
            exitDirection = (exitPoint-vacuumRoot.position).normalized;
            exitRotation = loser.rotation;
            launched = landed = false;
            if (exitDirection == Vector3.zero) exitDirection = vacuumRoot.right;
            if (rider) rider.VacuumWin = false;
        }

        enum RivalMove { Approach, Recoil, Recover }
        RivalMove rivalMove;
        float rivalTimer;
        Vector3 sidestep;
        bool lessonHit;
        int contacts;

        float ImpactScale()
        {
            float age = DuelDuration-vacuumSeconds;
            if (age<3) return .45f;
            return age<7 ? Mathf.Lerp(.75f,1,(age-3)/4) : 1.3f;
        }

        void SteerViewer(float dt)
        {
            Vector3 center = vacuumRoot.position-viewerDisc.position;
            Vector3 gap = hostDisc.position-viewerDisc.position;
            Vector3 aim = (gap+hostVelocity*Mathf.Lerp(.04f,.16f,rivalDifficulty)).normalized;
            rivalTimer -= dt;
            switch (rivalMove)
            {
                case RivalMove.Recoil:
                    // Brake after the initial impulse, before steering back into play.
                    viewerVelocity = Vector3.MoveTowards(viewerVelocity,Vector3.zero,dt*discSize*8);
                    if (rivalTimer<=0)
                    {
                        rivalMove = RivalMove.Recover;
                        rivalTimer = Mathf.Lerp(.8f,.5f,rivalDifficulty);
                    }
                    return;
                case RivalMove.Recover:
                    // Slip around the player instead of immediately colliding head-on again.
                    Vector3 lane = center.normalized*(center.magnitude>arenaRadius*.55f ? 1.2f : .36f)+sidestep;
                    if (Vector3.Dot(hostVelocity,center.normalized)<-discSize*2 && gap.magnitude<discSize*3.8f)
                        lane = gap+hostVelocity*.24f;
                    viewerVelocity = Vector3.MoveTowards(viewerVelocity,lane.normalized*discSize*4.4f,dt*discSize*24);
                    if (rivalTimer<=0) rivalMove = RivalMove.Approach;
                    return;
            }
            if (center.magnitude>arenaRadius*.81f && Vector3.Dot(aim,center.normalized)<.25f)
                aim = center.normalized;
            float pace = Mathf.Lerp(3.3f,HostDriveSpeed,rivalDifficulty);
            viewerVelocity = Vector3.MoveTowards(viewerVelocity,aim*(discSize*pace),dt*discSize*18);
        }

        void ResolveVacuumContact(bool rushing,Vector3 input)
        {
            Vector3 gap = viewerDisc.position-hostDisc.position;
            float contact = discSize*(1+ViewerScale)*.5f;
            if (gap.sqrMagnitude >= contact*contact)
            {
                if (gap.sqrMagnitude > contact*contact*1.03f) touching = false;
                return;
            }
            Vector3 normal = gap.sqrMagnitude>.000001f ? gap.normalized : vacuumRoot.right;
            float correction = (contact-gap.magnitude)*.5f;
            hostDisc.position -= normal*correction;
            viewerDisc.position += normal*correction;
            float impact = Mathf.Max(0,Vector3.Dot(hostVelocity-viewerVelocity,normal));
            if (touching)
            {
                hostVelocity -= normal*impact*.5f;
                viewerVelocity += normal*impact*.5f;
                return;
            }
            touching = true;
            contacts++;
            float strength = Mathf.Clamp(impact/(discSize*5),.35f,1);
            float scale = ImpactScale();
            float direct = rushing ? Mathf.InverseLerp(.55f,1,Vector3.Dot(dashHeading,normal)) : 0;
            // A passive bump from the viewer must not count as a successful player action.
            if (firstDuel && firstHitAt < 0 && Vector3.Dot(hostVelocity,normal)>0 &&
                (rushing || Vector3.Dot(vacuumRoot.TransformDirection(input),normal)>0))
                firstHitAt = duelAge;
            float hostPush = Mathf.Max(6.1f,6.5f*scale)*(1-.32f*direct);
            float rivalPush = Mathf.Max(3.6f,(5.2f+6.4f*direct)*scale);
            if (lessonHit)
            {
                // 0.34 s of recoil plus braking travels under two widths from the fixed lesson lane.
                rivalPush = 5.9f;
                hostPush = 4.9f;
                dashCooldown = Mathf.Min(dashCooldown,.9f);
                lessonHit = false;
            }
            dashLeft = 0;
            hostRecoil = .32f;
            rivalMove = RivalMove.Recoil;
            rivalTimer = .34f;
            sidestep = Vector3.Cross(Vector3.up,normal)*(contacts%2==1 ? 1 : -1);
            // Keep some tangential motion, replace only the closing component with separation.
            hostVelocity = (hostVelocity-normal*Vector3.Dot(hostVelocity,normal))*.5f-normal*discSize*hostPush;
            viewerVelocity = (normal*rivalPush+sidestep*2.4f)*discSize;
            if (dents < 8)
            {
                dents++;
                if (dents==3 || dents==5)
                {
                    ShedArmor(dents-2);
                    ShedArmor(dents+2);
                }
                ScarDisc(hostDisc,normal);
                ScarDisc(viewerDisc,-normal);
            }
            VacuumImpact((hostDisc.position+viewerDisc.position)*.5f,strength);
            // Keep light contacts moving. Only strong impacts pause for up to two simulation steps.
            hitStop = Mathf.InverseLerp(.65f,1f,strength)*(2f/90);
        }
        private void FinishVacuum()
        {
#if UNITY_EDITOR
            if (!PreviewDrive.HasValue)
#endif
                RecordDuel(winner == hostDisc);
            ReleaseVacuum();
            int before = Round.SheepCount;
            Round.ApplyVacuumScore(duelPayout);
            int change = Round.SheepCount - before;
            LiveMetrics.Current?.Done(ToyGiftQueue.VacuumSlot, points: change);
            if (change != 0 && view)
            {
                Vector3 origin = HitCenter;
                FlyGiftSheep(view.WorldToScreenPoint(origin), change < 0, Mathf.Abs(change), origin);
            }
#if UNITY_EDITOR
            LabApplied[ToyGiftQueue.VacuumSlot] += 1;
#endif
            RefreshMovement();
        }

        private void ReleaseVacuum()
        {
            if (!vacuumRoot) return;
            if (rider) rider.RidingVacuum = rider.VacuumWin = false;
            foreach (var part in hiddenForDuel)
                if (part) part.forceRenderingOff = false;
            hiddenForDuel.Clear();
            loser = winner = null;
            player.transform.SetPositionAndRotation(vacuumReturn,vacuumFacing);
            StopInferno();
            if (armorMesh) Destroy(armorMesh);
            if (armorPaint) Destroy(armorPaint);
            if (arenaInk) Destroy(arenaInk);
            Destroy(vacuumRoot.gameObject);
            vacuumRoot = null;
            if (vacuumLineMaterial) Destroy(vacuumLineMaterial);
            if (vacuumPortrait) Destroy(vacuumPortrait);
            vacuumPortrait = null;
            if (orbit) orbit.SnapToTarget();
        }

        private void ResetVacuum(bool keepWaiting = false)
        {
            if (vacuumRoot) LiveMetrics.Current?.Done(ToyGiftQueue.VacuumSlot, interrupted: true);
            if (!keepWaiting) vacuumQueue.Clear();
            ReleaseVacuum();
        }

        bool ShowEdgeDistance(float margin) => vacuumResult != null || margin < arenaRadius*.5f;

        void DrawVerdictMarker(Transform car, Color team, float scale)
        {
            Vector2 ScreenPoint(Vector3 world)
            {
                Vector3 screen = view.WorldToScreenPoint(world);
                return new Vector2(screen.x,Screen.height-screen.y);
            }
            bool lost = car != winner;
            Vector3 radial = (car.position-vacuumRoot.position).normalized;
            if (radial == Vector3.zero) radial = vacuumRoot.right;
            Vector2 edge = ScreenPoint(timedOut ? vacuumRoot.position : vacuumRoot.position+radial*arenaRadius);
            Vector2 center = ScreenPoint(car.position);
            Color ink = lost ? new Color(1,.16f,.12f) : team;
            float pulse = .5f+.5f*Mathf.Sin(vacuumResultTime*12);
            float diameter = (lost ? 27+9*pulse : 18)*scale;
            GUI.DrawTexture(new Rect(edge.x-diameter/2,edge.y-diameter/2,diameter,diameter),
                Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,4*scale,diameter/2);
            {
                Vector2 delta = edge-center;
                Matrix4x4 saved = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,center);
                GUI.DrawTexture(new Rect(center.x,center.y-3*scale,delta.magnitude,6*scale),
                    Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,0,3*scale);
                GUI.matrix = saved;
            }
            float width = 146*scale;
            float x = Mathf.Clamp(center.x-width*.5f,4,Screen.width-width-4);
            float y = center.y+44*scale;
            if (lost)
            {
                Vector2 other = ScreenPoint(car == hostDisc ? viewerDisc.position : hostDisc.position);
                if (Mathf.Abs(other.x-center.x)<width && Mathf.Abs(other.y-center.y)<40*scale)
                    y += 42*scale;
            }
            if (y+40*scale>Screen.height) y = center.y-95*scale;
            var box = new Rect(x,y,width,36*scale);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.065f,.036f,.09f,.97f),0,10*scale);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,3*scale,10*scale);
            DuelLabel(box,lost ? GameLanguage.T("Defeat") : GameLanguage.T("Win"),20,Color.white);
        }
        void DrawVacuumDistances()
        {
            if (launched) return;
            bool verdict = vacuumResult != null;
            if (!verdict && !ShowEdgeDistance(hostMargin) && !ShowEdgeDistance(viewerMargin)) return;
            float unit = Mathf.Min(Screen.width/780f,Screen.height/780f);
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold, fontSize = Mathf.Max(11,Mathf.RoundToInt(16*unit)) };
            void Marker(Transform car,float margin,Color color)
            {
                if (verdict)
                {
                    DrawVerdictMarker(car,color,unit);
                    return;
                }
                if (!ShowEdgeDistance(margin)) return;
                Vector3 at = view.WorldToScreenPoint(car.position);
                float width = 84*unit;
                var box = new Rect(Mathf.Clamp(at.x-width*.5f,4,Screen.width-width-4),
                    Mathf.Min(Screen.height-at.y+42*unit,Screen.height-34*unit),width,30*unit);
                GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                    new Color(.065f,.036f,.09f,.94f),0,8*unit);
                style.normal.textColor = color;
                GUI.Label(box,$"{margin:F2} m",style);
            }
            Marker(hostDisc,hostMargin,new Color(.37f,.79f,1));
            Marker(viewerDisc,viewerMargin,new Color(1,.65f,.24f));
        }
        // IMGUI builds dynamic glyphs on first measurement. Spread that work over idle frames.
        IEnumerator<string> duelGlyphs;
        Font duelFont;
        int duelGlyphFrame = -1;
        GUIStyle duelMeasure;

        IEnumerable<string> DuelCaptions()
        {
            yield return GameLanguage.T("Host")+" · "+GameLanguage.T("Shepherdess");
            yield return GameLanguage.T("Knock your opponent out of the ring!");
            yield return GameLanguage.T("Viewer")+" · "+GameLanguage.T("Automatic");
            yield return GameLanguage.T("Knock the viewer out");
            yield return CenterRule;
            yield return GameLanguage.T("Shepherdess out");
            yield return "+-0123456789s "+GameLanguage.T("Sheep");
            yield return GameLanguage.T("Move");
            yield return GameLanguage.T("Sprint");
            yield return GameLanguage.T("You");
            yield return GameLanguage.T("Move toward the orange car");
            yield return GameLanguage.T("Ram the orange car out!");
            yield return GameLanguage.T("Nice hit!");
            yield return WinReward();
            yield return GameLanguage.T("Challenger");
            yield return GameLanguage.T("Host wins!");
            yield return GameLanguage.T("Challenger wins!");
            yield return GameLanguage.T("Viewer out");
            yield return GameLanguage.T("Win");
            yield return EqualRule;
            yield return GameLanguage.T("Defeat");
        }

        IEnumerable<string> DuelGlyphs()
        {
            var seen = new HashSet<string>();
            foreach (var caption in DuelCaptions())
            {
                var elements = System.Globalization.StringInfo.GetTextElementEnumerator(caption);
                while (elements.MoveNext())
                {
                    string glyph = elements.GetTextElement();
                    if (seen.Add(glyph)) yield return glyph;
                }
            }
        }

        void WarmDuelText()
        {
            if (Event.current.type != EventType.Repaint || !GameLanguage.Font || duelGlyphFrame==Time.frameCount) return;
            duelGlyphFrame=Time.frameCount;
            if (duelFont != GameLanguage.Font)
            {
                duelFont=GameLanguage.Font;
                duelMeasure=new GUIStyle(GUI.skin.label) { font=duelFont, fontStyle=FontStyle.Bold, fontSize=36 };
                duelGlyphs=DuelGlyphs().GetEnumerator();
            }
            if (duelGlyphs==null) return;
            if (duelGlyphs.MoveNext()) duelMeasure.CalcSize(new GUIContent(duelGlyphs.Current));
            else { duelGlyphs.Dispose(); duelGlyphs=null; }
        }

        static readonly Color DuelInk = new(.04f,.105f,.17f,.96f);
        static readonly Color DuelCream = new(1,.97f,.85f);
        static readonly Color DuelBlue = new(.33f,.86f,1);
        static readonly Color DuelGold = new(1,.77f,.23f);
        static readonly Color DuelRed = new(1,.36f,.36f);
        Texture2D duelCup, duelAngry;
        GUIStyle duelText;
        float hudUnit;
        Rect DuelBox(float x,float y,float w,float h) =>
            new(Screen.width*.5f+x*hudUnit,y*hudUnit,w*hudUnit,h*hudUnit);
        void DuelPanel(Rect r,Color color,float radius=16) =>
            GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius*hudUnit);

        void DuelLabel(Rect r,string text,int size,Color color)
        {
            duelText.fontSize = Mathf.Max(1,Mathf.RoundToInt(size*hudUnit));
            var content = new GUIContent(text);
            Vector2 measured = duelText.CalcSize(content);
            float scale = Mathf.Min(1,Mathf.Min(r.width/Mathf.Max(1,measured.x),r.height/Mathf.Max(1,measured.y)));
            duelText.fontSize = Mathf.Max(1,Mathf.FloorToInt(duelText.fontSize*scale));
            duelText.normal.textColor = color;
            GUI.Label(r,content,duelText);
        }

        string RivalName => string.IsNullOrWhiteSpace(vacuumName) ? GameLanguage.T("Viewer") : vacuumName;
        string WinReward() => string.Format(GameLanguage.T("Knock them out to win {0} sheep!"),
            Round.PreviewSheepDelta(RingOutSheep));
        static string CenterRule => GameLanguage.T("Closest to center wins when time runs out");
        static string EqualRule => GameLanguage.T("Host wins at equal distance");

        private void DrawVacuumHud()
        {
            WarmDuelText();
            if (!vacuumRoot || !view || Event.current.type != EventType.Repaint) return;
            hudUnit = Mathf.Min(Screen.width/780f,Screen.height/920f);
            duelText ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                fontStyle=FontStyle.Bold, padding=new RectOffset(), wordWrap=false, richText=false,
                clipping=TextClipping.Clip };
            duelText.font = GameLanguage.Font;
            if (!duelCup) duelCup = Resources.Load<Texture2D>("RoundResults/Trophy");
            if (!duelAngry) duelAngry = Resources.Load<Texture2D>("HunterHUD/PK/Mood4");
            if (vacuumResult != null)
            {
                if (loser && landed && vacuumResultTime > ResultTail)
                {
                    Vector3 center = view.WorldToViewportPoint(blastPoint);
                    blastInk.SetVector("_Blast",new Vector4(center.x,center.y,BlastDuration+ResultTail-vacuumResultTime,loser==hostDisc ? 1 : 0));
                    Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,blastInk);
                }
                if (vacuumResultTime > ResultCardTime) DrawVacuumDistances();
                else DrawDuelReceipt();
                return;
            }
            bool preparing = duelAge < VacuumStart;
            bool urgent = !preparing && vacuumSeconds <= 3 && !ShowingHit && !ShowingReward;
            int seconds = Mathf.CeilToInt(vacuumSeconds);
            float bottom = Screen.height/hudUnit;
            DuelPanel(DuelBox(-355,18,710,63),DuelInk);
            DuelLabel(DuelBox(-340,18,680,63),urgent || (ShowRules && duelAge>=VacuumEntry) ? CenterRule :
                GameLanguage.T("Knock your opponent out of the ring!"),36,urgent ? DuelGold : DuelCream);
            if (Teaching || duelAge < VacuumEntry)
            {
                DuelPanel(DuelBox(-330,90,660,52),DuelInk);
                DuelLabel(DuelBox(-320,90,290,52),GameLanguage.T("Challenger"),27,DuelGold);
                DuelLabel(DuelBox(-20,90,335,52),RivalName,30,Color.white);
            }
            else if (ShowingHit || ShowingReward)
            {
                Color accent = ShowingHit ? DuelBlue : DuelGold;
                DuelPanel(DuelBox(-332,91,664,76),accent,22);
                DuelPanel(DuelBox(-328,95,656,68),DuelInk,19);
                DuelLabel(DuelBox(-315,96,630,66),ShowingHit ? GameLanguage.T("Nice hit!") : WinReward(),
                    ShowingHit ? 43 : 37,accent);
            }
            else if (!urgent && ShowRules) DrawDuelRules(seconds);
            if (duelAge > .45f) DrawDuelDrivers();
            if (Teaching)
            {
                if (duelAge < MovePromptAt) return;
                bool charge = lesson==LessonStep.Dash;
                float y = bottom*.5f+146;
                Color accent = charge ? DuelGold : DuelBlue;
                float beat = .5f+.5f*Mathf.Cos(duelAge*7);
                DuelPanel(DuelBox(-349,y-4,698,108),Color.Lerp(accent,DuelCream,beat*.45f),27);
                DuelPanel(DuelBox(-345,y,690,100),DuelInk,24);
                DuelPanel(DuelBox(-328,y+15,155,70),accent,14);
                DuelLabel(DuelBox(-321,y+15,141,70),charge ? "SHIFT" : "D",charge ? 37 : 48,DuelInk);
                DuelLabel(DuelBox(-158,y+5,485,90),charge ? GameLanguage.T("Ram the orange car out!") :
                    GameLanguage.T("Move toward the orange car"),39,DuelCream);
                float duration = charge ? DashWait : MoveWait;
                DuelPanel(DuelBox(-318,y+115,636*Mathf.Clamp01((VacuumStart-duelAge)/duration),7),accent,4);
            }
            else if (preparing)
            {
                if (duelAge >= VacuumEntry) DrawVacuumCountdown();
            }
            else
            {
                DrawVacuumDistances();
                if (urgent)
                {
                    float pulse = Mathf.SmoothStep(0,1,(vacuumSeconds-seconds+.74f)/.25f);
                    Vector3 center = view.WorldToScreenPoint(vacuumRoot.position);
                    float mark = 30*hudUnit;
                    DuelPanel(new Rect(center.x-mark/2,Screen.height-center.y-mark/2,mark,mark),DuelGold,15);
                    DuelPanel(new Rect(center.x-mark/4,Screen.height-center.y-mark/4,mark/2,mark/2),DuelInk,8);
                    DuelPanel(DuelBox(-90,94,180,98),new Color(.76f,.1f,.12f));
                    DuelLabel(DuelBox(-88,94,176,98),$"{seconds}s",64+(int)(12*pulse),Color.white);
                }
                else if (!ShowRules)
                {
                    DuelPanel(DuelBox(-78,180,156,65),DuelInk);
                    DuelLabel(DuelBox(-74,180,148,65),$"{seconds:00}s",44,Color.white);
                }
                DrawDashStatus();
            }
        }

        void DrawDuelDrivers()
        {
            float u = hudUnit;
            Rect Badge(Transform car,float height,float width)
            {
                var pos = view.WorldToScreenPoint(car.position+Vector3.up*discSize*height);
                return new Rect(Mathf.Clamp(pos.x-width*u/2,4*u,Screen.width-(width+4)*u),
                    Mathf.Clamp(Screen.height-pos.y-64*u,251*u,Screen.height-160*u),width*u,45*u);
            }
            // The rider jumps during entry. Anchor the pointer above her head, even in close-up.
            float lift = Mathf.Max(0,(player.transform.position.y-riderOffset.y-hostDisc.position.y)/discSize-.3f);
            Rect host = Badge(hostDisc,1.65f+lift,157);
            Rect rival = Badge(viewerDisc,.85f,231);
            Rect nameArea = rival;
            if (duelAge < VacuumStart) nameArea.yMin -= 39*u;
            // A charging opponent can pass directly below the rider. Keep its name
            // clear of the rider and the impact, even when the labels don't touch.
            var hostArea = host;
            if (duelAge >= VacuumStart)
            {
                Vector3 seat = view.WorldToScreenPoint(hostDisc.position);
                hostArea.yMax = Mathf.Max(host.yMax,Screen.height-seat.y+33*u);
                hostArea.xMin += 28*u;
                hostArea.xMax -= 28*u;
            }
            if (host.Overlaps(nameArea) || hostArea.Overlaps(nameArea))
            {
                if (host.y>350*u) rival.y = host.y-55*u;
                else
                {
                    rival.y = host.y;
                    float center = Mathf.Clamp((host.center.x+rival.center.x)/2,239*u,Screen.width-239*u);
                    bool left = host.center.x<=rival.center.x;
                    host.x = center+(left ? -161 : 4)*u;
                    rival.x = center+(left ? 4 : -235)*u;
                }
            }
            DuelPanel(host,DuelBlue);
            DuelLabel(host,Teaching ? GameLanguage.T("You") : GameLanguage.T("Host"),25,DuelInk);
            for (int i=0;i<6;i++)
                DuelPanel(new Rect(host.center.x-(12-2*i)*u,host.yMax+(i*3-1)*u,(24-4*i)*u,4*u),DuelBlue,0);
            if (Teaching && duelAge < VacuumEntry) return;
            DuelPanel(rival,DuelGold);
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            var portrait = vacuumPortrait ? vacuumPortrait : defaultViewerPortrait;
            if (portrait) GUI.DrawTexture(new Rect(rival.x+5*u,rival.y+5*u,35*u,35*u),portrait,
                ScaleMode.ScaleAndCrop,true,0,Color.white,0,17*u);
            DuelLabel(new Rect(rival.x+43*u,rival.y,180*u,rival.height),RivalName,23,DuelInk);
            if (duelAge < VacuumStart)
            {
                var auto = new Rect(rival.x,rival.y-39*u,rival.width,38*u);
                DuelPanel(auto,DuelInk);
                DuelLabel(auto,GameLanguage.RightToLeft ? GameLanguage.T("Automatic")+" · "+GameLanguage.T("Viewer") : GameLanguage.T("Viewer")+" · "+GameLanguage.T("Automatic"),20,DuelGold);
            }
        }

        void DrawDuelRules(int seconds)
        {
            void Rule(int index,Texture2D icon,string goal,int delta,Color color)
            {
                float x = -360+242*index;
                DuelPanel(DuelBox(x,90,236,81),DuelInk);
                DuelLabel(DuelBox(x+6,93,224,35),goal,23,DuelCream);
                if (icon) GUI.DrawTexture(DuelBox(x+12,127,40,40),icon,ScaleMode.ScaleToFit);
                DuelLabel(DuelBox(x+54,125,173,42),delta.ToString("+0;-0;0")+" "+GameLanguage.T("Sheep"),29,color);
            }
            Rule(0,duelCup,GameLanguage.T("Knock the viewer out"),RingOutSheep,DuelGold);
            DuelPanel(DuelBox(-118,90,236,81),DuelInk);
            DuelLabel(DuelBox(-112,90,224,47),$"{seconds:00}s",38,DuelCream);
            DuelLabel(DuelBox(-112,135,224,33),EqualRule,23,DuelBlue);
            Rule(2,duelAngry,GameLanguage.T("Shepherdess out"),-RingOutSheep,DuelRed);
        }

        void DrawDashStatus()
        {
            float y = Screen.height/hudUnit-88;
            DuelPanel(DuelBox(-161,y,322,66),DuelInk);
            string caption = dashCooldown<=0 || dashLeft>0 ? GameLanguage.T("Sprint") : $"{Mathf.Ceil(dashCooldown*10)*.1f:F1}s";
            DuelLabel(DuelBox(-149,y,298,50),"SHIFT   "+caption,28,dashCooldown<=0 ? DuelBlue : Color.white);
            if (dashCooldown<DashInterval) DuelPanel(DuelBox(-134,y+51,268*(1-dashCooldown/DashInterval),6),DuelBlue,3);
        }

        void DrawVacuumCountdown()
        {
            if (Event.current.type != EventType.Repaint) return;
            float left = VacuumStart-duelAge;
            int number = Mathf.CeilToInt(left);
            float beat = 1-Mathf.SmoothStep(0,1,(number-left)/.28f);
            float unit = Mathf.Min(Screen.width/780f,Screen.height/920f);
            float cx = Screen.width*.5f, cy = Screen.height*.5f+50*unit;
            var ink = new Color(.075f,.04f,.12f,.95f);
            var gold = new Color(1,.81f,.21f);
            var style = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                fontStyle=FontStyle.Bold, padding=new RectOffset(), fontSize=Mathf.RoundToInt((136+28*beat)*unit) };
            Rect Box(float x,float y,float w,float h) => new Rect(cx+x*unit,cy+y*unit,w*unit,h*unit);
            void Panel(Rect rect,Color color,float radius) =>
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius*unit);
            void Caption(float x,float y,float width,int size,string text,Color color) =>
                DuelLabel(Box(x,y,width,42),text,size,color);
            var digit = DuelBox(-100,Mathf.Max(174,Screen.height/unit*.5f-340),200,182);
            string label = number.ToString();
            style.normal.textColor = ink;
            for (int i=0;i<8;i++)
            {
                float a = i*Mathf.PI*.25f;
                var shadow = digit;
                shadow.position += new Vector2(Mathf.Cos(a)*5,Mathf.Sin(a)*5+3)*unit;
                GUI.Label(shadow,label,style);
            }
            style.normal.textColor = gold;
            GUI.Label(digit,label,style);
            Panel(Box(-209,82,418,128),ink,17);
            style.fontSize = Mathf.RoundToInt(25*unit);
            style.normal.textColor = ink;
            for (int i=0;i<4;i++)
            {
                float x = -195+50*i;
                Panel(Box(x,97,43,42),new Color(.68f,.58f,.51f),8);
                var key = Box(x,93,43,42);
                var k = Keyboard.current;
                bool pressed = k!=null && (i switch { 0=>k.wKey, 1=>k.aKey, 2=>k.sKey, _=>k.dKey }).isPressed;
                Panel(key,pressed ? DuelBlue : DuelCream,8);
                GUI.Label(key,"WASD"[i].ToString(),style);
            }
            style.normal.textColor = gold;
            Caption(4,94,194,25,GameLanguage.T("Move"),gold);
            Panel(Box(-195,157,193,42),new Color(.15f,.44f,.68f),8);
            var kb = Keyboard.current;
            Panel(Box(-195,153,193,42),kb!=null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) ? DuelGold : DuelBlue,8);
            style.normal.textColor = ink;
            GUI.Label(Box(-195,153,193,42),"SHIFT",style);
            style.normal.textColor = gold;
            Caption(4,154,194,25,GameLanguage.T("Sprint"),gold);
        }

        void DrawDuelReceipt()
        {
            bool won = vacuumResult=="WIN";
            float age = ResultCardTime-vacuumResultTime;
            float reveal = Mathf.SmoothStep(0,1,age/.22f);
            float roll = Mathf.SmoothStep(0,1,(age-.45f)/.95f);
            Color accent = won ? DuelGold : DuelRed;
            var medal = won ? duelCup : duelAngry;
            string title = won ? GameLanguage.T("Host wins!") : GameLanguage.T("Challenger wins!");
            string reason = timedOut ? (hostMargin==viewerMargin ? EqualRule : CenterRule) :
                won ? GameLanguage.T("Viewer out") : GameLanguage.T("Shepherdess out");
            int before = Round.SheepCount;
            int delta = Round.PreviewSheepDelta(duelPayout);
            int count = before+Mathf.RoundToInt(roll*delta);
            float cy = Screen.height/hudUnit*.5f+84*(1-reveal);
            DuelPanel(new Rect(0,0,Screen.width,Screen.height),new Color(.02f,.025f,.08f,.59f*reveal),0);
            DuelPanel(DuelBox(-321,cy-211,642,444),accent,42);
            DuelPanel(DuelBox(-314,cy-204,628,430),DuelInk,36);
            if (medal) GUI.DrawTexture(DuelBox(-69,cy-294,138,138),medal,ScaleMode.ScaleToFit);
            DuelLabel(DuelBox(-298,cy-160,596,80),title,60,accent);
            DuelLabel(DuelBox(-278,cy-81,556,47),reason,32,DuelCream);
            DuelLabel(DuelBox(-276,cy-34,552,40),GameLanguage.RightToLeft ? RivalName+"  ·  "+GameLanguage.T("Challenger") : GameLanguage.T("Challenger")+"  ·  "+RivalName,24,Color.white);
            if (age<.25f) return;
            if (!catchPortraits) catchPortraits = Resources.Load<Texture2D>("HunterHUD/PK/ModeSheep");
            if (catchPortraits) GUI.DrawTextureWithTexCoords(DuelBox(-190,cy+27,97,97),catchPortraits,new Rect(0,0,.5f,1));
            DuelLabel(DuelBox(-85,cy+3,280,138),delta.ToString("+0;-0;0"),110,
                delta<0 ? DuelRed : delta>0 ? new Color(.42f,1,.65f) : DuelCream);
            DuelPanel(DuelBox(-258,cy+146,516,63),DuelCream,20);
            DuelLabel(DuelBox(-246,cy+146,180,63),GameLanguage.T("Sheep"),28,DuelInk);
            DuelLabel(DuelBox(-61,cy+146,300,63),$"{before}  →  {count}",39,DuelInk);
        }
    }
}
