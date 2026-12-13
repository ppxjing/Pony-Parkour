using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private DiscoStage disco;
        internal bool DiscoPlaying => disco;
        private float previousDistance;
        private int dancePlaces, danceRipples;

        private void OnDisable()
        {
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

        public void WakeOwner()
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
                orbit.DistanceOverride = Mathf.Lerp(previousDistance, 4.6f, disco.Framing);
                orbit.StageLift = 1.25f * disco.Framing;
            }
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
            if (!disco) return;
            disco.Restore();
            Destroy(disco.gameObject);
            disco = null;
            if (orbit)
            {
                orbit.DistanceOverride = previousDistance;
                orbit.StageLift = 0;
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
