using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Adventure.Player;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private DiscoStage disco;
        private ShepherdAnimator dancer;
        internal bool DiscoPlaying => disco;
        private float previousDistance;
        private int dancePlaces, danceRipples;

        private void OnDisable()
        {
            LeaveToyStation();
            ClearFlockCompanions();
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
        private Texture2D discoPortrait;
        private string discoSender;

        private System.Collections.IEnumerator LoadDiscoPortrait(DiscoStage stage, string url)
        {
            using var request = UnityWebRequestTexture.GetTexture(url);
            request.timeout = 8;
            yield return request.SendWebRequest();
            if (stage && stage == disco && request.result == UnityWebRequest.Result.Success)
                discoPortrait = DownloadHandlerTexture.GetContent(request);
        }

        public void WakeOwner(string sender = null, string avatar = null)
        {
            if (disco || Round.Status != RoundStatus.Playing) return;
            if (!view) view = Camera.main;
            if (!view) return;
            ResetKing();
            var forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            var origin = player.FootPosition;
            float distance = 9f;
            if (Physics.Raycast(origin + Vector3.up * 1.5f, forward, out var wall, distance + 1,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(3, wall.distance - 1);
            var stage = new GameObject("Wake Owner 67");
            stage.transform.SetPositionAndRotation(origin + forward * distance, Quaternion.LookRotation(forward));
            stage.transform.localScale = Vector3.one * Mathf.Clamp(distance / 9, .55f, 1);
            disco = stage.AddComponent<DiscoStage>();
            dancePlaces = danceRipples = 0;
            if (orbit) previousDistance = orbit.DistanceOverride;
            if (roomMusic)
            {
                roomWasMuted = roomMusic.mute;
                roomMusic.mute = true;
            }
            disco.Begin();
            discoSender = SheepHud.AudienceName(sender);
            if (System.Uri.TryCreate(avatar, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                disco.StartCoroutine(LoadDiscoPortrait(disco, avatar));
            dancer = player.GetComponentInChildren<ShepherdAnimator>();
            GiftRipple(origin, new Color(1,.2f,.78f));
        }

        private void PauseDisco(bool paused)
        {
            if (disco) disco.SetPaused(paused);
        }

        private void TickDisco()
        {
            if (!disco) return;
            PauseDisco(false);
            if (!disco.Advance()) StopDisco();
            else if (orbit && !usingClaw)
            {
                // Fit the highest hop without zooming in and out on every beat.
                var feet = player.FootPosition;
                var stage = disco.transform;
                var direction = Vector3.ProjectOnPlane(stage.position - feet, Vector3.up);
                float scale = stage.localScale.x;
                float top = stage.position.y + 21.5f * scale;
                float bottom = Mathf.Min(feet.y, stage.position.y);
                float center = Mathf.Lerp(bottom, Mathf.Max(top, feet.y + 2f), .54f);
                float tan = Mathf.Tan(BaseFov * .5f * Mathf.Deg2Rad);
                // Leave 24% above the headphones for the meter and badge, 21% below for score.
                float depth = Mathf.Max(0, direction.magnitude - 2f * scale);
                float distance = Mathf.Max((center - bottom) / (.58f * tan),
                    (top - center) / (.52f * tan) - depth);
                distance = Mathf.Max(distance, 14f * scale / (.9f * tan * view.aspect) - depth);
                orbit.StageCenter = new Vector3(feet.x, center, feet.z);
                orbit.StageAim = Quaternion.LookRotation(direction.sqrMagnitude > .25f ? direction : stage.forward);
                orbit.StageBlend = disco.Framing;
                orbit.DistanceOverride = Mathf.Lerp(previousDistance, distance, disco.Framing);
            }
            if (!disco || !dancer || usingClaw || !player.enabled) return;
            if (Keyboard.current?.eKey.wasPressedThisFrame == true) dancer.ToggleDance();
            dancer.DanceSway = disco.Sway;
        }

        private void DrawDanceHint()
        {
            if (!disco || !view || Time.timeScale <= 0 || Round.Status != RoundStatus.Playing ||
                Event.current.type != EventType.Repaint) return;
            float h = Mathf.Min(Screen.width / 6f, Mathf.Clamp(Screen.height * .055f, 34, 62));
            var ink = new Color32(66, 44, 58, 255);
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, richText = false, wordWrap = false,
                clipping = TextClipping.Clip, fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(h * .43f), normal = { textColor = ink }
            };
            if (disco.LeaderVisible)
            {
                var head = view.WorldToScreenPoint(disco.HeadAnchor);
                if (head.z > view.nearClipPlane && head.x >= 0 && head.x <= Screen.width && head.y > 0)
                {
                    float width = Mathf.Clamp(style.CalcSize(new GUIContent(discoSender)).x + 1.4f*h, 2*h, 6*h);
                    var tag = new Rect(Mathf.Clamp(head.x - width/2, 0, Screen.width - width),
                        Mathf.Max(Screen.height * .175f, Screen.height - head.y - h), width, h);
                    GUI.DrawTexture(tag, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, ink, 0, h/2);
                    if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
                    var face = discoPortrait ? discoPortrait : defaultViewerPortrait;
                    if (face) GUI.DrawTexture(new Rect(tag.x+.08f*h, tag.y+.08f*h, .84f*h, .84f*h),
                        face, ScaleMode.ScaleAndCrop, true, 0, Color.white, 0, .42f*h);
                    style.normal.textColor = Color.white;
                    GUI.Label(new Rect(tag.x+h, tag.y, width-1.25f*h, h), discoSender, style);
                }
            }
            if (!dancer || !player.enabled || usingClaw) return;
            if (!danceBubble) danceBubble = CreateSpeechBubble(490);
            var box = new Rect(Mathf.Min(Screen.width*.58f, Screen.width-5*h), Screen.height*.69f, 4.8f*h, h);
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, h*132/102), danceBubble);
            GUI.DrawTexture(new Rect(box.x+.22f*h, box.y+.16f*h, .72f*h, .68f*h),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1,.8f,.2f), 0, .14f*h);
            style.normal.textColor = ink;
            GUI.Label(new Rect(box.x+.22f*h, box.y, .72f*h, h), "E", style);
            GUI.Label(new Rect(box.x+h, box.y, box.width-1.16f*h, h),
                dancer.Dancing ? "Stop dancing" : "Join the dance", style);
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
                }
            }
            if (sheep.Approaching && disco.Gathering && !sheep.Follows)
            {
                sheep.Agent.isStopped = false;
                AnimateSheep(sheep, false, false, false, SheepWalkSpeed, player.FootPosition);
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

        internal void StopDisco()
        {
            if (dancer && dancer.Dancing) dancer.ToggleDance();
            dancer = null;
            if (discoPortrait) Destroy(discoPortrait);
            discoPortrait = null;
            discoSender = null;
            if (!disco) return;
            disco.Restore();
            Destroy(disco.gameObject);
            disco = null;
            if (orbit)
            {
                orbit.DistanceOverride = previousDistance;
                orbit.StageBlend = 0;
            }
            if (roomMusic) roomMusic.mute = roomWasMuted;
            foreach (var sheep in flock)
            {
                if (!sheep.Dancing || !sheep.Agent) continue;
                sheep.Dancing = false;
                sheep.Approaching = false;
                if (sheep.LeftHoof) sheep.LeftHoof.localRotation = sheep.LeftRest;
                if (sheep.RightHoof) sheep.RightHoof.localRotation = sheep.RightRest;
                if (sheep.Animator) sheep.Animator.speed = 1;
                sheep.Visual.localPosition = Vector3.zero;
                sheep.Visual.localRotation = Quaternion.identity;
                sheep.NextPathUpdate = 0;
                if (sheep.Agent.isOnNavMesh && sheep.JumpDuration <= 0 && !sheep.MagnetPull && sheep.Trap == null)
                    sheep.Agent.isStopped = Round.Status != RoundStatus.Playing;
            }
        }
    }
}
