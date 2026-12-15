using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        internal bool RocketViewActive => orbit && orbit.RocketView;
        private readonly List<Renderer> hiddenShepherd = new();
        private float originalNear;
        private readonly RaycastHit[] sightHits = new RaycastHit[64];
        private readonly List<NetCatch> netCatches = new();
        private Mesh catchBowl;
        private Material netThreads;
        internal float NetGlow { get; private set; }

        private void BeginRocketView(Vector3 feet)
        {
            if (!orbit.RocketView)
            {
                originalNear = view.nearClipPlane;
                view.nearClipPlane = .035f;
                orbit.RocketView = true;
                foreach (var renderer in player.RocketVisuals.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.forceRenderingOff) continue;
                    renderer.forceRenderingOff = true;
                    hiddenShepherd.Add(renderer);
                }
            }
            view.transform.position = feet + Vector3.up * (playerCapsule.bounds.size.y * .9f);
            // The gift can take over while the shepherdess is still standing inside the station.
            if (toyModel)
            {
                var offset = view.transform.position - (toyBase.position + Vector3.up * .63f);
                bool visible = !toySeated && offset.sqrMagnitude > 1.15f * 1.15f;
                if (toyModel.gameObject.activeSelf != visible) toyModel.gameObject.SetActive(visible);
            }
        }

        private void EndRocketView()
        {
            RocketPunch = 0;
            if (player)
            {
                player.RocketEquipped = false;
                player.RocketKick = 0;
            }
            foreach (var renderer in hiddenShepherd)
                if (renderer) renderer.forceRenderingOff = false;
            hiddenShepherd.Clear();
            if (!RocketViewActive) return;
            orbit.RocketView = false;
            if (toyModel) toyModel.gameObject.SetActive(true);
            view.nearClipPlane = originalNear;
            if (orbit.enabled) orbit.SnapToTarget();
        }

        private Vector3 RocketAim()
        {
            Ray ray = view.ViewportPointToRay(new Vector3(.5f,.5f,0));
            float distance = 32;
            int count = Physics.RaycastNonAlloc(ray,sightHits,distance,view.cullingMask,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i];
                if (hit.collider == playerCapsule || hit.transform.IsChildOf(player.transform)) continue;
                distance = Mathf.Min(distance,hit.distance);
            }
            // Animated sheep use navigation agents and may have no physics collider.
            foreach (var sheep in flock)
            {
                if (sheep.Follows || sheep.Trap != null || sheep == king) continue;
                Vector3 center = sheep.Visual.position + Vector3.up * (.34f*sheep.Size);
                float along = Vector3.Dot(center-ray.origin,ray.direction);
                if (along <= 0 || along >= distance) continue;
                if ((ray.GetPoint(along)-center).sqrMagnitude <= .19f*sheep.Size*sheep.Size)
                    distance = along;
            }
            return ray.GetPoint(distance);
        }

        private sealed class NetCatch
        {
            internal Transform Root, Bowl;
            internal Transform[] Stars, Knots;
            internal Vector3 Center;
            internal Vector3 Facing;
            internal Light Fill;
            internal LineRenderer Rim;
            internal TextMesh Outline;
            internal float Age;
            internal bool Chimed;
            internal readonly List<(Sheep sheep, Vector3 from)> Members = new();
            internal TextMesh Label;
        }

        private void CreateCatchBowl()
        {
            const int segments = 48, rings = 10;
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float r = (float)j/rings;
                for (int i = 0; i < segments; i++)
                {
                    float angle = 2*Mathf.PI*i/segments;
                    float x = r*Mathf.Cos(angle), z = r*Mathf.Sin(angle);
                    points.Add(new Vector3(x,r*r*(.86f+.14f*Mathf.Cos(4*angle)),z));
                    uv.Add(new Vector2(x,z));
                    if (j == 0) continue;
                    int a = j*segments+i, b = j*segments+(i+1)%segments;
                    faces.AddRange(new[] { a,b,a-segments,b,b-segments,a-segments });
                }
            }
            catchBowl = new Mesh { name = "Diamond net" };
            catchBowl.SetVertices(points);
            catchBowl.SetUVs(0,uv);
            catchBowl.SetTriangles(faces,0);
            netThreads = new Material(Resources.Load<Shader>("ToyDash/RocketNet"));
        }

        private void LaunchNet(NetCatch net, int hits)
        {
            if (!catchBowl) CreateCatchBowl();
            net.Root = GiftRoot("Rocket catch");
            net.Facing = ViewForward();
            Vector3 across = Vector3.Cross(Vector3.up,net.Facing);
            net.Members.Sort((a,b) => Vector3.Dot(a.from,across).CompareTo(Vector3.Dot(b.from,across)));
            net.Fill = new GameObject("Catch spotlight").AddComponent<Light>();
            net.Fill.transform.SetParent(net.Root,false);
            net.Fill.transform.localPosition = -net.Facing*1.65f + Vector3.up*1.25f;
            net.Fill.color = new Color(1,.87f,.61f);
            net.Fill.range = 4.5f;
            net.Bowl = new GameObject("Woven light",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            net.Bowl.SetParent(net.Root,false);
            net.Bowl.GetComponent<MeshFilter>().sharedMesh = catchBowl;
            net.Bowl.GetComponent<MeshRenderer>().sharedMaterial = netThreads;
            net.Rim = RocketLine(net.Root,48,true);
            net.Rim.sharedMaterial = rocketPaint[ArmorMesh.Amber];
            net.Rim.enabled = true;
            net.Knots = new Transform[4];
            for (int i = 0; i < net.Knots.Length; i++)
                net.Knots[i] = Mark(net.Root,PrimitiveType.Sphere,Vector3.zero,Vector3.one*.135f,rocketPaint[ArmorMesh.Amber]);
            net.Stars = new Transform[14];
            for (int i = 0; i < net.Stars.Length; i++)
            {
                var star = new GameObject("Spark");
                AddFlatStar(star);
                net.Stars[i] = star.transform;
                star.transform.SetParent(net.Root,false);
            }
            net.Label = new GameObject("Catch combo").AddComponent<TextMesh>();
            net.Label.transform.SetParent(net.Root,false);
            net.Label.anchor = TextAnchor.MiddleCenter;
            net.Label.fontSize = 80;
            net.Label.fontStyle = FontStyle.Bold;
            net.Label.characterSize = .092f;
            net.Label.color = new Color(1,.78f,.11f);
            net.Label.text = "+" + hits;
            net.Outline = Instantiate(net.Label,net.Root);
            net.Outline.color = new Color(.22f,.075f,.01f);
            netCatches.Add(net);
        }

        private void UpdateRocketCatches()
        {
            NetGlow = 0;
            for (int index = netCatches.Count-1; index >= 0; index--)
            {
                var net = netCatches[index];
                net.Age += Time.deltaTime;
                float t = Mathf.Clamp01(net.Age/.97f);
                if (!net.Chimed && t >= .4f)
                {
                    net.Chimed = true;
                    feedbackAudio.PlayOneShot(feedbackAudio.Net,.32f);
                }
                float open = Mathf.SmoothStep(0,1,t/.19f);
                float pull = Mathf.SmoothStep(0,1,(t-.09f)/.34f);
                float release = Mathf.SmoothStep(0,1,(t-.68f)/.32f);
                float width = Mathf.Max(.01f,open*(RocketRadius-pull*.94f)*(1-release));
                float lift = (.04f+pull*.34f)*(1-release);
                NetGlow = Mathf.Max(NetGlow,open*(1-release));
                Vector3 right = Vector3.Cross(Vector3.up,net.Facing);
                net.Root.position = net.Center + Vector3.up*lift;
                net.Fill.intensity = open*(1-release)*4.6f;
                net.Bowl.rotation = Quaternion.LookRotation(net.Facing);
                net.Bowl.localScale = new Vector3(width,.04f+open*(.36f+.65f*pull)*(1-release),width*.81f);
                net.Rim.widthMultiplier = .036f*open*(1-release);
                for (int j = 0; j < net.Rim.positionCount; j++)
                {
                    float a = 2*Mathf.PI*j/net.Rim.positionCount;
                    float z = Mathf.Sin(a);
                    float y = (.86f+.14f*Mathf.Cos(4*a))*(.84f+.32f*z-.31f*z*z);
                    Vector3 knot = net.Bowl.TransformPoint(Mathf.Cos(a),y,z);
                    net.Rim.SetPosition(j,knot);
                    if (j%12 == 0)
                    {
                        net.Knots[j/12].position = knot;
                        net.Knots[j/12].localScale = Vector3.one*(.135f*open*(1-release));
                    }
                }
                int columns = Mathf.CeilToInt(Mathf.Sqrt(net.Members.Count*1.5f));
                for (int i = 0; i < net.Members.Count; i++)
                {
                    var (sheep,from) = net.Members[i];
                    if (!sheep.Visual || !sheep.Follows) continue;
                    // Assign seats column-first so the sheep never cross the whole net mid-flight.
                    int rows = (net.Members.Count+columns-1)/columns;
                    int shortColumns = columns*rows-net.Members.Count;
                    int fullCount = (columns-shortColumns)*rows;
                    int row = i < fullCount ? i%rows : (i-fullCount)%(rows-1);
                    int column = i < fullCount ? i/rows : columns-shortColumns+(i-fullCount)/(rows-1);
                    int inRow = Mathf.Min(columns,net.Members.Count-row*columns);
                    float spacing = Mathf.Min(.87f,2.75f/columns);
                    float x = (column-(inRow-1)*.5f)*spacing;
                    Vector3 seat = net.Root.position + right*x + net.Facing*(row*.6f-.34f)
                        + Vector3.up*(.14f+.13f*x*x+row*.45f);
                    Vector3 away = Vector3.ProjectOnPlane(from-net.Center,Vector3.up);
                    float delay = Mathf.Min(.077f,away.magnitude*.03f);
                    float flight = Mathf.Clamp01((t-delay)/.44f);
                    float arc = 4*flight*(1-flight);
                    Vector3 jump = Vector3.Lerp(from,seat,pull) + arc*(right*x*.68f + Vector3.up*(.96f+.27f*row+.12f*(i%2)));
                    sheep.Visual.position = Vector3.Lerp(jump,sheep.Visual.position,release);
                    sheep.Visual.localScale = Vector3.Lerp(sheep.Visual.localScale, Vector3.one * (1.48f*sheep.VisualSize), pull*(1-release));
                    sheep.Visual.rotation = Quaternion.Slerp(sheep.Visual.rotation,
                        Quaternion.LookRotation(-net.Facing)*Quaternion.Euler(0,x*12,-x*9),pull*(1-release));
                    sheep.Visual.rotation *= Quaternion.Euler(0,0,arc*(i%2==0 ? 28 : -28));
                }
                for (int i = 0; i < net.Stars.Length; i++)
                {
                    var star = net.Stars[i];
                    float angle = i*2.4f + t*.6f;
                    Vector3 radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    star.position = net.Center + radial*(1.2f+1.4f*t) + Vector3.up*(.25f+(1+i%4*.42f)*Mathf.Sin(t*Mathf.PI));
                    star.rotation = view.transform.rotation * Quaternion.Euler(0,0,angle*110);
                    star.localScale = Vector3.one * ((.12f+.075f*(i%3))*open*(1-release));
                }
                net.Label.transform.position = net.Center - right*2.04f + Vector3.up*(.82f+.47f*pull);
                net.Label.transform.rotation = view.transform.rotation;
                net.Label.transform.localScale = Vector3.one * (open*(1-release)*(.9f+.35f*Mathf.Sin(pull*Mathf.PI)));
                net.Outline.transform.SetPositionAndRotation(net.Label.transform.position+view.transform.forward*.036f-Vector3.up*.035f,net.Label.transform.rotation);
                net.Outline.transform.localScale = net.Label.transform.localScale*1.11f;
                if (t < 1) continue;
                Destroy(net.Root.gameObject);
                netCatches.RemoveAt(index);
            }
        }
    }
}
