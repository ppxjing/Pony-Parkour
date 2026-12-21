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

        private void HideForVacuum(Transform item)
        {
            foreach (var part in item.GetComponentsInChildren<Renderer>())
            {
                if (part.forceRenderingOff) continue;
                part.forceRenderingOff = true;
                hiddenForDuel.Add(part);
            }
        }

        const int ChargeSize = 19;
        float chargeDuration, chargeEnd;
        float ChargeStart => -2*chargeSpacing;
        float ChargeProgress(float z) => Mathf.InverseLerp(ChargeStart,chargeEnd,z);
        readonly float[] laneStart = new float[MudColumns+1], laneEnd = new float[MudColumns+1];
        int ChargeColumn(float x) => Mathf.Clamp(Mathf.RoundToInt(x*2/chargeSpacing)+MudColumns/2,0,MudColumns);

        // Project the shoreline segments onto the sweep. Each lane leaves the island at its own distance.
        void MeasureCharge()
        {
            System.Array.Fill(laneStart,float.PositiveInfinity);
            System.Array.Fill(laneEnd,float.NegativeInfinity);
            void Edge(Vector3 a,Vector3 b)
            {
                a = vacuumRoot.InverseTransformPoint(a);
                b = vacuumRoot.InverseTransformPoint(b);
                if (a.x>b.x) (a,b)=(b,a);
                if (b.x < -ChargeWidth || a.x > ChargeWidth) return;
                int last = ChargeColumn(b.x);
                for (int x=ChargeColumn(a.x);x<=last;x++)
                {
                    float t = Mathf.InverseLerp(a.x,b.x,(x-MudColumns/2)*chargeSpacing*.5f);
                    float z = Mathf.Lerp(a.z,b.z,t);
                    laneStart[x] = Mathf.Min(laneStart[x],z);
                    laneEnd[x] = Mathf.Max(laneEnd[x],z);
                }
            }
            if (islandShore)
                foreach (var wall in islandShore.GetComponentsInChildren<BoxCollider>())
                {
                    var half = wall.size.x>wall.size.z ? Vector3.right*wall.size.x*.5f : Vector3.forward*wall.size.z*.5f;
                    Edge(wall.transform.TransformPoint(wall.center-half),wall.transform.TransformPoint(wall.center+half));
                }
            if (laneEnd[MudColumns/2] < 0)
            {
                var lo = roomBounds.min;
                var hi = roomBounds.max;
                var left = new Vector3(lo.x,lo.y,hi.z);
                var right = new Vector3(hi.x,lo.y,lo.z);
                Edge(lo,left); Edge(left,hi); Edge(hi,right); Edge(right,lo);
            }
            chargeEnd = 0;
            for (int i=0;i<=MudColumns;i++) chargeEnd = Mathf.Max(chargeEnd,laneEnd[i]);
            chargeDuration = Mathf.Clamp((chargeEnd-ChargeStart)/(16*chargeSpacing),1.8f,5.5f);
            mudRows = Mathf.Clamp(Mathf.CeilToInt((chargeEnd-ChargeStart)*2/chargeSpacing),1,320);
        }

        bool OnChargeGround(int column,float z) => z>=laneStart[column] && z<=laneEnd[column];

        // Pay once, independent of how many agents the charge happens to cross.
        static int AwardCharge(SheepRound round)
        {
            int before = round.SheepCount;
            round.ApplyVacuumScore(ToyGiftQueue.VacuumPrice);
            return round.SheepCount-before;
        }


        readonly Transform[] chargers = new Transform[ChargeSize];
        float chargeFrom, chargeTo, chargeSpacing;
        readonly List<(Transform target, Vector3 start, Vector3 scale, float time)> chargeFlights = new();
        int vacuumCount;
        float ChargeWidth => ChargeSize * LaneSpacing * .5f;

        void BeginVacuum()
        {
            LeaveToyStation();
            var sender = vacuumQueue.Dequeue();
            vacuumName = sender.name;
            GiftStarted?.Invoke(ToyGiftQueue.VacuumSlot,1);
            vacuumRoot = new GameObject("Sheep Charge").transform;
            vacuumRoot.SetParent(transform,true);
            var forward = Vector3.ProjectOnPlane(player.GiftFacing*Vector3.forward,Vector3.up).normalized;
            vacuumRoot.SetPositionAndRotation(player.FootPosition,Quaternion.LookRotation(forward));
            if (orbit) orbit.ChargeHeading = vacuumRoot;
            chargeSpacing = Mathf.Max(.55f, NormalSheepDepth * ForestScale * 1.55f);
            MeasureCharge();
            chargeFrom = chargeTo = ChargeStart;
            discSize = ChargeWidth;
            ClearGain();
            duelAge = 0;
            vacuumSeconds = chargeDuration;
            vacuumCount = woolLanded = woolLaunched = 0;
            duelPayout = AwardCharge(Round);
            ShowChargeGain(duelPayout,false);
            if (!ball) BuildShell();
            for (int i=0;i<ChargeSize;i++)
                chargers[i] = ShellPart(vacuumRoot);
            MountChargeRiders(sender.avatar);
            PrepareTrail();
            GiftCue(ToyGiftQueue.VacuumSlot);
        }

        bool InCharge(Vector3 position)
        {
            Vector3 local = vacuumRoot.InverseTransformPoint(position);
            return Mathf.Abs(local.x) <= ChargeWidth && local.z >= chargeFrom && local.z <= chargeTo &&
                OnChargeGround(ChargeColumn(local.x),local.z);
        }

        bool TryVacuum(Sheep sheep, Vector3 pos)
        {
            if (!vacuumRoot || duelAge-Time.deltaTime >= chargeDuration || !InCharge(pos) ||
                sheep.Follows || sheep.Trap != null || sheep.HammerReserved || sheep.StarReserved ||
                sheep.Boosted || driftingFlock.ContainsKey(sheep) || sheep.MagnetPull || sheep.BubbleBouncing ||
                Mathf.Abs(pos.y-ChargeFloor(pos)) > chargeSpacing*2) return false;
            var visual = sheep.Visual;
            if (Round.Side == Polarity.Chase && !sheep.NightWhite)
            {
                // The same agent represents a wolf at night. Return white wool to the ball.
                visual = ShellPart(vacuumRoot);
                visual.position = pos+Vector3.up*unitSize;
            }
            visual.SetParent(vacuumRoot,true);
            chargeFlights.Add((visual,visual.position,visual.localScale,duelAge));
            RemoveGiftSheep(sheep);
            vacuumCount++;
            woolLaunched++;
            return true;
        }

        Terrain meadow;
        TerrainData originalMeadow, chargeMeadow;
        readonly List<(GameObject item,float z,Vector3 scale)> trailProps = new();
        readonly List<(int index,float z)> trailTrees = new();
        Mesh mud;
        Texture2D mudTexture;
        const int MudColumns = ChargeSize*ChargeScale*2;
        int mudRows;
        int mudRowsShown;
        Transform trailRoot;
        float restoreAfter;

        float ChargeFloor(Vector3 point) => meadow
            ? meadow.SampleHeight(point) + meadow.transform.position.y : vacuumRoot.position.y;

        static bool IsForestSpruce(string label) =>
            label.StartsWith("P_tdFF_spruce_",System.StringComparison.OrdinalIgnoreCase);

        void PrepareTrail()
        {
            if (!ForestActive) return;
            meadow = Terrain.activeTerrain;
            chargeTo = chargeEnd;
            trailRoot = new GameObject("Hoofprints").transform;
            trailRoot.SetPositionAndRotation(vacuumRoot.position,vacuumRoot.rotation);
            foreach (var item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!InCharge(item.position)) continue;
                string label = item.name;
                if (label != "Tree trunk" && !IsForestSpruce(label) && !label.StartsWith("P_rock_") &&
                    !label.StartsWith("P_Pebble_group_") && !label.StartsWith("P_Grass_Tall_") &&
                    !label.StartsWith("P_crystal_node_") && !label.StartsWith("P_Reeds_") &&
                    !label.StartsWith("P_mushroom_",System.StringComparison.OrdinalIgnoreCase) &&
                    !label.StartsWith("P_Bush_") && !label.StartsWith("P_clover_") &&
                    !label.StartsWith("P_plants_",System.StringComparison.OrdinalIgnoreCase)) continue;
                if (item.parent && item.parent.name.StartsWith("P_rock_")) continue;
                trailProps.Add((item.gameObject,trailRoot.InverseTransformPoint(item.position).z,item.localScale));
            }
            if (meadow)
            {
                originalMeadow = meadow.terrainData;
                for (int i=0;i<originalMeadow.treeInstanceCount;i++)
                {
                    var tree = originalMeadow.GetTreeInstance(i);
                    var pos = meadow.transform.position + Vector3.Scale(tree.position,originalMeadow.size);
                    if (InCharge(pos)) trailTrees.Add((i,trailRoot.InverseTransformPoint(pos).z));
                }
                if (trailTrees.Count>0)
                {
                    chargeMeadow = Instantiate(originalMeadow);
                    meadow.terrainData = chargeMeadow;
                }
            }
            BuildMud();
            BeginSpray();
            chargeTo = chargeFrom;
        }

        void Trample()
        {
            if (!trailRoot) return;
            foreach (var (item,z,scale) in trailProps)
            {
                if (!item || z<chargeFrom || z>chargeTo || (z==chargeFrom && chargeFrom > -2*chargeSpacing)) continue;
                if (IsForestSpruce(item.name))
                {
                    var tree = item.transform;
                    flyingSpruces.Add((tree,tree.position,tree.rotation,scale,0));
                }
                else item.SetActive(false);
            }
            foreach (var (index,z) in trailTrees)
            {
                if (z<chargeFrom || z>chargeTo) continue;
                var tree = chargeMeadow.GetTreeInstance(index);
                tree.widthScale = tree.heightScale = .001f;
                chargeMeadow.SetTreeInstance(index,tree);
            }
            int rows = Mathf.Clamp(Mathf.FloorToInt(ChargeProgress(chargeTo)*mudRows),0,mudRows);
            if (rows <= mudRowsShown) return;
            mudRowsShown = rows;
            var section = mud.GetSubMesh(0);
            section.indexCount = rows*MudColumns*6;
            mud.SetSubMesh(0,section);
        }

        // Build a single strip and reveal it behind the running sheep.
        void BuildMud()
        {
            var surface = VacuumPart(trailRoot,PrimitiveType.Quad,Vector3.one,Vector3.zero,
                new Color(.39f,.21f,.095f));
            surface.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            int stride = MudColumns+1;
            var points = new Vector3[stride*(mudRows+1)];
            var uv = new Vector2[points.Length];
            var triangles = new int[mudRows*MudColumns*6];
            int n = 0;
            for (int row=0;row<=mudRows;row++)
            for (int x=0;x<=MudColumns;x++)
            {
                int a = row*stride+x;
                float edge = x==0 || x==MudColumns ? .38f*Mathf.Sin(row*2.2f+x) : 0;
                var p = new Vector3((x*.5f-MudColumns*.25f+edge)*chargeSpacing,0,Mathf.Lerp(ChargeStart,chargeEnd,(float)row/mudRows));
                p.y = ChargeFloor(trailRoot.TransformPoint(p))-trailRoot.position.y+.032f+.012f*Mathf.Sin(a*17);
                if (row==0 || row==mudRows) p.z += .46f*chargeSpacing*Mathf.Sin(x*3.7f);
                points[a] = p;
                uv[a] = new Vector2(x/8f,row/8f);
                if (row==mudRows || x==MudColumns) continue;
                if (!OnChargeGround(x,p.z)) { n+=6; continue; }
                triangles[n++]=a; triangles[n++]=a+stride; triangles[n++]=a+1;
                triangles[n++]=a+1; triangles[n++]=a+stride; triangles[n++]=a+stride+1;
            }
            mud = new Mesh {name="Trampled meadow",vertices=points,uv=uv,triangles=triangles};
            mud.RecalculateNormals();
            surface.GetComponent<MeshFilter>().sharedMesh = mud;
            // One repeating tile spans four lanes. Each hoof leaves two shallow impressions.
            const int size = 128;
            mudTexture = new Texture2D(size,size,TextureFormat.RGBA32,true);
            var pixels = new Color32[size*size];
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                int lane = x/32;
                float dx = Mathf.Abs(x%32-16+2*Mathf.Sin(y*.09f+lane)) - 2.6f;
                float dy = (y+lane*7+(x%32<16 ? 1 : 0))%32-16;
                float print = dx*dx*.3f+dy*dy*.05f;
                float shade = .47f+.42f*Mathf.PerlinNoise(x*.06f,y*.06f)+.2f*Mathf.PerlinNoise(x*.53f,y*.53f);
                if (print<1.6f) shade *= print<1 ? .42f : 1.25f;
                pixels[y*size+x] = new Color(shade,shade,shade);
            }
            mudTexture.SetPixels32(pixels);
            mudTexture.Apply(true,true);
            var renderer = surface.GetComponent<Renderer>();
            renderer.SetPropertyBlock(null);
            mudPaint = new Material(Shader.Find("Sprites/Default")) { mainTexture=mudTexture };
            renderer.sharedMaterial = mudPaint;
            mudColors = new Color32[points.Length];
            System.Array.Fill(mudColors,new Color32(136,79,42,255));
            mud.colors32 = mudColors;
            mudRowsShown = -1;
        }

        void RestoreTrail()
        {
            foreach (var flight in flyingSpruces)
                if (flight.tree) flight.tree.SetPositionAndRotation(flight.start,flight.rotation);
            flyingSpruces.Clear();
            foreach (var (item,_,scale) in trailProps)
                if (item) { item.transform.localScale = scale; item.SetActive(true); }
            if (mudPaint) Destroy(mudPaint);
            mudColors = null;
            trailProps.Clear();
            trailTrees.Clear();
            if (mud) Destroy(mud);
            mud = null;
            if (mudTexture) Destroy(mudTexture);
            mudTexture = null;
            if (chargeMeadow)
            {
                if (meadow && meadow.terrainData == chargeMeadow) meadow.terrainData = originalMeadow;
                Destroy(chargeMeadow);
            }
            if (trailRoot) Destroy(trailRoot.gameObject);
            trailRoot = null;
            chargeMeadow = null;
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
                if (trailRoot) return;
                BeginVacuum();
            }
            float dt = Time.deltaTime;
            duelAge += dt;
            vacuumSeconds = Mathf.Max(0,chargeDuration-duelAge);

            if (duelAge-dt < chargeDuration)
            {
                float t = Mathf.Min(1,duelAge/chargeDuration);
                chargeFrom = chargeTo;
                chargeTo = Mathf.Lerp(ChargeStart,chargeEnd,t);
                for (int i=0;i<ChargeSize;i++)
                {
                    var runner = chargers[i];
                    int column = (2*i+1)*ChargeScale;
                    bool onLand = OnChargeGround(column,chargeTo);
                    if (runner.gameObject.activeSelf!=onLand) runner.gameObject.SetActive(onLand);
                    if (!onLand) continue;
                    float phase = duelAge*10+i*.72f;
                    Vector3 p = vacuumRoot.TransformPoint(new Vector3((i-ChargeSize/2)*LaneSpacing,0,chargeTo));
                    p.y = ChargeFloor(p)+LaneSpacing*(.51f+.13f*Mathf.Abs(Mathf.Sin(phase)));
                    runner.position = p;
                    runner.localRotation = Quaternion.Euler(12*Mathf.Cos(phase),0,4*Mathf.Sin(phase));
                    runner.localScale = Vector3.one*LaneSpacing*1.38f*Mathf.SmoothStep(0,1,(laneEnd[column]-chargeTo)/LaneSpacing)*Mathf.SmoothStep(0,1,duelAge/.22f);
                }
                Trample();
                SprayHooves(dt);
            }
            UpdateChargeLeader();
            int landed = woolLanded;
            for (int i=chargeFlights.Count-1;i>=0;i--)
            {
                var (target,start,size,time) = chargeFlights[i];
                float t = Mathf.Clamp01((duelAge-time)/WoolFlight);
                if (!target || t>=1)
                {
                    if (target) Destroy(target.gameObject);
                    chargeFlights.RemoveAt(i);
                    woolLanded++;
                    continue;
                }
                // Ease into the visible foreground, then land on the near side of the moving flock.
                Vector3 center = ball.gameObject.activeSelf ? ball.position : player.FootPosition+Vector3.up*unitSize;
                Vector3 right = view.transform.right;
                float side = Vector3.Dot(start-center,right) >= 0 ? 1 : -1;
                Vector3 near = (view.transform.position-center).normalized;
                var rim = (near*.65f + right*(side*.58f) + Vector3.up*.52f).normalized;
                Vector3 end = center+rim*radius;
                float distance = Vector3.Distance(start,end);
                float lift = Mathf.Min(6f,chargeSpacing*1.8f+distance*.12f);
                var approach = end+right*(side*chargeSpacing*1.45f)+Vector3.up*chargeSpacing;
                float u = 1-t;
                target.position = start*(u*u*u)+approach*(3*u*t)+end*(t*t*t)
                    +Vector3.up*(lift*4*t*u*u);
                // Keep the captured sheep's normal world size. Perspective supplies the growth.
                target.localScale = size;
            }
            if (landed!=woolLanded)
            {
                woolVelocity = 4;
                PlayCatchSound();
            }
            if (duelAge>=chargeDuration+WoolFlight+.1f)
            {
                restoreAfter = RecoveryDuration;
                FinishVacuum();
            }
        }

