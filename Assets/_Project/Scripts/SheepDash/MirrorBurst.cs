using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;

namespace ToyDash
{
    // Visuals only. The arena owns time, paths, hits and recall.
    [DefaultExecutionOrder(800)]
    public sealed class MirrorBurst : MonoBehaviour
    {
        public float Age;
        public Vector3 Feet;
        Camera cam;
        Transform[] echoes;
        bool featured;
        Vector3 origin, right, up, normal;
        Mesh mesh;
        Material lightMat, ghost;
        Light key;
        readonly List<Vector3> vertices = new List<Vector3>(6500);
        readonly List<Color32> colors = new List<Color32>(6500);
        readonly List<int> indices = new List<int>(6500);
        readonly Vector3[,] history = new Vector3[3,16];
        static readonly Color Ice = new Color(.52f,.95f,1);
        static readonly Color Blue = new Color(.035f,.35f,1);
        static readonly Color Violet = new Color(.35f,.13f,1);

        public void Setup(Camera camera, Transform[] actors, Vector3 start, bool first)
        {
            var echo = Resources.Load<Shader>("ToyDash/MirrorEcho");
            var glow = Resources.Load<Shader>("ToyDash/MirrorLight");
            if (!camera || !echo || !glow || !echo.isSupported || !glow.isSupported)
            { enabled = false; return; }
            cam = camera;
            echoes = actors;
            featured = first;
            Feet = origin = start;
            right = cam.transform.right;
            up = cam.transform.up;
            normal = cam.transform.forward;
            ghost = new Material(echo);
            foreach (var actor in actors)
            foreach (var r in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var slots = r.sharedMaterials;
                for (int i=0; i<slots.Length; ++i)
                {
                    if (!ghost.mainTexture && slots[i] && slots[i].HasProperty("_MainTex"))
                        ghost.mainTexture = slots[i].GetTexture("_MainTex");
                    slots[i] = ghost;
                }
                r.sharedMaterials = slots;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!featured) { enabled=false; return; }
            for (int i=0;i<3;i++)
                for (int j=0;j<16;j++) history[i,j]=start+Vector3.up*.85f;
            var holder = new GameObject("Prism trails");
            holder.transform.SetParent(transform,false);
            holder.transform.position = start;
            mesh = new Mesh {name="Mirror burst"};
            mesh.MarkDynamic();
            holder.AddComponent<MeshFilter>().sharedMesh=mesh;
            lightMat = new Material(glow);
            var renderer=holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=lightMat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            // World-space geometry is converted to the holder's space at submission.
            local=holder.transform;
            key=holder.AddComponent<Light>();
            key.type=LightType.Point;
            key.color=new Color(.56f,.79f,1);
            key.range=4;
            key.shadows=LightShadows.None;
            key.intensity=0;
        }
        Transform local;
        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (lightMat) Destroy(lightMat);
            if (ghost) Destroy(ghost);
        }
        void Triangle(Vector3 a,Vector3 b,Vector3 c,Color tint,float alpha)
        {
            int n=vertices.Count;
            vertices.Add(local.InverseTransformPoint(a));
            vertices.Add(local.InverseTransformPoint(b));
            vertices.Add(local.InverseTransformPoint(c));
            tint.a=Mathf.Clamp01(alpha);
            colors.Add(tint); colors.Add(tint); colors.Add(tint);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
        }
        void Beam(Vector3 a,Vector3 b,float w,Color tint,float alpha)
        {
            Vector3 d=Vector3.Cross(b-a,cam.transform.forward).normalized*w;
            Triangle(a-d,a+d,b+d,tint,alpha);
            Triangle(a-d,b+d,b-d,tint,alpha);
        }
        void Glow(Vector3 a,Vector3 b,float width,float alpha)
        {
            Beam(a,b,width*6,Blue,alpha*.075f);
            Beam(a,b,width*2,Blue,alpha*.45f);
            Beam(a,b,width,Ice,alpha);
        }
        void Ring(Vector3 center,Vector3 x,Vector3 y,float radius,float w,float alpha)
        {
            Vector3 prev=center+x*radius;
            for(int j=1;j<=72;j++)
            {
                float a=j*Mathf.PI/36;
                Vector3 next=center+radius*(x*Mathf.Cos(a)+y*Mathf.Sin(a));
                Glow(prev,next,w,alpha);
                prev=next;
            }
        }
        Vector3 Radial(float a) => Mathf.Cos(a)*right+Mathf.Sin(a)*up;
        void Shatter(Vector3 center,float t)
        {
            float burst=Mathf.Clamp01((t-.24f)/.94f);
            float alpha=Mathf.Clamp01(t*8)*(1-burst*burst);
            float radius=1.32f*Mathf.SmoothStep(.12f,1,t*4.6f);
            if(t<.72f)
            {
                float rim=alpha*Mathf.Clamp01((.72f-t)*4);
                Ring(center,right,up,radius,.021f,rim);
                Ring(center,right,up,radius*.92f,.008f,rim);
                for(int k=0;k<18;k++)
                {
                    float angle=k*Mathf.PI/9;
                    Vector3 dir=Radial(angle);
                    Vector3 shift=dir*burst*burst*7;
                    Vector3 a=center+shift+dir*radius*.92f;
                    Vector3 b=center+shift+Radial(angle+Mathf.PI/9)*radius*.92f;
                    Vector3 c=center+shift+Radial(angle-.12f)*radius*(.29f+.16f*Mathf.Sin(k*13));
                    Triangle(a,b,c,k%3==0?Violet:Blue,rim*(.32f+.18f*Mathf.Sin(k*8+t*12)));
                    Triangle(center+shift,b,c,Blue,rim*.17f);
                    Beam(c,a,.005f,Ice,rim*.8f);
                    Beam(c,b,.004f,Ice,rim*.48f);
                    Beam(c,center+shift,.006f,Ice,rim*.58f);
                }
            }
            for(int i=0;i<54;i++)
            {
                float angle=i*2.399963f;
                float seed=(i*37%53)/53f;
                Vector3 dir=Radial(angle);
                Vector3 cross=Radial(angle+Mathf.PI*.5f+burst*7);
                Vector3 p=center+dir*(radius*(.28f+seed*.7f)+burst*(1.3f+seed*2.4f))
                    - normal*(burst*(i%5)*.48f)-Vector3.up*(burst*burst*1.6f);
                float size=(.1f+seed*.22f)*(1-burst*.55f);
                Vector3 a=p-dir*size, b=p+dir*size+cross*size*.32f, c=p+cross*size*1.15f;
                Triangle(a,b,c,i%3==0?Violet:Blue,alpha*(.28f+.35f*Mathf.Cos(angle+t*10)));
                Beam(a,b,.009f,Ice,alpha*.88f);
                Beam(b,c,.005f,Blue,alpha*.8f);
                if(i%7==0)
                {
                    Glow(b-up*.11f,b+up*.11f,.008f,alpha);
                    Glow(b-right*.07f,b+right*.07f,.006f,alpha);
                }
            }
        }
        void LateUpdate()
        {
            if(!cam || !featured || Time.deltaTime<=0) return;
            vertices.Clear(); colors.Clear(); indices.Clear();
            float t=Age;
            key.transform.position=origin+Vector3.up*2-normal*1.25f;
            key.intensity=3.6f*Mathf.Clamp01(t*7)*Mathf.Clamp01((1.3f-t)*1.4f);
            if(t>1.3f) key.enabled=false;
            if(t<1.18f)
            {
                Shatter(origin+Vector3.up*1.15f+normal*.72f,t);
                float wave=Mathf.Clamp01((t-.18f)/.95f);
                Ring(origin+Vector3.up*.055f,Vector3.right,Vector3.forward,
                    .35f+3.5f*(1-(1-wave)*(1-wave)),.022f,(1-wave)*Mathf.Clamp01(t*6));
            }
            if(t>9.35f)
                Ring(Feet+Vector3.up*.08f,Vector3.right,Vector3.forward,
                     .25f+(10-t)*2.8f,.022f,Mathf.Sin((t-9.35f)*4.83f));
            for(int i=0;i<3;i++)
            {
                if(!echoes[i] || !echoes[i].gameObject.activeSelf) continue;
                Vector3 head=echoes[i].position+Vector3.up*.85f;
                for(int j=15;j>0;j--) history[i,j]=history[i,j-1];
                history[i,0]=head;
                float power=t<1.1f || t>9 ? 1 : .42f;
                for(int j=1;j<16;j++)
                {
                    float s=1-j/16f;
                    Vector3 a=history[i,j-1], b=history[i,j];
                    Glow(a,b,.032f*s*power,s*power);
                    Vector3 offset=Vector3.up*.105f;
                    Beam(a+offset,b+offset,.009f*s,Violet,power*s);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
        }
    }
}
