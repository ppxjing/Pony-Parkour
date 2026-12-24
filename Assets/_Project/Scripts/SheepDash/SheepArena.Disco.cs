using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Adventure.Player;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private DiscoStage disco;
        private Vector3 DiscoTarget => ball && ball.gameObject.activeInHierarchy ? ball.position : player.FootPosition;
        internal Vector3 ConcertFeet => player.FootPosition;
        internal float ConcertRadius => Mathf.Clamp(Vector3.Distance(ConcertFeet, DiscoTarget) * 1.55f, 1.25f, 2.5f);
        private ShepherdAnimator dancer;
        internal bool DiscoPlaying => disco;
        internal Vector4 DiscoSky => disco ? disco.SkyCue : Vector4.zero;
        private bool DiscoEncore => disco && disco.Encore;
        private bool WhiteDiscoFlock => disco && Round.Side == Polarity.Chase;
        private float previousDistance;
        private int dancePlaces, danceRipples;

        private void OnDisable()
        {
            Camera.onPreCull -= FrameWorldGifts;
            Camera.onPostRender -= RestoreWorldGifts;
            RestoreWorldGifts(view);
            RestoreBallBonk();
            if (shepherdPose) shepherdPose.ResetBonkShape();
            FocusComment(false);
            EndCreator();
            ClearCreatorRain();
            EndStorm();
            RestoreCatchVisuals();
            lift = default;
            StopFlockPose();
            LeaveToyStation();
            feedbackAudio?.Reset();
            ReleaseOwnerFoot();
            EndRocketView();
            StopDisco();
        }
        private bool roomWasMuted;

        private sealed partial class Sheep
        {
            public Transform LeftHoof, RightHoof;
            public Quaternion LeftRest, RightRest;
            public bool Dancing, Approaching;
        }

        private static Texture2D danceBubble;
        private SheepHud discoHud;

        public void WakeOwner(string sender = null)
        {
            if (disco || Round.Status != RoundStatus.Playing) return;
            if (!view) view = Camera.main;
            if (!view) return;
            ResetKing();
            LeaveToyStation();
            var origin = player.FootPosition;
            var stage = new GameObject("Wake Owner 67");
            var danceSpot = PositionConcert(stage.transform, origin);
            player.TeleportAndReset(danceSpot, Quaternion.LookRotation(-stage.transform.forward), keepSpringShoes: true);
            disco = stage.AddComponent<DiscoStage>();
            dancePlaces = danceRipples = 0;
            if (orbit) previousDistance = orbit.DistanceOverride;
            if (roomMusic)
            {
                roomWasMuted = roomMusic.mute;
                roomMusic.mute = true;
            }
            discoHud = FindFirstObjectByType<SheepHud>();
            var dancerWool = WhiteDiscoFlock ? wildModelMaterial : ConstellationWool(wildModelMaterial);
            disco.Begin(this, sheepModel, dancerWool);
            if (WhiteDiscoFlock) RefreshDiscoFlock();
            if (discoHud) discoHud.BindDiscoReceipt(sender);
            FrameConcert();
            dancer = player.GetComponentInChildren<ShepherdAnimator>();
            GiftRipple(danceSpot, new Color(1,.2f,.78f));
        }

        private float concertDepth, concertHalfArc;
        private static readonly Vector3 ConcertFocus = Vector3.up * DiscoStage.LeaderCenter;
        private const float ConcertPitch = 2.5f;
        private Terrain concertTerrain;
        private readonly System.Collections.Generic.List<Renderer> concertTrees = new();

        private void ClearConcertView(Transform stage)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain && terrain.drawTreesAndFoliage)
            {
                concertTerrain = terrain;
                terrain.drawTreesAndFoliage = false;
            }
            // Standalone spruces also have child LODs. Leave their colliders alone.
            foreach (var item in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                var p = stage.InverseTransformPoint(item.position);
                if (p.z > 15 || p.z < -concertDepth - 8 || Mathf.Abs(p.x) > 110 || !IsForestSpruce(item.name)) continue;
                foreach (var mesh in item.GetComponentsInChildren<Renderer>(true))
                {
                    if (mesh.forceRenderingOff) continue;
                    mesh.forceRenderingOff = true;
                    concertTrees.Add(mesh);
                }
            }
        }
        private Vector3 PositionConcert(Transform stage, Vector3 origin)
        {
            // Choose an open aisle once. Neither the towers nor the camera follow the player into furniture.
            // Reserve the full reward up front so the runway stays fixed during the drops.
            float initial = unitSize * .5f;
            float finalRadius = initial + (FlockRadius(Round.FlockCount + ToyGiftQueue.OwnerSheep) - initial) * flockSizeMultiplier;
            float showRadius = Mathf.Clamp(Mathf.Max(this.radius, finalRadius), 0f, MaxFlockRadius);
            float showScale = showRadius / 5.5f;
            concertDepth = Mathf.Max(52f, 68f / view.aspect);
            // Keep the outer edge of the frame inside the LED wall on wide screens.
            float halfFov = Mathf.Atan(view.aspect * Mathf.Tan(BaseFov * .5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
            concertHalfArc = Mathf.Clamp(76f - halfFov, 10f, ForestActive ? 24f : 14f);
            // Use the left side of the lit tiles to separate the flock from the lead dancer.
            var danceMark = new Vector3(-6f, 0, -DiscoStage.DanceMark);
            if (ForestActive)
            {
                // Keep the dance mark inside the south bank throughout the orbit.
                const float maxRunwayScale = .85f;
                float scale = Mathf.Min(maxRunwayScale, Mathf.Max(GiftModelScale * Mathf.Min(.54f, 19f / concertDepth), showScale));
                // Keep even the back of the mirror ball (z=9, radius 7.5 plus tiles)
                // on the camera side of the enlarged fountain monument.
                const float monumentClearance = 6f, stageRear = 17f;
                var stageCenter = forestPond.position + Vector3.back * (monumentClearance + stageRear * scale);
                stage.localScale = Vector3.one * scale;
                stage.SetPositionAndRotation(stageCenter, Quaternion.identity);
                ClearConcertView(stage);
                return stage.TransformPoint(danceMark) + Vector3.up * .03f;
            }
            var concertTilt = Quaternion.Euler(ConcertPitch, 0, 0);
            float sweep = Mathf.Sin(concertHalfArc * Mathf.Deg2Rad) * concertDepth;
            var center = roomBounds.center;
            center.y = roomFloorY ?? origin.y;
            var cameraOffset = ConcertFocus - concertTilt * Vector3.forward * concertDepth;
            // Mesh-only props (books, shelves) can block the view without a physics collider.
            var scenery = new System.Collections.Generic.List<Bounds>();
            foreach (var prop in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                Bounds box = prop.bounds;
                if (!prop.enabled || box.max.y<center.y+.32f || box.min.y>center.y+14 ||
                    box.size.sqrMagnitude<.6f || box.size.x>roomBounds.size.x*.8f ||
                    box.size.z>roomBounds.size.z*.8f || prop.transform.IsChildOf(player.transform)) continue;
                scenery.Add(box);
            }
            float best = float.MaxValue;
            var hits = new Collider[128];
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            var bounds = playerCapsule.bounds;
            float radius = bounds.extents.x;
            float height = bounds.size.y;
            // Check clearance at the same tile used by the forest stage.
            Vector3 danceSpot = playerStart;
            for (int size=0;size<5;size++)
            {
                float scale = Mathf.Max(.58f, showScale) - .058f*size;
                for (int turn=0;turn<4;turn++)
                {
                    var aim = Quaternion.Euler(0,90*turn,0);
                    var cameraAim = aim * concertTilt;
                    for (int x=-2;x<=2;x++)
                    for (int z=-2;z<=2;z++)
                    {
                        var spot = center + aim * new Vector3(x*3,0,-cameraOffset.z*scale*.42f+z*3);
                        float cost = size*3 + .04f*Vector3.Distance(origin,spot);
                        if (cost>=best) continue;
                        // Reserve space for the full hop and two tapered sections of the viewing frustum.
                        for (int part=0; part<3 && cost<best;part++)
                        {
                            float length = (concertDepth-6)/2;
                            var offset = part==0 ? new Vector3(0,16,2) :
                                ConcertFocus - concertTilt * Vector3.forward * (6 + length*(part-.5f));
                            var half = part==0 ? new Vector3(36,15.6f,8) : new Vector3(part==1?30:15,part==1?16.8f:9,length/2);
                            if (part>0) half.x += sweep * (6+length*part) / concertDepth;
                            int n = Physics.OverlapBoxNonAlloc(spot+aim*offset*scale,half*scale,hits,part==0 ? aim : cameraAim,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                            for (int i=0;i<n;i++)
                            {
                                var box = hits[i].bounds;
                                if (box.max.y <= center.y+.12f || box.size.sqrMagnitude<.32f || hits[i].transform.IsChildOf(player.transform)) continue;
                                cost += 20 + Mathf.Min(100,box.size.sqrMagnitude);
                            }
                        }
                        if (cost>=best) continue;

                        foreach (var box in scenery)
                        {
                            Vector3 local = Quaternion.Inverse(aim)*(box.center-spot)/scale;
                            Vector3 ext = box.extents/scale;
                            if ((turn&1)!=0) (ext.x,ext.z)=(ext.z,ext.x);
                            local = Quaternion.Inverse(concertTilt) * (local - ConcertFocus);
                            var up = concertTilt * Vector3.up;
                            ext = new Vector3(ext.x, up.y*ext.y + up.z*ext.z, up.z*ext.y + up.y*ext.z);
                            if (local.z-ext.z>10 || local.z+ext.z < -concertDepth) continue;
                            float fraction = Mathf.Clamp01((local.z+ext.z+concertDepth)/(concertDepth-3));
                            if (Mathf.Abs(local.x)-ext.x>Mathf.Lerp(sweep,36,fraction)+.35f ||
                                Mathf.Abs(local.y)-ext.y>17*fraction+.35f) continue;
                            cost+=120+Mathf.Min(100,box.size.sqrMagnitude);
                            if (cost>=best) break;
                        }
                        if (cost>=best) continue;
                        var mark = spot + aim * danceMark * scale;
                        if (!NavMesh.SamplePosition(mark, out var floor, .45f, filter) ||
                            Mathf.Abs(floor.position.y - center.y) > .25f) continue;
                        var feet = floor.position + Vector3.up * .03f;
                        var bottom = feet + Vector3.up * radius;
                        var top = feet + Vector3.up * (height - radius);
                        var cameraPoint = spot + aim * cameraOffset * scale;
                        int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, hits,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        bool blocked = false;
                        for (int i = 0; i < count; i++)
                            if (!hits[i].transform.IsChildOf(player.transform)) { blocked = true; break; }
                        if (blocked) continue;
                        if (Physics.Linecast(cameraPoint, top, out var obstacle, Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore) && !obstacle.transform.IsChildOf(player.transform)) continue;
                        best = cost;
                        danceSpot = feet;
                        stage.SetPositionAndRotation(spot,aim);
                        stage.localScale = Vector3.one*scale;
                    }
                }
            }
            // If no aisle fits, anchor the runway to the known playable spawn.
            if (best == float.MaxValue)
            {
                stage.localScale = Vector3.one * .35f;
                stage.position = danceSpot - danceMark * stage.localScale.x;
            }
            return danceSpot;
        }

        private void FrameConcert()
        {
            if (!orbit || usingClaw) return;
            var stage = disco.transform;
            // FrameConcert places the camera behind the aim, so positive yaw starts on the left.
            float yaw = Mathf.Lerp(concertHalfArc, -concertHalfArc, disco.CameraProgress);
            orbit.FrameConcert(stage.TransformPoint(ConcertFocus),
                stage.rotation * Quaternion.Euler(ConcertPitch, yaw, 0), concertDepth * stage.localScale.x);
            view.fieldOfView = BaseFov;
            if (discoHud) discoHud.PositionDiscoReceipt(disco.LeaderVisible
                ? view.WorldToViewportPoint(disco.HeadAnchor) : default);
        }

        private void PauseDisco(bool paused)
        {
            if (disco) disco.SetPaused(paused);
        }

        private void TickDisco()
        {
            if (!disco) return;
            PauseDisco(false);
            bool wasEncore = disco.Encore;
            if (!disco.Advance())
            {
                // Only a completed party starts a fresh day. Cleanup can also run on exit.
                Round.EnterPhase(Polarity.Catch);
                LiveMetrics.Current?.Done(ToyGiftQueue.WakeSlot);
                StopDisco();
                return;
            }
            if (!disco.Encore) FrameConcert();
            else if (!wasEncore) ReleaseConcertCamera();
            if (!dancer || usingClaw || !player.enabled) return;
            if (!ManualBubbleFlight && Keyboard.current?.eKey.wasPressedThisFrame == true) dancer.ToggleDance();
            dancer.DanceSway = disco.Sway;
        }

        private void DrawDanceHint()
        {
            if (!disco || disco.Encore || !view || Time.timeScale <= 0 || Round.Status != RoundStatus.Playing ||
                Event.current.type != EventType.Repaint) return;
            float h = Mathf.Min(Screen.width / 6f, Mathf.Clamp(Screen.height * .055f, 34, 62));
            var ink = new Color32(66, 44, 58, 255);
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, richText = false, wordWrap = false,
                clipping = TextClipping.Clip, fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(h * .43f), normal = { textColor = ink }
            };
            if (!dancer || !player.enabled || usingClaw) return;
            if (!danceBubble) danceBubble = CreateSpeechBubble(490);
            var box = new Rect(Mathf.Min(Screen.width*.58f, Screen.width-5*h), Screen.height*.69f, 4.8f*h, h);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, h*132/102), danceBubble);
            GUI.DrawTexture(new Rect(box.x+.22f*h, box.y+.16f*h, .72f*h, .68f*h),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1,.8f,.2f), 0, .14f*h);
            style.normal.textColor = ink;
            GUI.Label(new Rect(box.x+.22f*h, box.y, .72f*h, h), "E", style);
            GUI.Label(new Rect(box.x+h, box.y, box.width-1.16f*h, h),
                dancer.Dancing ? GameLanguage.T("Stop dancing") : GameLanguage.T("Join the dance"), style);
        }

        private void DanceSheep(Sheep sheep)
        {
            if (!sheep.Dancing)
            {
                sheep.Dancing = true;
                if (danceRipples < 8 && !sheep.Follows && disco.Gathering)
                {
                    GiftRipple(sheep.Agent.transform.position, Color.HSVToRGB(Mathf.Repeat(danceRipples*.38f,1),.85f,1));
                    danceRipples++;
                }
                if (disco.Gathering && !sheep.Follows && dancePlaces < 24 &&
                    (sheep.Agent.transform.position - disco.transform.position).sqrMagnitude < 225)
                {
                    int row = dancePlaces / 2;
                    int side = dancePlaces % 2 == 0 ? -1 : 1;
                    var place = disco.transform.TransformPoint(side * (2.6f + row % 3), 0, -3.3f - row / 3 * 1.4f);
                    var filter = new NavMeshQueryFilter { agentTypeID = sheep.Agent.agentTypeID, areaMask = sheep.Agent.areaMask };
                    if (NavMesh.SamplePosition(place, out var hit, .85f, filter) && sheep.Agent.SetDestination(hit.position))
                    {
                        sheep.Approaching = true;
                        dancePlaces++;
                    }
                }
                if (sheep.Model is SkinnedMeshRenderer skin)
                {
                    foreach (var bone in skin.bones)
                    {
                        if (!bone) continue;
                        if (bone.name == "Front_L") sheep.LeftHoof = bone;
                        if (bone.name == "Front_R") sheep.RightHoof = bone;
                    }
                    if (sheep.LeftHoof) sheep.LeftRest = sheep.LeftHoof.localRotation;
                    if (sheep.RightHoof) sheep.RightRest = sheep.RightHoof.localRotation;
                    if (!sheep.Follows && sheep.LeftHoof && sheep.RightHoof)
                        disco.DressGuest(sheep.Visual, sheep.LeftHoof, sheep.RightHoof);
                }
            }
            if (sheep.Approaching && disco.Gathering && !sheep.Follows)
            {
                sheep.Agent.isStopped = false;
                AnimateSheep(sheep, false, player.FootPosition);
                sheep.PreviousPosition = sheep.Agent.transform.position;
                return;
            }
            sheep.Agent.isStopped = true;
            if (sheep.Animator) sheep.Animator.speed = 0;
            float sway = disco.Sway;
            float lift = disco.Lift;
            Vector3 facing = Vector3.ProjectOnPlane(view.transform.position - sheep.Agent.transform.position, Vector3.up);
            if (facing.sqrMagnitude < .001f) facing = Vector3.back;
            sheep.Visual.rotation = Quaternion.LookRotation(facing) * Quaternion.Euler(-52 * lift, 12 * sway, 19 * sway);
            sheep.Visual.localPosition = Vector3.up * (lift * .19f + disco.Hop * .25f) * sheep.Size;
            if (sheep.LeftHoof) sheep.LeftHoof.localRotation = Quaternion.Euler(0, 0, 48 * sway) * sheep.LeftRest;
            if (sheep.RightHoof) sheep.RightHoof.localRotation = Quaternion.Euler(0, 0, -48 * sway) * sheep.RightRest;
            sheep.PreviousPosition = sheep.Agent.transform.position;
        }

        private void ReleaseConcertCamera()
        {
            if (concertTerrain) concertTerrain.drawTreesAndFoliage = true;
            concertTerrain = null;
            foreach (var mesh in concertTrees)
                if (mesh) mesh.forceRenderingOff = false;
            concertTrees.Clear();
            if (discoHud) discoHud.PositionDiscoReceipt(default);
            if (!orbit || orbit.StageBlend <= 0) return;
            orbit.DistanceOverride = Mathf.Max(previousDistance, cameraBaseDistance + radius * flockZoom);
            orbit.StageBlend = 0;
            orbit.SnapToTarget();
            if (view) view.fieldOfView = BaseFov;
        }

        private void RefreshDiscoFlock()
        {
            // Include sheep temporarily outside the dance update, e.g. during a jump.
            foreach (var sheep in flock)
            {
                if (!sheep.Agent) continue;
                bool friendly = sheep.Follows && Round.Side == Polarity.Catch;
                SetFollowerOutfit(sheep, friendly);
                ApplySheepAppearance(sheep, friendly, !disco && Round.Side == Polarity.Chase);
                if (sheep.NameTag && sheep.Model) ApplyViewerTint(sheep, ComboTier(sheep.NamedCount));
            }
        }

        internal void StopDisco()
        {
            if (dancer && dancer.Dancing) dancer.ToggleDance();
            dancer = null;
            ReleaseConcertCamera();
            discoHud = null;
            if (!disco) return;
            LiveMetrics.Current?.Done(ToyGiftQueue.WakeSlot, interrupted: true);
            disco.Restore();
            Destroy(disco.gameObject);
            disco = null;
            if (Round.Side == Polarity.Chase) RefreshDiscoFlock();
            if (roomMusic) roomMusic.mute = roomWasMuted;
            foreach (var sheep in flock)
            {
                if (!sheep.Dancing || !sheep.Agent) continue;
                sheep.Dancing = false;
                sheep.Approaching = false;
                if (sheep.LeftHoof) sheep.LeftHoof.localRotation = sheep.LeftRest;
                if (sheep.RightHoof) sheep.RightHoof.localRotation = sheep.RightRest;
                if (sheep.Animator) sheep.Animator.speed = 0f;
                sheep.Visual.localPosition = Vector3.zero;
                sheep.Visual.localRotation = Quaternion.identity;
                sheep.NextPathUpdate = 0;
                if (sheep.Agent.isOnNavMesh && sheep.JumpDuration <= 0 && !sheep.MagnetPull && sheep.Trap == null)
                    sheep.Agent.isStopped = Round.Status != RoundStatus.Playing;
            }
        }
    }
}