#if UNITY_EDITOR
        public int VacuumCollected => vacuumCount;
        public int VacuumPoints => duelPayout;
        public float PreviewChargeEnd => chargeEnd;
        public float PreviewFront => chargeTo;
        public float PreviewChargeDuration => chargeDuration;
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
        const float WoolFlight = 1.18f;
        int woolLaunched, woolLanded;
        float woolBounce, woolVelocity;
#if UNITY_EDITOR
        public void PreviewFaceTree()
        {
            float nearest = float.PositiveInfinity;
            foreach (var item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!IsForestSpruce(item.name)) continue;
                var delta = Vector3.ProjectOnPlane(item.position-player.FootPosition,Vector3.up);
                if (delta.sqrMagnitude<1 || delta.sqrMagnitude>=nearest) continue;
                nearest = delta.sqrMagnitude;
                player.RocketVisuals.forward = delta.normalized;
            }
        }
        public int PreviewTrailProps => trailProps.Count;
        public int PreviewTrailTrees => trailProps.FindAll(entry => IsForestSpruce(entry.item.name)).Count;
        public int PreviewAirborne => flyingSpruces.Count;
        public int PreviewDust => chargeDust ? chargeDust.particleCount+chargeDirt.particleCount : 0;
        public int PreviewGain => displayedGain;
        public int PreviewLanded => woolLanded;
        public int PreviewLaunched => woolLaunched;
        public bool PreviewBallVisible => ball && ball.gameObject.activeSelf;
        public float PreviewBounce => woolBounce;
