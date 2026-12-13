using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        [SerializeField, Range(100,150)] private int chasePercent = 110;
        [SerializeField, Min(0)] private float driftDelay = 30f;
        [SerializeField, Min(0)] private float driftPerSecond = 6f;
        public int LastDamage { get; private set; }
        private int seenPurifications;
        private Sheep king;
        private enum Ram { Follow, Windup, Dash, Stunned }
        private Ram phase;
        private float cooldown, remaining;
        private Vector3 aim;
        private LineRenderer lane;
        private Material warningInk, emberInk;
        private const float WindupSeconds = 1.2f;
        private Material rageInk, kingInk;
        public string KingAction => king == null ? "" : phase == Ram.Windup ? "DODGE!" :
            phase == Ram.Stunned ? "STUNNED" : phase == Ram.Dash ? "CHARGE!" : "RAM KING";

        private void ResetKing()
        {
            if (king != null && king.Agent)
            {
                if (king.Agent.isOnNavMesh && king.JumpDuration<=0) king.Agent.isStopped = false;
                king.Agent.updateRotation = true;
                king.Agent.speed = Round.Enraged ? SheepSpeed*1.1f : SheepSpeed;
                king.NextPathUpdate = 0;
                king.Visual.localRotation = Quaternion.identity;
                if (lane) Destroy(lane.gameObject);
            }
            lane = null;
            king = null;
            phase = Ram.Follow;
        }

        private void FinishDash(bool hit)
        {
            phase = hit ? Ram.Follow : Ram.Stunned;
            remaining = hit ? 0 : 2;
            lane.enabled = false;
            king.Agent.isStopped = !hit;
            king.Agent.updateRotation = hit;
            king.NextPathUpdate = 0;
        }

        private void UpdateKing(Vector3 feet)
        {
            if (!Round.King) { if (king != null) ResetKing(); return; }
            EnsureInk();
            if (king == null)
            {
                float best = float.PositiveInfinity;
                foreach (var s in flock)
                {
                    if (s.NameTag || s.Trap != null) continue;
                    if (s.JumpDuration <= 0 && (!s.Agent.isOnNavMesh || s.Agent.isOnOffMeshLink)) continue;
                    float d = (s.Agent.transform.position - feet).sqrMagnitude;
                    if (d < best) { king = s; best = d; }
                }
                if (king == null) return;
                cooldown = 2;
                lane = new GameObject("Ram warning").AddComponent<LineRenderer>();
                lane.transform.SetParent(transform,false);
                lane.sharedMaterial = warningInk;
                lane.alignment = LineAlignment.TransformZ;
                lane.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                lane.positionCount = 2;
                lane.widthMultiplier = 2 * (playerCapsule.bounds.extents.x + sheepPrefab.radius * 3 + contactPadding);
                lane.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lane.enabled = false;
            }
            var a = king.Agent;
            cooldown -= Time.deltaTime;
            remaining -= Time.deltaTime;
            if (!a.isOnNavMesh || a.isOnOffMeshLink || king.JumpDuration > 0) return;
            Vector3 pos = a.transform.position;
            feet = CloneLure(pos, feet);
            Vector3 delta = Vector3.ProjectOnPlane(feet-pos, Vector3.up);
            if (phase == Ram.Follow && cooldown <= 0 && delta.sqrMagnitude < 144 &&
                Mathf.Abs(feet.y-pos.y)<1.6f && !a.Raycast(feet,out _))
            {
                phase = Ram.Windup;
                remaining = WindupSeconds;
                cooldown = Random.Range(6f,8f);
                aim = delta.sqrMagnitude < .001f ? a.transform.forward : delta.normalized;
                a.ResetPath();
                a.isStopped = true;
                a.updateRotation = false;
                a.transform.forward = aim;
                Vector3 end = pos + aim*12;
                if (a.Raycast(end,out var wall)) end = wall.position;
                lane.SetPosition(0,pos+Vector3.up*.06f);
                lane.SetPosition(1,end+Vector3.up*.06f);
                warningInk.SetFloat("_Length", Vector3.Distance(pos,end));
                lane.enabled = true;
            }
            if (phase == Ram.Windup)
                warningInk.SetFloat("_Charge", Mathf.Clamp01(1 - remaining / WindupSeconds));
            if (phase == Ram.Windup && remaining <= 0)
            {
                phase = Ram.Dash;
                remaining = .65f;
                lane.enabled = false;
            }
            if (phase == Ram.Dash)
            {
                // Allow the final movement segment to register contact before declaring a miss.
                if (remaining <= 0) { FinishDash(false); return; }
                Vector3 step = aim * (18 * Mathf.Min(Time.deltaTime,remaining));
                if (a.Raycast(pos+step,out var edge)) { step = edge.position-pos; remaining=0; }
                a.Move(step);
            }
            else if (phase == Ram.Stunned && remaining <= 0) FinishDash(true);
        }

        private void EnsureInk()
        {
            if (rageInk) return;
            var vfx = Resources.Load<Shader>("ToyDash/RamRush");
            warningInk = new Material(vfx);
            emberInk = new Material(vfx);
            emberInk.EnableKeyword("EMBER_TRAIL");
            var shader = Shader.Find("Sprites/Default") ?? redEye.shader;
            rageInk = new Material(shader) { color = new Color(2,.025f,.04f) };
            kingInk = new Material(shader) { color = new Color(1.3f,.06f,.65f) };
        }

        private static Transform Mark(Transform parent, PrimitiveType kind, Vector3 at, Vector3 scale, Material ink)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.GetComponent<Collider>().enabled = false;
            go.GetComponent<Renderer>().sharedMaterial = ink;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            return go.transform;
        }

        private void UpdateRageLook(Sheep s)
        {
            // Gifts and recovery can also move a sheep discontinuously.
            Vector3 origin = s.Agent.transform.position;
            if (s.Trail && s.Trail.emitting && (origin - s.TrailOrigin).sqrMagnitude > 9f)
                s.Trail.Clear();
            s.TrailOrigin = origin;
            bool royal = s == king;
            float size = royal ? 3 : Round.Enraged ? 1.2f : 1;
            bool rage = size > 1f;
            size *= NamedSheepScale(s);
            if (size == s.Size) return;
            s.Size = size;
            EnsureInk();
            if (!s.Trail)
            {
                var tail = new GameObject("Rage trail");
                tail.transform.SetParent(s.Visual,false);
                tail.transform.localPosition = new Vector3(0,.19f,-.16f);
                s.Trail = tail.AddComponent<TrailRenderer>();
                s.Trail.sharedMaterial = emberInk;
                s.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.Trail.minVertexDistance = .055f;
                s.Trail.widthCurve = AnimationCurve.EaseInOut(0,1,1,0);
                s.Mask = new GameObject("Rage eyes").transform;
                s.Mask.SetParent(s.Visual,false);
                foreach (int sign in new[]{-1,1})
                    Mark(s.Mask,PrimitiveType.Sphere,new Vector3(sign*.078f,.31f,.208f),new Vector3(.032f,.037f,.025f),rageInk);
            }
            Material ink = royal ? kingInk : rageInk;
            s.Mask.gameObject.SetActive(rage);
            foreach (var eye in s.Mask.GetComponentsInChildren<Renderer>(true)) eye.sharedMaterial = ink;
            s.Trail.Clear();
            s.Trail.emitting = rage;
            s.Trail.enabled = rage;
            s.Trail.time = royal ? .26f : .16f;
            s.Trail.widthMultiplier = royal ? .87f : .26f;
            s.Trail.startColor = royal ? new Color(1,.86f,.38f) : new Color(1,.48f,.16f,.8f);
            s.Trail.endColor = new Color(1,.035f,.08f,0);
        }
    }
}
