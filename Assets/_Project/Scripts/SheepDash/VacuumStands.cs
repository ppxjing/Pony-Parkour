using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    // Render the outer rows from one frozen pose, without individual animators or agents.
    internal sealed class VacuumStands : MonoBehaviour
    {
        readonly Matrix4x4[] batch = new Matrix4x4[500];
        Matrix4x4 pose;
        Material wool;
        Mesh mesh;
        bool baked;
        Camera lens;
        float unit, radius, age, sinceHit;
        float celebration, launchAt;

        internal void Build(Camera camera, Transform seat, Renderer source, float size, float ring)
        {
            lens = camera;
            radius = ring/size;
            unit = size;
            if (source is SkinnedMeshRenderer skin)
            {
                mesh = new Mesh { name = "Sheep crowd pose" };
                skin.BakeMesh(mesh,false);
                baked = true;
            }
            else mesh = source.GetComponent<MeshFilter>().sharedMesh;
            pose = seat.worldToLocalMatrix*source.localToWorldMatrix;
            // Imported skin and baked mesh can use different model units.
            if (baked) mesh.RecalculateBounds();
            var box = mesh.bounds;
            var local = new Bounds(pose.MultiplyPoint3x4(box.center),Vector3.zero);
            for (int corner=0;corner<8;corner++)
            {
                var offset = Vector3.Scale(box.extents,new Vector3((corner&1)==0?-1:1,
                    (corner&2)==0?-1:1,(corner&4)==0?-1:1));
                local.Encapsulate(pose.MultiplyPoint3x4(box.center+offset));
            }
            var foot = new Vector3(local.center.x,local.min.y,local.center.z);
            pose = Matrix4x4.Scale(Vector3.one*(.86f/Mathf.Max(.001f,local.size.y)))
                 * Matrix4x4.Translate(-foot)*pose;
            wool = new Material(source.sharedMaterial) { enableInstancing = true };
            wool.color *= new Color(.65f,.64f,.73f);
        }

        internal void SetBeat(float elapsed, float hit, float ending, float launch)
        {
            age = elapsed;
            sinceHit = hit;
            celebration = ending;
            launchAt = launch;
        }

        // A stable sequence per seat, independent of frame rate and gameplay RNG.
        static float Sample(ref uint seed)
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (seed & 65535u)/65536f;
        }

        internal static void Celebrate(int seat, int row, float time, float launch,
            ref float height, ref float pitch, ref float roll, out float squash)
        {
            squash = 0;
            if (time < 0) return;
            uint seed = unchecked((uint)(seat+row*512+1)*2654435769u);
            float t = time-.015f*row-.23f*Sample(ref seed);
            if (t < 0) return;
            float mix = Mathf.Clamp01(t/.13f);
            float energy = .72f+.48f*Sample(ref seed);
            // A jump already in progress keeps its trajectory when the knockout starts.
            while (true)
            {
                float start = time-t;
                float boost = start>=launch-.16f ? 1.32f : 1;
                float peak = energy*boost*(.55f+.56f*Sample(ref seed));
                float flight = .49f*Mathf.Sqrt(peak);
                float rest = .075f+.13f*Sample(ref seed);
                if (t > flight+rest)
                {
                    t -= flight+rest;
                    continue;
                }
                float u = Mathf.Clamp01(t/flight);
                float arc = 4*u*(1-u);
                float land = Mathf.Clamp01((t-flight)/rest);
                squash = .19f*4*land*(1-land);
                height = Mathf.Lerp(height,peak*arc,mix);
                pitch = Mathf.Lerp(pitch,arc*(-29+33*Sample(ref seed))+squash*40,mix);
                roll = Mathf.Lerp(roll,arc*(Sample(ref seed)*54-27),mix);
                return;
            }
        }

        void LateUpdate()
        {
            if (!mesh || !lens || age <= .15f) return;
            var draw = new RenderParams(wool) { camera = lens, shadowCastingMode = ShadowCastingMode.Off,
                lightProbeUsage = LightProbeUsage.Off };
            var root = transform.localToWorldMatrix*Matrix4x4.Scale(Vector3.one*unit);
            // Cull in clip space instead of calling Camera.WorldToViewportPoint for every seat.
            var clip = lens.projectionMatrix*lens.worldToCameraMatrix*root;
            int count = 0;
            for (int row=1;row<=18;row++)
            {
                float r = radius+1.18f+row*.91f;
                int seats = Mathf.RoundToInt(2*Mathf.PI*r/.87f);
                float entry = Mathf.SmoothStep(0,1,(age-.15f-row*.013f)/.38f);
                if (entry <= 0) continue;
                for (int i=0;i<seats;i++)
                {
                    float angle = (i+row*.47f)*2*Mathf.PI/seats;
                    float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
                    // The far stands rise above the toys. The foreground stays low.
                    float lift = Mathf.Max(0,z)*row*.36f;
                    Vector3 p = new Vector3(x*r,lift,z*r);
                    var point = clip*new Vector4(p.x,p.y,p.z,1);
                    if (point.w<=0 || Mathf.Abs(point.x)>1.22f*point.w ||
                        point.y< -1.64f*point.w || point.y>1.16f*point.w) continue;
                    float phase = i*1.71f+row*2.19f;
                    float beat = age*9+phase;
                    float wave = Mathf.Clamp01((sinceHit-row*.032f-.05f*Mathf.Sin(phase))/.48f);
                    float hop = Mathf.Max(0,Mathf.Sin(beat))*.11f+1.55f*wave*(1-wave);
                    float pitch = -12*wave*(1-wave), roll = 8*Mathf.Sin(beat);
                    Celebrate(i,row,celebration,launchAt,ref hop,ref pitch,ref roll,out float squash);
                    p.y += hop;
                    var rotation = Quaternion.Euler(pitch,angle*Mathf.Rad2Deg+180+7*Mathf.Sin(phase),roll);
                    float scale = entry*(1.04f+.09f*Mathf.Sin(phase*2));
                    batch[count++] = root*Matrix4x4.TRS(p,rotation,new Vector3(1+squash*.5f,1-squash,1+squash*.5f)*scale)*pose;
                    if (count == batch.Length)
                    {
                        Graphics.RenderMeshInstanced(draw,mesh,0,batch,count);
                        count = 0;
                    }
                }
            }
            if (count>0) Graphics.RenderMeshInstanced(draw,mesh,0,batch,count);
        }

        void OnDestroy()
        {
            if (baked) Destroy(mesh);
            if (wool) Destroy(wool);
        }
    }
}
