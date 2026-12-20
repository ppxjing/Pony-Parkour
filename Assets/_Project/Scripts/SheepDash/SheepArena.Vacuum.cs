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

        private void HideForVacuum(Transform item)
        {
            foreach (var part in item.GetComponentsInChildren<Renderer>())
            {
                if (part.forceRenderingOff) continue;
                part.forceRenderingOff = true;
                hiddenForDuel.Add(part);
            }
        }

        readonly List<(Transform target, Vector3 start, Vector3 scale, float time)> suction = new();
        Mesh intakeMesh;
        Material intakePaint, wakePaint;
        Texture2D wakeMask;
        Transform intake;
        float intakePulse;

        // One draw for the pressure skirt, raised wind ribbons and streaks of debris.
        void BuildIntake()
        {
            intake = new GameObject("Cyclone",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            intake.SetParent(vacuumRoot,false);
            intake.localScale = Vector3.one*discSize;
            var positions = new List<Vector3>();
            var triangles = new List<int>();
            void Strip(int id,int segments)
            {
                int first = positions.Count;
                for (int i=0;i<=segments;i++)
                {
                    float t = (float)i/segments;
                    positions.Add(new Vector3(t,-1,id));
                    positions.Add(new Vector3(t,1,id));
                    if (i==0) continue;
                    int a = first+2*i;
                    triangles.Add(a-2); triangles.Add(a-1); triangles.Add(a);
                    triangles.Add(a); triangles.Add(a-1); triangles.Add(a+1);
                }
            }
            Strip(0,128);
            for (int i=1;i<=16;i++) Strip(i,56);
            for (int i=17;i<=156;i++) Strip(i,5);
            intakeMesh = new Mesh { name="Cyclone strips" };
            intakeMesh.SetVertices(positions);
            intakeMesh.SetTriangles(triangles,0);
            intakeMesh.bounds = new Bounds(Vector3.up*.25f,new Vector3(3.4f,1.5f,3.4f));
            intake.GetComponent<MeshFilter>().sharedMesh = intakeMesh;
            intakePaint = new Material(Resources.Load<Shader>("ToyDash/VacuumCyclone"));
            var draw = intake.GetComponent<MeshRenderer>();
            draw.sharedMaterial = intakePaint;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
            // Feather the wake across its width as well as along the movement path.
            wakeMask = new Texture2D(1,64,TextureFormat.RGBA32,false) { wrapMode=TextureWrapMode.Clamp };
            for (int row=0;row<64;row++)
            {
                float x = row/31.5f-1;
                wakeMask.SetPixel(0,row,new Color(1,1,1,Mathf.Exp(-7*x*x)));
            }
            wakeMask.Apply(false,true);
            wakePaint = new Material(vacuumLineMaterial) { mainTexture=wakeMask };
            intakePulse = 0;
        }

        void TickIntake(float dt,float strength)
        {
            intake.rotation = Quaternion.identity;
            intakePulse = Mathf.MoveTowards(intakePulse,0,dt*3.5f);
            intakePaint.SetVector("_Flow",new Vector4(duelAge,strength,intakePulse,0));
        }

        Vector3 riderHome;
        float previousZoom;
        int vacuumCount;

        void BeginVacuum()
        {
            LeaveToyStation();
            vacuumName = vacuumQueue.Dequeue().name;
            GiftStarted?.Invoke(ToyGiftQueue.VacuumSlot,1);
            discSize = Mathf.Clamp(playerCapsule.bounds.size.y*4f / IslandScale,2.9f,5f) * GiftModelScale;
            vacuumRoot = new GameObject("Robot Vacuum").transform;
            vacuumRoot.SetParent(transform,true);
            vacuumRoot.SetPositionAndRotation(player.FootPosition,player.transform.rotation);
            vacuumReturn = player.transform.position;
            hostDisc = MakeVacuum("Shepherd Vacuum",new Color(.04f,.52f,1),0);
            hostDisc.localScale = new Vector3(1,.52f,1);
            vacuumLineMaterial = new Material(Shader.Find("Sprites/Default"));
            DetailDisc(hostDisc,new Color(.03f,.4f,1),0);
            BuildIntake();
            for (int i=0;i<2;i++)
            {
                var rim = new GameObject("Turbo rim").AddComponent<LineRenderer>();
                rim.transform.SetParent(hostDisc,false);
                rim.useWorldSpace = false;
                rim.sharedMaterial = vacuumLineMaterial;
                rim.loop = true;
                rim.positionCount = 96;
                rim.widthMultiplier = discSize*(i==0?.016f:.01f);
                rim.startColor = rim.endColor = i==0 ? Color.cyan : Color.white;
                float radius = i==0 ? .493f : .416f;
                for (int j=0;j<96;j++)
                {
                    float angle = j*Mathf.PI/48;
                    rim.SetPosition(j,new Vector3(Mathf.Cos(angle)*radius,i==0?.24f:.304f,Mathf.Sin(angle)*radius)*discSize);
                }
            }
            rider = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (rider)
            {
                rider.RidingVacuum = true;
                riderHome = rider.transform.localPosition;
                rider.transform.position += Vector3.up*(.155f*discSize);
            }
            if (orbit) previousZoom = orbit.DistanceOverride;
            duelAge = 0;
            vacuumSeconds = DuelDuration;
            duelPayout = vacuumCount = woolLanded = woolLaunched = 0;
#if UNITY_EDITOR
            PreviewStartingScore = Round.SheepCount;
#endif
            GiftCue(ToyGiftQueue.VacuumSlot);
        }

        readonly RaycastHit[] vacuumHits = new RaycastHit[16];
        bool VacuumBlocked(Sheep sheep,Vector3 delta)
        {
            int hits = Physics.RaycastNonAlloc(player.FootPosition+Vector3.up*.32f,delta.normalized,
                vacuumHits,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for (int i=0;i<hits;i++)
            {
                var obstacle = vacuumHits[i].transform;
                if (obstacle.IsChildOf(player.transform) || obstacle.IsChildOf(sheep.Agent.transform) ||
                    obstacle.GetComponentInParent<UnityEngine.AI.NavMeshAgent>()) continue;
                return true;
            }
            return false;
        }

        bool TryVacuum(Sheep sheep,Vector3 pos)
        {
            if (!vacuumRoot || vacuumSeconds <= 0 || vacuumCount >= ToyGiftQueue.VacuumPrice + ToyGiftQueue.SkillSpread || sheep.Follows || sheep.HammerReserved || sheep.StarReserved ||
                sheep.Boosted || driftingFlock.ContainsKey(sheep)) return false;
            Vector3 delta = pos-player.FootPosition;
            if (Mathf.Abs(delta.y) > discSize*.38f || delta.sqrMagnitude > discSize*discSize*1.85f ||
                VacuumBlocked(sheep,delta)) return false;
            var visual = sheep.Visual;
            visual.SetParent(vacuumRoot,true);
            intakePulse = Mathf.Min(1,intakePulse+.65f);
            var wake = new GameObject("Suction wake").AddComponent<TrailRenderer>();
            wake.transform.SetParent(visual,false);
            wake.transform.position = visual.position+Vector3.up*.16f;
            wake.sharedMaterial = wakePaint;
            wake.numCapVertices = 4;
            wake.numCornerVertices = 3;
            wake.time = .16f;
            wake.minVertexDistance = .045f;
            wake.startWidth = .12f*discSize;
            wake.endWidth = 0;
            wake.startColor = new Color(.96f,1,1,.85f);
            wake.endColor = new Color(.08f,.76f,1,0);
            wake.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            suction.Add((visual,visual.position,visual.localScale,duelAge));
            SpawnCatchPop(sheep,amountOnly:true);
            RemoveGiftSheep(sheep);
            int before = Round.SheepCount;
            Round.ApplyVacuumScore(1);
            duelPayout += Round.SheepCount-before;
            vacuumCount++;
            PlayCatchSound();
            return true;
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

        void TickVacuum()
        {
            if (!vacuumRoot)
            {
                if (vacuumQueue.Count==0 || !view) return;
                BeginVacuum();
            }
            float dt = Time.deltaTime;
            duelAge += dt;
            vacuumSeconds = Mathf.Max(0,DuelDuration-duelAge);
            if (vacuumSeconds<=0)
            {
                TickWoolReturn(dt);
                return;
            }
            vacuumRoot.SetPositionAndRotation(player.FootPosition,player.transform.rotation);
            if (orbit) orbit.VacuumFocus = Mathf.Clamp01(duelAge*2.5f);
            if (orbit) orbit.DistanceOverride = Mathf.Lerp(orbit.DistanceOverride,
                Mathf.Max(previousZoom,discSize*1.85f),1-Mathf.Exp(-dt*7));
            for (int j=0;j<2;j++) sweepers[j].Rotate(0,880*dt,0);
            TickIntake(dt,Mathf.SmoothStep(0,1,duelAge/.32f));
            for (int i=suction.Count-1;i>=0;i--)
            {
                var (target,start,size,time) = suction[i];
                float t = Mathf.Clamp01((duelAge-time)/.36f);
                if (!target || t>=1)
                {
                    if (target) Destroy(target.gameObject);
                    suction.RemoveAt(i);
                    continue;
                }
                Vector3 end = player.FootPosition;
                Vector3 sweep = Quaternion.AngleAxis(82*t*t,Vector3.up)*(start-end);
                target.position = end+sweep*(1-t)+Vector3.up*(discSize*.23f*Mathf.Sin(t*Mathf.PI));
                target.localScale = size*(1-t*t);
            }
#if UNITY_EDITOR
            if (PreviewDrive.HasValue) player.TutorialMove = new Vector2(PreviewDrive.Value.x,PreviewDrive.Value.z);
#endif
        }

#if UNITY_EDITOR
        public Vector3 PreviewSteer()
        {
            Vector3 aim = Vector3.zero;
            float nearest = float.PositiveInfinity;
            foreach (var sheep in flock)
            {
                if (!sheep.Agent || sheep.Follows || sheep.Trap != null) continue;
                Vector3 delta = sheep.Agent.transform.position-player.FootPosition;
                if (Mathf.Abs(delta.y)>1 || delta.sqrMagnitude>=nearest || VacuumBlocked(sheep,delta)) continue;
                nearest = delta.sqrMagnitude;
                aim = Vector3.ProjectOnPlane(delta,Vector3.up).normalized;
            }
            var forward = ViewForward();
            return aim == Vector3.zero ? Vector3.right : new Vector3(Vector3.Dot(aim,Vector3.Cross(Vector3.up,forward)),0,Vector3.Dot(aim,forward));
        }
        public int VacuumCollected => vacuumCount;
        public int VacuumPoints => duelPayout;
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
        // Score is already credited. Only the visible flock waits for each landing.
        const float WoolFlight = .76f;
        int woolLaunched, woolLanded;
        float woolBounce, woolVelocity;
        readonly List<Transform> returningWool = new();
        float WoolInterval => Mathf.Min(.095f,2.2f/Mathf.Max(1,vacuumCount-1));

        void TickWoolReturn(float dt)
        {
            float age = duelAge-DuelDuration;
            vacuumRoot.SetPositionAndRotation(player.FootPosition,player.transform.rotation);
            float shrink = 1-Mathf.SmoothStep(0,1,age/.44f);
            hostDisc.localScale = new Vector3(1,.52f,1)*shrink;
            if (rider)
            {
                rider.transform.localPosition = riderHome;
                rider.transform.position += Vector3.up*(.155f*discSize*shrink);
            }
            if (intake.gameObject.activeSelf)
            {
                TickIntake(dt,shrink);
                if (shrink<=0) intake.gameObject.SetActive(false);
            }
            foreach (var bit in suction) if (bit.target) Destroy(bit.target.gameObject);
            suction.Clear();
#if UNITY_EDITOR
            if (PreviewDrive.HasValue) player.TutorialMove = Vector2.zero;
#endif
            float interval = WoolInterval;
            float end = vacuumCount==0 ? .45f : (vacuumCount-1)*interval+WoolFlight+.45f;
            if (orbit)
            {
                float blend = Mathf.SmoothStep(0,1,(end-age)/.45f);
                orbit.VacuumFocus = blend*.62f;
                orbit.DistanceOverride = Mathf.Lerp(previousZoom,Mathf.Max(previousZoom,discSize*1.85f),blend);
            }
            while (woolLaunched<vacuumCount && woolLaunched*interval<=age) woolLaunched++;
            int previous = woolLanded;
            while (woolLanded<woolLaunched && woolLanded*interval+WoolFlight<=age) woolLanded++;
            if (woolLanded>previous)
            {
                bool accent = previous==0 || woolLanded==vacuumCount || (int)(age*5)!=(int)((age-dt)*5);
                woolVelocity = Mathf.Min(5,woolVelocity+(accent ? 4.2f : .28f));
                if (previous==0 || woolLanded==vacuumCount || (int)(age*8)!=(int)((age-dt)*8))
                    PlayCatchSound();
            }
            if (age>=end) FinishVacuum();
        }

        void DrawReturningWool()
        {
            float age = duelAge-DuelDuration;
            Vector3 center = ball.gameObject.activeSelf ? ball.position :
                player.FootPosition + player.transform.forward*.45f + Vector3.up*unitSize*.5f;
            int active = woolLaunched-woolLanded;
            while (returningWool.Count<active) returningWool.Add(ShellPart(vacuumRoot));
            for (int i=0;i<returningWool.Count;i++)
            {
                var part = returningWool[i];
                part.gameObject.SetActive(i<active);
                if (i>=active) continue;
                int index = woolLanded+i;
                float t = Mathf.Clamp01((age-index*WoolInterval)/WoolFlight);
                float angle = index*2.39996f;
                Vector3 radial = new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                Vector3 start = player.FootPosition + (radial*.4f+Vector3.up*.12f)*discSize;
                Vector3 target = center + Vector3.up*radius*.78f;
                float arc = 4*t*(1-t);
                part.position = Vector3.Lerp(start,target,t)+arc*(Vector3.up*discSize*(.72f+.12f*Mathf.Sin(index))+radial*discSize*.32f);
                part.rotation = Quaternion.Euler(360*t,angle*Mathf.Rad2Deg,12*Mathf.Sin(t*6));
                part.localScale = Vector3.one*unitSize*1.2f*Mathf.SmoothStep(0,1,t*6)*Mathf.SmoothStep(0,1,(1-t)*6);
            }
        }

#if UNITY_EDITOR
        public int PreviewStartingScore { get; private set; }
        public int PreviewLanded => woolLanded;
        public int PreviewLaunched => woolLaunched;
        public bool PreviewBallVisible => ball && ball.gameObject.activeSelf;
        public float PreviewBounce => woolBounce;
#endif
        private static int VacuumReward(int caught) => caught == 0 ? 0 :
            ToyGiftQueue.VacuumPrice + Mathf.Min(ToyGiftQueue.SkillSpread, caught - 1 - ToyGiftQueue.SkillSpread);

        private void FinishVacuum()
        {
            // Captures already scored one each. Settle only the remaining successful-run bonus.
            int beforeBonus = Round.SheepCount;
            Round.ApplyVacuumScore(VacuumReward(vacuumCount) - vacuumCount);
            duelPayout += Round.SheepCount - beforeBonus;
            ReleaseVacuum();
            // Give control back before nearby wolves can bite on the release frame.
            shockwaveGrace = Mathf.Max(shockwaveGrace,.65f);
            int change = duelPayout;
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
            if (rider)
            {
                rider.RidingVacuum = rider.VacuumWin = false;
                rider.transform.localPosition = riderHome;
            }
            if (orbit) { orbit.DistanceOverride = previousZoom; orbit.VacuumFocus = 0; }
#if UNITY_EDITOR
            if (PreviewDrive.HasValue) player.TutorialMove = null;
#endif
            suction.Clear();
            returningWool.Clear();
            Destroy(intakeMesh);
            Destroy(intakePaint);
            Destroy(wakePaint);
            Destroy(wakeMask);
            Destroy(vacuumRoot.gameObject);
            vacuumRoot = null;
            Destroy(vacuumLineMaterial);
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
            if (!vacuumRoot || vacuumSeconds<=0 || !view || Event.current.type != EventType.Repaint) return;
            hudUnit = Mathf.Min(Screen.width/780f,Screen.height/920f);
            duelText ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                fontStyle=FontStyle.Bold, padding=new RectOffset(), wordWrap=false, richText=false,
                clipping=TextClipping.Clip };
            duelText.font = GameLanguage.Font;
            float top = Screen.height/hudUnit-110;
            DuelPanel(DuelBox(-180,top,360,70),new Color(.03f,.08f,.16f,.9f));
            DuelLabel(DuelBox(-170,top+4,100,60),Mathf.CeilToInt(vacuumSeconds).ToString(),36,vacuumSeconds<=3?Color.red:Color.white);
            DuelLabel(DuelBox(-65,top+4,115,60),"+"+duelPayout,38,Color.green);
            DuelLabel(DuelBox(55,top+4,115,60),"WASD",28,Color.white);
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
