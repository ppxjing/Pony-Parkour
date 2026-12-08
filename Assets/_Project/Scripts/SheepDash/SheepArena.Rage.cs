using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        [SerializeField, Range(100,150)] private int chasePercent = 110;
        public int LastDamage { get; private set; }
        private int seenPurifications;
        private Sheep king;
        private enum Ram { Follow, Windup, Dash, Stunned }
        private Ram phase;
        private float cooldown, remaining;
        private Vector3 aim;
        private LineRenderer lane;
        private Material rageInk, kingInk, hornInk;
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
                if (horns) Destroy(horns.gameObject);
                if (lane) Destroy(lane.gameObject);
            }
            horns = null;
            lane = null;
            king = null;
            phase = Ram.Follow;
        }

        private Transform horns;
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
                    if (s.NameTag) continue;
                    if (s.JumpDuration <= 0 && (!s.Agent.isOnNavMesh || s.Agent.isOnOffMeshLink)) continue;
                    float d = (s.Agent.transform.position - feet).sqrMagnitude;
                    if (d < best) { king = s; best = d; }
                }
                if (king == null) return;
                cooldown = 2;
                lane = new GameObject("Ram warning").AddComponent<LineRenderer>();
                lane.transform.SetParent(transform,false);
                lane.sharedMaterial = kingInk;
                lane.positionCount = 5;
                lane.startWidth = .35f;
                lane.endWidth = .08f;
                lane.enabled = false;
            }
            var a = king.Agent;
            cooldown -= Time.deltaTime;
            remaining -= Time.deltaTime;
            if (!a.isOnNavMesh || a.isOnOffMeshLink || king.JumpDuration > 0) return;
            Vector3 pos = a.transform.position;
            Vector3 delta = Vector3.ProjectOnPlane(feet-pos, Vector3.up);
            if (phase == Ram.Follow && cooldown <= 0 && delta.sqrMagnitude < 144 &&
                Mathf.Abs(feet.y-pos.y)<1.6f && !a.Raycast(feet,out _))
            {
                phase = Ram.Windup;
                remaining = 1.2f;
                cooldown = Random.Range(6f,8f);
                aim = delta.sqrMagnitude < .001f ? a.transform.forward : delta.normalized;
                a.ResetPath();
                a.isStopped = true;
                a.updateRotation = false;
                a.transform.forward = aim;
                Vector3 end = pos + aim*12;
                if (a.Raycast(end,out var wall)) end = wall.position;
                lane.SetPosition(0,pos+Vector3.up*.11f);
                Vector3 tip=end+Vector3.up*.11f;
                Vector3 across=Vector3.Cross(Vector3.up,aim)*.45f;
                lane.SetPosition(1,tip);
                lane.SetPosition(2,tip-aim*.9f+across);
                lane.SetPosition(3,tip);
                lane.SetPosition(4,tip-aim*.9f-across);
                lane.enabled = true;
            }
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
            var shader = Shader.Find("Sprites/Default") ?? redEye.shader;
            rageInk = new Material(shader) { color = new Color(2,.025f,.04f) };
            kingInk = new Material(shader) { color = new Color(1.3f,.06f,.65f) };
            hornInk = new Material(redEye.shader) { color = new Color(1,.72f,.32f) };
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
                tail.transform.localPosition = Vector3.up*.2f;
                s.Trail = tail.AddComponent<TrailRenderer>();
                s.Trail.time = .22f;
                s.Trail.minVertexDistance = .09f;
                s.Trail.endWidth = 0;
                s.Mask = new GameObject("Rage eyes").transform;
                s.Mask.SetParent(s.Visual,false);
                foreach (int sign in new[]{-1,1})
                    Mark(s.Mask,PrimitiveType.Sphere,new Vector3(sign*.078f,.31f,.208f),new Vector3(.032f,.037f,.025f),rageInk);
            }
            Material ink = royal ? kingInk : rageInk;
            s.Mask.gameObject.SetActive(rage);
            foreach (var eye in s.Mask.GetComponentsInChildren<Renderer>(true)) eye.sharedMaterial = ink;
            s.Trail.Clear();
            s.Trail.enabled = rage;
            s.Trail.startWidth = royal ? .2f : .065f;
            s.Trail.sharedMaterial = ink;
            if (!royal) return;
            horns = new GameObject("Ram crown").transform;
            horns.SetParent(s.Visual,false);
            if (!hornMesh) hornMesh = BuildHorns();
            horns.gameObject.AddComponent<MeshFilter>().sharedMesh = hornMesh;
            horns.gameObject.AddComponent<MeshRenderer>().sharedMaterial = hornInk;
        }

        private Mesh hornMesh;

        // Sweep both horns into one reusable mesh. Shallow ridges follow the taper.
        private static Mesh BuildHorns()
        {
            const int rings = 64, sides = 16;
            var vertices = new Vector3[2*(rings+1)*sides];
            var indices = new int[2*rings*sides*6];
            int cursor=0;
            for (int half=0;half<2;half++)
            {
                float sign=half==0 ? -1 : 1;
                for (int i=0;i<=rings;i++)
                {
                    float t=i/(float)rings;
                    float angle=4.9f*t-.35f;
                    float radius=.14f-.078f*t;
                    Vector3 radial=new Vector3(0,Mathf.Sin(angle),Mathf.Cos(angle));
                    Vector3 center=new Vector3(sign*(.108f+.16f*Mathf.Sqrt(t)),.39f,.035f)+radius*radial;
                    float width=.062f*Mathf.Pow(1-t,.73f)*(1+.04f*Mathf.Cos(50*t));
                    int row=(half*(rings+1)+i)*sides;
                    for (int j=0;j<sides;j++)
                    {
                        float a=j*2*Mathf.PI/sides;
                        int v=row+j, next=row+(j+1)%sides;
                        vertices[v]=center+width*(Vector3.right*Mathf.Cos(a)+radial*Mathf.Sin(a));
                        if(i==rings) continue;
                        indices[cursor++]=v; indices[cursor++]=v+sides; indices[cursor++]=next;
                        indices[cursor++]=next; indices[cursor++]=v+sides; indices[cursor++]=next+sides;
                    }
                }
            }
            var mesh=new Mesh { name="Ram horns", vertices=vertices, triangles=indices };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
