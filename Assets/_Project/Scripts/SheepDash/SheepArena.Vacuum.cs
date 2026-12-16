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
            vacuumName = string.IsNullOrWhiteSpace(gift.name) ? "Viewer" : gift.name;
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
            dashKnockback = recoilTime = 0;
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

        const float VacuumEntry = 1f;
        const float VacuumStart = VacuumEntry + 3f;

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
            if (duelAge < VacuumStart)
            {
                // Hold the final entrance pose while both drivers wait for the signal.
                float t = Mathf.SmoothStep(0,1,duelAge/VacuumEntry);
                var lane = new Vector3(Mathf.Lerp(1.13f,.48f,t),0,.27f*Mathf.Sin(t*Mathf.PI))*arenaRadius;
                hostDisc.localPosition = -lane;
                viewerDisc.localPosition = lane;
                hostDisc.forward = vacuumRoot.right;
                viewerDisc.forward = -vacuumRoot.right;
                var seat = hostDisc.position+riderOffset+Vector3.up*.3f*discSize;
                player.transform.position = seat + Vector3.up*(discSize*Mathf.Sin(t*Mathf.PI));
                player.transform.rotation = hostDisc.rotation;
            }
            else if (vacuumResult == null)
            {
                if (vacuumSeconds == DuelDuration)
                {
                    hostDisc.localPosition = Vector3.left*(arenaRadius*.48f);
                    viewerDisc.localPosition = -hostDisc.localPosition;
                }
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
                if (dash && dashCooldown <= 0 && hitStop <= 0)
                {
                    dashHeading = input == Vector3.zero ? hostDisc.forward : vacuumRoot.TransformDirection(input.normalized);
                    dashLeft = .20f;
                    dashCooldown = DashInterval;
                    hostRecoil = 0;
                }
                float remaining = Mathf.Min(dt, Mathf.Min(vacuumSeconds, duelAge-VacuumStart));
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
        public float DuelStartTime => VacuumStart;
        public float DuelSecondsLeft => vacuumSeconds;
        public float DuelHit => hitPulse;
        public string DuelResult => vacuumResult;
        public float ResultTime => vacuumResultTime;
#endif
        const float HostDriveSpeed = 4.5f; // disc widths per second
        const float DashInterval = 2f;
        float dashLeft, dashCooldown, dashKnockback;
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
        const int DuelDuration = 10, RingOutSheep = 40, DrawSheep = 10;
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
                ResolveVacuumContact(rushing);
                if (rushing && dashLeft <= 0 && !touching)
                    hostVelocity = Vector3.ClampMagnitude(hostVelocity,HostDriveSpeed*discSize);
            }
            hostMargin = arenaRadius-hostDisc.localPosition.magnitude;
            viewerMargin = arenaRadius-viewerDisc.localPosition.magnitude;
            bool lost = hostMargin < 0;
            timedOut = !lost && viewerMargin >= 0 && vacuumSeconds <= 0;
            if (!lost && viewerMargin >= 0 && !timedOut) return;

            duelPayout = lost ? -RingOutSheep : timedOut ? DrawSheep : RingOutSheep;
            vacuumResult = lost ? "LOSE" : timedOut ? "DRAW" : "WIN";
            vacuumResultTime = VerdictHold + (timedOut ? 0 : KnockoutDuration);
            if (crowdCheer && cheerAge>.18f) feedbackAudio.PlayOneShot(crowdCheer,.43f,2);
            if (timedOut) return;
            winner = lost ? viewerDisc : hostDisc;
            loser = lost ? hostDisc : viewerDisc;
            exitPoint = loser.position;
            exitDirection = (exitPoint-vacuumRoot.position).normalized;
            exitRotation = loser.rotation;
            launched = landed = false;
            if (exitDirection == Vector3.zero) exitDirection = vacuumRoot.right;
            if (rider) rider.VacuumWin = false;
        }

        float recoilTime;
        Vector3 rebound;

        void SteerViewer(float dt)
        {
            // Preserve the dash impulse briefly before the viewer can turn back from the rim.
            if (dashKnockback > 0)
            {
                dashKnockback -= dt;
                return;
            }
            Vector3 center = vacuumRoot.position-viewerDisc.position;
            Vector3 gap = hostDisc.position-viewerDisc.position;
            Vector3 pursuit = (gap+hostVelocity*Mathf.Lerp(.04f,.20f,rivalDifficulty)).normalized;
            Vector3 direction = pursuit;
            if (recoilTime > 0)
            {
                recoilTime -= dt;
                if (center.magnitude > arenaRadius*.66f && Vector3.Dot(rebound,center) < 0)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up,center.normalized);
                    if (Vector3.Dot(tangent,rebound)<0) tangent = -tangent;
                    rebound = (tangent+center.normalized*.6f).normalized;
                }
                direction = rebound;
            }
            else if (center.magnitude > arenaRadius*.81f && Vector3.Dot(pursuit,center.normalized)<.25f)
                direction = center.normalized;

            // The viewer always drives at its normal pace. Only collision impulses can exceed it.
            float pace = Mathf.Lerp(3.3f,HostDriveSpeed,rivalDifficulty);
            viewerVelocity = Vector3.MoveTowards(viewerVelocity,direction*(discSize*pace),dt*discSize*18);
        }

        void ResolveVacuumContact(bool rushing)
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
            hostVelocity -= normal*impact*.85f;
            viewerVelocity += normal*impact*.85f;
            float strength = Mathf.Clamp01(impact/(discSize*5));
            if (touching) return;
            touching = true;
            dashLeft = 0;
            hostRecoil = .22f*strength;
            recoilTime = Mathf.Lerp(.46f,.26f,rivalDifficulty);
            rebound = Quaternion.AngleAxis(dents%2 == 0 ? 23 : -23,Vector3.up)*normal;
            viewerVelocity += normal*Mathf.Max(0,discSize*4.2f-Vector3.Dot(viewerVelocity,normal));

            if (rushing)
            {
                float direct = Mathf.InverseLerp(.6f,1f,Vector3.Dot(dashHeading,normal));
                dashKnockback = direct*Mathf.Lerp(.46f,.32f,rivalDifficulty);
                viewerVelocity += normal*(discSize*2.5f*direct);
            }

            strength = Mathf.Max(.35f,strength);
            if (dents < 8)
            {
                dents++;
                ScarDisc(hostDisc,normal);
                ScarDisc(viewerDisc,-normal);
            }
            VacuumImpact((hostDisc.position+viewerDisc.position)*.5f,strength);
            // Keep light contacts moving. Only strong impacts pause for up to two simulation steps.
            hitStop = Mathf.InverseLerp(.65f,1f,strength)*(2f/90);
        }
        private void FinishVacuum()
        {
            bool decisive = !timedOut;
#if UNITY_EDITOR
            decisive &= !PreviewDrive.HasValue;
#endif
            if (decisive) RecordDuel(winner == hostDisc);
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

        void DrawVerdictMarker(Transform car, float margin, Color team, float scale, GUIStyle style)
        {
            Vector2 ScreenPoint(Vector3 world)
            {
                Vector3 screen = view.WorldToScreenPoint(world);
                return new Vector2(screen.x,Screen.height-screen.y);
            }
            bool lost = car == loser;
            Vector3 radial = (car.position-vacuumRoot.position).normalized;
            if (radial == Vector3.zero) radial = vacuumRoot.right;
            Vector2 edge = ScreenPoint(vacuumRoot.position+radial*arenaRadius);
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
            if (lost || (timedOut && car == viewerDisc))
            {
                Vector2 other = ScreenPoint(car == hostDisc ? viewerDisc.position : hostDisc.position);
                if (Mathf.Abs(other.x-center.x)<width && Mathf.Abs(other.y-center.y)<40*scale)
                    y += 42*scale;
            }
            if (y+40*scale>Screen.height) y = center.y-95*scale;
            var box = new Rect(x,y,width,36*scale);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.065f,.036f,.09f,.97f),0,10*scale);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,3*scale,10*scale);
            style.normal.textColor = Color.white;
            string status = timedOut ? "IN" : lost ? "OUT" : "WON";
            status += $"   {Mathf.Max(0,margin):F2} m";
            GUI.Label(box,status,style);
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
                    DrawVerdictMarker(car,margin,color,unit,style);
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
            yield return GameLanguage.T("Stay inside")+$" {DuelDuration}s";
            yield return GameLanguage.T("Shepherdess out");
            yield return "+-0123456789s "+GameLanguage.T("Sheep");
            yield return GameLanguage.T("Move");
            yield return GameLanguage.T("Sprint");
            yield return GameLanguage.T("Win");
            yield return GameLanguage.T("Draw");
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

        private void DrawVacuumHud()
        {
            WarmDuelText();
            if (!vacuumRoot || !view) return;
            if (loser && landed)
            {
                if (Event.current.type == EventType.Repaint)
                {
                    Vector3 center = view.WorldToViewportPoint(blastPoint);
                    blastInk.SetVector("_Blast",new Vector4(center.x,center.y,BlastDuration-vacuumResultTime,loser==hostDisc ? 1 : 0));
                    Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,blastInk);
                }
            }
            else DrawViewerName();
            if (duelAge < VacuumEntry) return;
            if (vacuumResult == null) DrawDuelRules(duelAge < VacuumStart);
            if (duelAge < VacuumStart)
            {
                DrawVacuumCountdown();
                return;
            }
            DrawVacuumDistances();
            DrawVacuumScore();
            if (vacuumResult == null) DrawDashStatus();
        }

        void DrawDashStatus()
        {
            float u = Mathf.Min(Screen.width/780f,Screen.height/920f);
            float x = Screen.width*.5f-118*u, y = Screen.height-86*u;
            Color accent = dashLeft > 0 ? Color.white : new Color(.27f,.85f,1);
            var box = new Rect(x,y,236*u,53*u);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                new Color(.06f,.035f,.12f,.95f),0,14*u);
            var style = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                fontSize=Mathf.RoundToInt(22*u),fontStyle=FontStyle.Bold };
            style.normal.textColor = dashCooldown <= 0 ? accent : Color.white;
            box.height = 40*u;
            GUI.Label(box,dashLeft>0 ? GameLanguage.T("Sprint")+"!" : dashCooldown<=0 ? "SHIFT   "+GameLanguage.T("Sprint") :
                $"SHIFT   {Mathf.Ceil(dashCooldown*10)*.1f:F1}s",style);
            var bar = new Rect(x+17*u,y+40*u,202*u,5*u);
            GUI.DrawTexture(bar,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.24f,.23f,.32f),0,2*u);
            bar.width *= 1-dashCooldown/DashInterval;
            if (bar.width>0) GUI.DrawTexture(bar,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,accent,0,2*u);
        }

        Texture2D duelCup, duelHappy, duelAngry;
        static readonly Color DuelInk = new Color(.04f,.17f,.2f);
        static readonly Color DuelCream = new Color(1,.97f,.85f);

        void DrawDuelRules(bool preparing)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!duelCup) duelCup = Resources.Load<Texture2D>("RoundResults/Trophy");
            if (!duelHappy) duelHappy = Resources.Load<Texture2D>("HunterHUD/PK/Mood0");
            if (!duelAngry) duelAngry = Resources.Load<Texture2D>("HunterHUD/PK/Mood4");
            float u = Mathf.Min(Screen.width/780f,Screen.height/920f);
            Rect Box(float x,float y,float w,float h) => new Rect(Screen.width*.5f+x*u,y*u,w*u,h*u);
            var style = new GUIStyle(GUI.skin.label) { font=GameLanguage.Font, fontStyle=FontStyle.Bold,
                alignment=TextAnchor.MiddleCenter, padding=new RectOffset(), wordWrap=false };
            void Label(Rect r,string text,int size,Color tint,bool outline=false)
            {
                style.fontSize = Mathf.RoundToInt(size*u);
                while(style.fontSize>9 && style.CalcSize(new GUIContent(text)).x>r.width) style.fontSize--;
                if (outline)
                {
                    style.normal.textColor = DuelInk;
                    for (int i=0;i<8;i++)
                    {
                        float a=i*Mathf.PI*.25f;
                        var edge=r;
                        edge.position+=new Vector2(Mathf.Cos(a)*3,Mathf.Sin(a)*3+1)*u;
                        GUI.Label(edge,text,style);
                    }
                }
                style.normal.textColor=tint;
                GUI.Label(r,text,style);
            }
            if (preparing)
            {
                Label(Box(-365,43,218,54),GameLanguage.T("Host")+" · "+GameLanguage.T("Shepherdess"),24,new Color(.45f,.9f,1),true);
                Label(Box(-155,40,310,58),GameLanguage.T("Knock your opponent out of the ring!"),34,DuelCream,true);
                Label(Box(147,43,218,54),GameLanguage.T("Viewer")+" · "+GameLanguage.T("Automatic"),24,new Color(1,.74f,.28f),true);
            }
            void Medal(float x,float width,Texture2D icon,string title,string reward,Color color)
            {
                float y=preparing ? 108 : 118;
                void Fill(float dy,float h,Color tint) => GUI.DrawTexture(Box(x,y+dy,width,h),
                    Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,23*u);
                Fill(0,79,DuelInk);
                Fill(3,73,new Color(.84f,.65f,.4f));
                Fill(3,67,DuelCream);
                if (icon) GUI.DrawTexture(Box(x-19,y-4,78,78),icon,ScaleMode.ScaleToFit);
                Label(Box(x+53,y+2,width-62,31),title,18,DuelInk);
                Label(Box(x+53,y+29,width-62,38),reward,25,color);
            }
            Medal(-344,239,duelCup,GameLanguage.T("Knock the viewer out"),$"+{RingOutSheep} {GameLanguage.T("Sheep")}",new Color(.73f,.31f,.01f));
            Medal(-72,194,duelHappy,GameLanguage.T("Stay inside")+$" {DuelDuration}s",$"+{DrawSheep} {GameLanguage.T("Sheep")}",new Color(.02f,.42f,.61f));
            Medal(155,211,duelAngry,GameLanguage.T("Shepherdess out"),$"-{RingOutSheep} {GameLanguage.T("Sheep")}",new Color(.79f,.13f,.2f));
        }

        void DrawVacuumCountdown()
        {
            if (Event.current.type != EventType.Repaint) return;
            float left = VacuumStart-duelAge;
            int number = Mathf.CeilToInt(left);
            float beat = 1-Mathf.SmoothStep(0,1,(number-left)/.28f);
            float unit = Mathf.Min(Screen.width/780f,Screen.height/920f);
            float cx = Screen.width*.5f, cy = Screen.height*.5f;
            var ink = new Color(.075f,.04f,.12f,.95f);
            var gold = new Color(1,.81f,.21f);
            var style = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,
                fontStyle=FontStyle.Bold, padding=new RectOffset(), fontSize=Mathf.RoundToInt((136+28*beat)*unit) };
            Rect Box(float x,float y,float w,float h) => new Rect(cx+x*unit,cy+y*unit,w*unit,h*unit);
            void Panel(Rect rect,Color color,float radius) =>
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius*unit);
            var rules = new GUIStyle(style) { font=GameLanguage.Font, wordWrap=false };
            void Caption(float x,float y,float width,int size,string text,Color color)
            {
                rules.fontSize = Mathf.RoundToInt(size*unit);
                rules.normal.textColor = color;
                GUI.Label(Box(x,y,width,42),text,rules);
            }
            var digit = Box(-100,-142,200,200);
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
            Panel(Box(-159,82,318,128),ink,17);
            style.fontSize = Mathf.RoundToInt(25*unit);
            style.normal.textColor = ink;
            for (int i=0;i<4;i++)
            {
                float x = -145+50*i;
                Panel(Box(x,97,43,42),new Color(.68f,.58f,.51f),8);
                var key = Box(x,93,43,42);
                Panel(key,new Color(1,.97f,.86f),8);
                GUI.Label(key,"WASD"[i].ToString(),style);
            }
            style.normal.textColor = gold;
            Caption(54,94,98,25,GameLanguage.T("Move"),gold);
            Panel(Box(-145,157,193,42),new Color(.15f,.44f,.68f),8);
            Panel(Box(-145,153,193,42),new Color(.55f,.91f,1),8);
            style.normal.textColor = ink;
            GUI.Label(Box(-145,153,193,42),"SHIFT",style);
            style.normal.textColor = gold;
            Caption(54,154,98,25,GameLanguage.T("Sprint"),gold);
        }

        private GUIStyle vacuumNameStyle;
        void DrawViewerName()
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector3 at = view.WorldToScreenPoint(viewerDisc.position+Vector3.up*discSize*ViewerScale*.77f);
            if (at.z <= 0) return;
            float u = Mathf.Min(Screen.width/390f,Screen.height/520f);
            vacuumNameStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(), wordWrap = false, richText = false,
                clipping = TextClipping.Clip, normal = { textColor = Color.white }
            };
            vacuumNameStyle.fontSize = Mathf.Max(1,Mathf.RoundToInt(18*u));
            float width = Mathf.Min(176*u,52*u+vacuumNameStyle.CalcSize(new GUIContent(vacuumName)).x);
            float x = Mathf.Clamp(at.x-width*.5f,4*u,Screen.width-width-4*u);
            float y = Mathf.Clamp(Screen.height-at.y-44*u,4*u,Screen.height-40*u);
            var badge = new Rect(x,y,width,36*u);
            GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.17f,.075f,.04f,.96f),0,18*u);
            GUI.DrawTexture(badge,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.59f,.13f),1.5f*u,18*u);
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            var portrait = vacuumPortrait ? vacuumPortrait : defaultViewerPortrait;
            if (portrait) GUI.DrawTexture(new Rect(x+4*u,y+4*u,28*u,28*u),portrait,ScaleMode.ScaleAndCrop,true,0,Color.white,0,14*u);
            GUI.Label(new Rect(x+38*u,y,width-48*u,36*u),vacuumName,vacuumNameStyle);
        }

        void DrawVacuumScore()
        {
            if (Event.current.type != EventType.Repaint) return;
            float u = Mathf.Min(Screen.width/780f,Screen.height/920f);
            float left = Screen.width*.5f-158*u, top = 18*u;
            Rect Box(float x,float y,float w,float h) => new Rect(left+x*u,top+y*u,w*u,h*u);
            void Panel(Rect rect, Color tint, float radius) =>
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,radius*u);

            if (vacuumResult != null)
            {
                int delta = Round.PreviewSheepDelta(duelPayout);
                var accent = delta < 0 ? new Color(.79f,.10f,.16f) : delta > 0 ? new Color(.01f,.43f,.26f) : DuelInk;
                left = Screen.width*.5f-275*u;
                top = Screen.height*.12f;
                Panel(Box(-5,-5,560,140),DuelInk,32);
                Panel(Box(0,0,550,124),DuelCream,27);
                Panel(Box(253,20,3,84),accent,1);
                var label = new GUIStyle(GUI.skin.label) { font=GameLanguage.Font, fontStyle=FontStyle.Bold,
                    alignment=TextAnchor.MiddleCenter, padding=new RectOffset(), wordWrap=false, fontSize=Mathf.RoundToInt(50*u) };
                string verdict = vacuumResult=="WIN" ? GameLanguage.T("Win") : vacuumResult=="DRAW" ? GameLanguage.T("Draw") : GameLanguage.T("Defeat");
                var title = Box(10,0,233,124);
                var content = new GUIContent(verdict);
                while (label.fontSize>9 && label.CalcSize(content).x>title.width) label.fontSize--;
                label.normal.textColor = DuelInk;
                GUI.Label(title,content,label);
                if (!catchPortraits) catchPortraits = Resources.Load<Texture2D>("HunterHUD/PK/ModeSheep");
                if (catchPortraits) GUI.DrawTextureWithTexCoords(Box(274,22,80,80),catchPortraits,new Rect(0,0,.5f,1));
                label.normal.textColor = accent;
                label.fontSize = Mathf.RoundToInt(80*u);
                GUI.Label(Box(354,0,186,124),delta.ToString("+0;-0;0"),label);
                return;
            }
            var ink = DuelCream;
            var coral = new Color(.83f,.13f,.19f);
            var clock = vacuumSeconds<=3 ? coral : new Color(.02f,.43f,.64f);
            var track = new Color(.83f,.77f,.64f);
            var style = new GUIStyle(GUI.skin.label) { fontStyle=FontStyle.Bold, alignment=TextAnchor.MiddleCenter,
                padding=new RectOffset(), fontSize=Mathf.RoundToInt(34*u) };
            Panel(Box(-3,-3,322,91),DuelInk,23);
            Panel(Box(0,0,316,82),ink,20);
            Panel(Box(157,14,2,36),track,1);
            // Stopwatch and one segment per remaining second.
            Panel(Box(31,12,12,5),clock,2);
            Panel(Box(21,17,32,32),clock,16);
            Panel(Box(25,21,24,24),ink,12);
            Panel(Box(35,24,4,11),clock,2);
            Panel(Box(35,31,10,4),clock,2);
            style.normal.textColor = clock;
            GUI.Label(Box(56,0,92,64),$"{Mathf.CeilToInt(vacuumSeconds):00}s",style);
            float step = 280f/DuelDuration;
            for (int i=0; i<DuelDuration; i++)
            {
                Rect segment = Box(20+i*step,61,step-4,8);
                Panel(segment,track,3);
                segment.width *= Mathf.Clamp01(vacuumSeconds-i);
                if (segment.width>0) Panel(segment,clock,3);
            }
            style.font=GameLanguage.Font;
            style.fontSize=Mathf.RoundToInt(24*u);
            style.normal.textColor=DuelInk;
            GUI.Label(Box(159,0,157,64),GameLanguage.T("Draw"),style);
        }
    }
}
