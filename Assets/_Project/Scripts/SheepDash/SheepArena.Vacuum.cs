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
            var gift = vacuumQueue.Dequeue();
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
            BuildVacuumStage();
            StartInferno();
            DetailDisc(hostDisc,new Color(.03f,.4f,1),0);
            DetailDisc(viewerDisc,new Color(1,.38f,.02f),2);
            duelAge = hitPulse = hitStop = hostRecoil = 0;
            vacuumResultTime = 1;
            rider = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (rider) rider.RidingVacuum = true;
            GiftCue(ToyGiftQueue.VacuumSlot);
            hostVelocity = viewerVelocity = Vector3.zero;
            vacuumSeconds = 10;
            dashLeft = dashCooldown = 0;
            lastHostLead = timedOut = false;
            hostMargin = viewerMargin = arenaRadius*.52f;
            chargeDirection = Vector3.zero;
            recoilTime = aimTime = rushTime = 0;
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
                if (vacuumSeconds == 10)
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
                float remaining = Mathf.Min(dt, vacuumSeconds, duelAge-VacuumStart);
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
                AnimateKnockout(dt);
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
        bool lastHostLead, timedOut;
        Transform loser, winner;
        Vector3 exitPoint, exitDirection, chargeDirection;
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
                ResolveVacuumContact();
                if (rushing && dashLeft <= 0 && !touching)
                    hostVelocity = Vector3.ClampMagnitude(hostVelocity,HostDriveSpeed*discSize);
            }
            hostMargin = arenaRadius-hostDisc.localPosition.magnitude;
            viewerMargin = arenaRadius-viewerDisc.localPosition.magnitude;
            if (hostMargin != viewerMargin) lastHostLead = hostMargin > viewerMargin;
            bool inside = hostMargin >= 0 && viewerMargin >= 0;
            if (inside && vacuumSeconds > 0) return;

            dashGuide.enabled = false;
            timedOut = inside;
            // Hold the final positions before the losing car leaves the ring.
            vacuumResultTime = KnockoutDuration + VerdictHold;
            if (crowdCheer && cheerAge>.18f) feedbackAudio.PlayOneShot(crowdCheer,.43f,2);
            bool lost = !lastHostLead;
            vacuumResult = lost ? "Lost  -1" : "Win  +1";
            loser = lost ? hostDisc : viewerDisc;
            winner = lost ? viewerDisc : hostDisc;
            exitPoint = loser.position;
            exitDirection = (exitPoint-vacuumRoot.position).normalized;
            exitRotation = loser.rotation;
            launched = landed = false;
            if (exitDirection == Vector3.zero) exitDirection = vacuumRoot.right;
            if (rider) rider.VacuumWin = false;
        }

        float recoilTime, aimTime, rushTime;
        Vector3 rebound;

        void SteerViewer(float dt)
        {
            Vector3 center = vacuumRoot.position-viewerDisc.position;
            Vector3 gap = hostDisc.position-viewerDisc.position;
            float speed = Mathf.Lerp(5.2f,9.2f,rivalDifficulty);
            Vector3 pursuit = (gap+hostVelocity*Mathf.Lerp(.04f,.20f,rivalDifficulty)).normalized;
            dashGuide.enabled = false;
            Vector3 goal;
            float acceleration = 24;
            if (recoilTime > 0)
            {
                recoilTime -= dt;
                // Peel sideways when backing straight away would drive out of the ring.
                if (center.magnitude > arenaRadius*.66f && Vector3.Dot(rebound,center) < 0)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up,center.normalized);
                    if (Vector3.Dot(tangent,rebound)<0) tangent = -tangent;
                    rebound = (tangent+center.normalized*.6f).normalized;
                }
                goal = rebound*5.2f;
            }
            else if (center.magnitude > arenaRadius*.81f && Vector3.Dot(pursuit,center.normalized)<.25f)
            {
                aimTime = rushTime = 0;
                goal = center.normalized*4.6f;
            }
            else if (rushTime > 0)
            {
                rushTime -= dt;
                goal = chargeDirection*speed;
                acceleration = 36;
            }
            else if (gap.magnitude > discSize*4.5f && aimTime <= 0)
                goal = pursuit*Mathf.Lerp(3.3f,5.3f,rivalDifficulty);
            else
            {
                if (aimTime <= 0) aimTime = Mathf.Lerp(.34f,.12f,rivalDifficulty);
                aimTime -= dt;
                if (aimTime > .06f) chargeDirection = pursuit;
                goal = Vector3.zero;
                dashGuide.enabled = true;
                var start = viewerDisc.position+Vector3.up*.07f;
                dashGuide.SetPosition(0,start);
                dashGuide.SetPosition(1,start+chargeDirection*Mathf.Min(gap.magnitude,discSize*3));
                if (aimTime <= 0) rushTime = Mathf.Clamp(gap.magnitude/discSize/speed+.09f,.22f,.85f);
            }
            viewerVelocity = Vector3.MoveTowards(viewerVelocity,goal*discSize,dt*discSize*acceleration);
        }
        void ResolveVacuumContact()
        {
            Vector3 gap = viewerDisc.position-hostDisc.position;
            if (gap.sqrMagnitude >= discSize*discSize)
            {
                if (gap.sqrMagnitude > discSize*discSize*1.03f) touching = false;
                return;
            }
            Vector3 normal = gap.sqrMagnitude>.000001f ? gap.normalized : vacuumRoot.right;
            float correction = (discSize-gap.magnitude)*.5f;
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
            dashGuide.enabled = false;
            aimTime = rushTime = 0;
            recoilTime = Mathf.Lerp(.46f,.26f,rivalDifficulty);
            rebound = Quaternion.AngleAxis(dents%2 == 0 ? 23 : -23,Vector3.up)*normal;
            viewerVelocity += normal*Mathf.Max(0,discSize*4.2f-Vector3.Dot(viewerVelocity,normal));

            strength = Mathf.Max(.35f,strength);
            if (dents < 8)
            {
                dents++;
                ScarDisc(hostDisc,normal);
                ScarDisc(viewerDisc,-normal);
            }
            VacuumImpact((hostDisc.position+viewerDisc.position)*.5f,strength);
            hitStop = Mathf.Lerp(.025f,.085f,strength);
        }
        private void FinishVacuum()
        {
            bool victory = winner == hostDisc;
#if UNITY_EDITOR
            if (!PreviewDrive.HasValue)
#endif
                RecordDuel(victory);
            ReleaseVacuum();
            if (victory) Round.TryScoreGiftDefeat();
            else Round.PenalizeGiftHit();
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
            if (arenaInk) Destroy(arenaInk);
            Destroy(vacuumRoot.gameObject);
            vacuumRoot = null;
            if (vacuumLineMaterial) Destroy(vacuumLineMaterial);
            if (vacuumPortrait) Destroy(vacuumPortrait);
            vacuumPortrait = null;
            if (orbit) orbit.SnapToTarget();
        }

        private void ResetVacuum()
        {
            vacuumQueue.Clear();
            ReleaseVacuum();
        }

        bool ShowEdgeDistance(float margin) => loser || margin < arenaRadius*.5f;

        string DefeatReason()
        {
            string side = loser == hostDisc ? "BLUE" : "ORANGE";
            if (!timedOut) return side+" CROSSED THE LINE";
            if (hostMargin == viewerMargin) return "TIED DISTANCE  ·  LAST LEAD WINS";
            float gap = Mathf.Abs(hostMargin-viewerMargin);
            string distance = gap < .01f ? "< 1 cm" : $"{gap:F2} m";
            return $"TIME UP  ·  {side} CLOSER TO EDGE BY {distance}";
        }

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
            if (lost)
            {
                Vector2 other = ScreenPoint(winner.position);
                if (Mathf.Abs(other.x-center.x)<width && Mathf.Abs(other.y-center.y)<40*scale)
                    y += 42*scale;
            }
            if (y+40*scale>Screen.height) y = center.y-95*scale;
            var box = new Rect(x,y,width,36*scale);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.065f,.036f,.09f,.97f),0,10*scale);
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,3*scale,10*scale);
            style.normal.textColor = Color.white;
            string status = lost ? "LOST" : "WON";
            status += $"   {Mathf.Max(0,margin):F2} m";
            GUI.Label(box,status,style);
        }
        private void DrawEdgeComparison()
        {
            float unit = Mathf.Min(Screen.width/780f,Screen.height/780f);
            float w = 430*unit;
            float x = (Screen.width-w)/2;
            float y = Screen.height*.035f + Mathf.Clamp(Screen.height/28,22,55)*1.6f;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold, fontSize = Mathf.Max(11,Mathf.RoundToInt(16*unit)) };
            GUI.DrawTexture(new Rect(x,y,w,76*unit),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                new Color(.075f,.045f,.12f,.9f),0,15*unit);
            style.normal.textColor = new Color(1,.89f,.68f);
            string rule = "Closer to edge at 0s loses";
            if (loser)
            {
                rule = DefeatReason();
                style.fontSize = Mathf.Max(10,Mathf.RoundToInt(15*unit));
            }
            GUI.Label(new Rect(x,y,w,26*unit),rule,style);
            Color blue = new Color(.37f,.79f,1);
            Color orange = new Color(1,.65f,.24f);
            float blueDistance = Mathf.Max(0,hostMargin);
            float orangeDistance = Mathf.Max(0,viewerMargin);
            float total = blueDistance+orangeDistance;
            float share = total > 0 ? blueDistance/total : .5f;
            var track = new Rect(x+18*unit,y+49*unit,w-36*unit,16*unit);
            style.normal.textColor = blue;
            style.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(track.x,y+22*unit,track.width/2,25*unit),ShowEdgeDistance(hostMargin) ? $"BLUE   {blueDistance:F2} m" : "BLUE",style);
            style.normal.textColor = orange;
            style.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(track.center.x,y+22*unit,track.width/2,25*unit),ShowEdgeDistance(viewerMargin) ? $"ORANGE   {orangeDistance:F2} m" : "ORANGE",style);

            // Clip one full capsule so only the outer ends are rounded.
            GUI.DrawTexture(track,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,orange,0,8*unit);
            float split = Mathf.Round(track.width*share);
            if (split > 0)
            {
                GUI.BeginGroup(new Rect(track.x,track.y,split,track.height));
                GUI.DrawTexture(new Rect(0,0,track.width,track.height),Texture2D.whiteTexture,
                    ScaleMode.StretchToFill,true,0,blue,0,8*unit);
                GUI.EndGroup();
            }
            var midpoint = new Rect(track.center.x-unit,track.y-4*unit,2*unit,track.height+8*unit);
            GUI.DrawTexture(midpoint,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Color.white,0,unit);

            if (loser && !launched)
            {
                style.alignment = TextAnchor.MiddleCenter;
                DrawVerdictMarker(hostDisc,hostMargin,blue,unit,style);
                DrawVerdictMarker(viewerDisc,viewerMargin,orange,unit,style);
            }
        }
        private void DrawVacuumHud()
        {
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
            if (duelAge < VacuumStart)
            {
                DrawVacuumCountdown();
                return;
            }
            DrawEdgeComparison();
            DrawVacuumScore();
            if (!loser) DrawDashStatus();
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
            GUI.Label(box,dashLeft>0 ? "DASH!" : dashCooldown<=0 ? "SHIFT   DASH" :
                $"SHIFT   {Mathf.Ceil(dashCooldown*10)*.1f:F1}s",style);
            var bar = new Rect(x+17*u,y+40*u,202*u,5*u);
            GUI.DrawTexture(bar,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.24f,.23f,.32f),0,2*u);
            bar.width *= 1-dashCooldown/DashInterval;
            if (bar.width>0) GUI.DrawTexture(bar,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,accent,0,2*u);
        }

        void DrawVacuumCountdown()
        {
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
            GUI.Label(Box(54,89,98,53),"MOVE",style);
            Panel(Box(-145,157,193,42),new Color(.15f,.44f,.68f),8);
            Panel(Box(-145,153,193,42),new Color(.55f,.91f,1),8);
            style.normal.textColor = ink;
            GUI.Label(Box(-145,153,193,42),"SHIFT",style);
            style.normal.textColor = gold;
            GUI.Label(Box(54,149,98,53),"DASH",style);
        }

        void DrawViewerName()
        {
            Vector3 at = view.WorldToScreenPoint(viewerDisc.position+Vector3.up*discSize*.58f);
            if (at.z <= 0) return;
            at.x = Mathf.Clamp(at.x,70,Screen.width-70);
            float y = Mathf.Clamp(Screen.height-at.y-42,4,Screen.height-30);
            GUI.DrawTexture(new Rect(at.x-68,y,136,28),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.17f,.075f,.04f,.92f),0,14);
            GUI.DrawTexture(new Rect(at.x-68,y,136,28),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.59f,.13f),1,14);
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            var portrait = vacuumPortrait ? vacuumPortrait : defaultViewerPortrait;
            if (portrait) GUI.DrawTexture(new Rect(at.x-65,y+3,22,22),portrait,ScaleMode.ScaleAndCrop,true,0,Color.white,0,11);
            GUI.Label(new Rect(at.x-40,y+2,104,23),vacuumName);
        }

        void DrawVacuumScore()
        {
            var style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height/28,22,55) };
            string label = vacuumResult ?? $"{Mathf.CeilToInt(vacuumSeconds):00}s";
            var box = new Rect(Screen.width*.5f-110,Screen.height*.035f,220,style.fontSize*1.6f);
            style.normal.textColor = new Color(.18f,.06f,.02f);
            GUI.Label(box,label,style);
            box.y -= 3;
            style.normal.textColor = vacuumSeconds<=3 && vacuumResult==null ? new Color(1,.28f,.15f) : new Color(1,.82f,.35f);
            GUI.Label(box,label,style);
        }
    }
}