#endif
        private void FinishVacuum()
        {
            ReleaseVacuum();
            // Give control back before nearby wolves can bite on the release frame.
            shockwaveGrace = Mathf.Max(shockwaveGrace,.65f);
            int change = duelPayout;
            ShowChargeGain(change,true);
            LiveMetrics.Current?.Done(ToyGiftQueue.VacuumSlot, points: change);
            if (change != 0 && view)
            {
                Vector3 origin = HitCenter;
                FlyGiftSheep(view.WorldToScreenPoint(origin), change < 0, Mathf.Min(18,Mathf.Abs(change)));
            }
#if UNITY_EDITOR
            LabApplied[ToyGiftQueue.VacuumSlot] += 1;
#endif
            RefreshMovement();
        }

        private void ReleaseVacuum()
        {
            if (!vacuumRoot) return;

            chargeFlights.Clear();
            ClearChargeRiders();
            if (orbit) orbit.ChargeHeading = null;
            Destroy(vacuumRoot.gameObject);
            vacuumRoot = null;
            Destroy(vacuumLineMaterial);
        }

        private void ResetVacuum(bool keepWaiting = false)
        {
            if (vacuumRoot) LiveMetrics.Current?.Done(ToyGiftQueue.VacuumSlot, interrupted: true);
            ClearGain();
            RestoreTrail();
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
            DuelPanel(DuelBox(-50,top,100,70),new Color(.03f,.08f,.16f,.9f));
            DuelLabel(DuelBox(-50,top+4,100,60),Mathf.CeilToInt(vacuumSeconds).ToString(),36,vacuumSeconds<=3?Color.red:Color.white);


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
