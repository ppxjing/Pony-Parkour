using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ToyDash
{
    // A single faceted mesh for the ram, plus a rotating solar dial and orbiting sparks.
    internal sealed class RamMonument : MonoBehaviour
    {
        readonly List<Vector3> points = new();
        readonly List<Color32> colors = new();
        readonly List<int> faces = new();
        readonly List<Mesh> meshes = new();
        Material gold;
        Transform dial, sparks;
        float flare = -10;
        static readonly Color32 Brass = new(249,150,38,255), Gold = new(255,211,88,255),
            Wool = new(255,245,209,255), Onyx = new(33,51,79,255), Jade = new(20,110,125,255),
            Ice = new(115,255,252,0), Light = new(255,248,156,0);

        void Strip(Vector3 p, Vector3 u, Vector3 v, Color32 color, int sides, bool first)
        {
            int start=points.Count;
            for(int i=0;i<sides;i++)
            {
                float t=i*2*PI/sides;
                points.Add(p+u*Cos(t)+v*Sin(t));
                colors.Add(color);
                if(first) continue;
                int a=start+i,b=start+(i+1)%sides;
                faces.Add(a-sides); faces.Add(a); faces.Add(b);
                faces.Add(b); faces.Add(b-sides); faces.Add(a-sides);
            }
        }

        void Gem(Color32 color,float x,float y,float z,float w,float h,float d,float roll=0,int sides=10,int rows=6)
        {
            var rot=Quaternion.Euler(0,0,roll);
            for(int j=0;j<=rows;j++)
            {
                float t=PI*j/rows;
                Strip(new Vector3(x,y,z)+rot*Vector3.up*(h*Cos(t)),rot*Vector3.right*(w*Sin(t)),
                    Vector3.forward*(d*Sin(t)),color,sides,j==0);
            }
        }

        void Ring(float y,float radius,float width,Color32 color,bool vertical=false)
        {
            var axis=vertical?Vector3.forward:Vector3.up;
            for(int i=0;i<=80;i++)
            {
                var r=Quaternion.AngleAxis(i*4.5f,axis)*Vector3.right;
                Strip(Vector3.up*y+r*radius,r*width,axis*width,color,6,i==0);
            }
        }

        Transform Finish(string label)
        {
            var mesh=new Mesh {name=label};
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces,0);
            meshes.Add(mesh);
            points.Clear(); colors.Clear(); faces.Clear();
            var part=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(transform,false);
            part.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=gold;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return part.transform;
        }

        internal void Build()
        {
            gold=new Material(Resources.Load<Shader>("RamGold"));
            // Floating inverted reliquary above the existing fountain rocks.
            Gem(Jade,0,3.8f,0,1.25f,1.7f,1.25f,0,12,2);
            Gem(Onyx,0,5,0,1.84f,1.05f,1.84f,0,16,4);
            Ring(3.84f,1.28f,.09f,Gold);
            Ring(4.7f,1.72f,.09f,Ice);
            Ring(5,1.85f,.16f,Brass);
            Ring(5.24f,1.76f,.06f,Light);
            for(int s=-1;s<=1;s+=2)
            {
                for(int j=0;j<5;j++)
                    Gem(Wool,s*(.52f+.2f*j),5.99f+.39f*j,.06f,.68f,.75f,.97f);
                Gem(Brass,s*.87f,5.94f,-.93f,.17f,1.07f,.24f,-s*55,6,2);
                Gem(Onyx,s*1.67f,7.53f,-.62f,.88f,.35f,.31f,-s*19,8,4);
                Gem(Gold,s*1.74f,7.55f,-.86f,.61f,.16f,.13f,-s*19,6,2);
                // Tapered, ribbed spiral horns.
                for(int i=0;i<=54;i++)
                {
                    float a=2.35f-i*.12f, r=1.54f-i*.024f;
                    float w=(.55f-.0097f*i)*(i%4==0?1.09f:1);
                    var radial=new Vector3(s*Cos(a),Sin(a),0);
                    Strip(new Vector3(1.92f*s,8.48f,.37f-i*.025f)+radial*r,
                        radial*w,Vector3.forward*w,i%8==0?Brass:Gold,10,i==0);
                }
            }
            Gem(Gold,0,5.86f,-1.21f,.52f,.69f,.32f,0,6,2);
            Gem(Ice,0,5.86f,-1.39f,.34f,.49f,.24f,0,6,2);
            Gem(Onyx,0,8,-.65f,1.37f,1.78f,1.27f,0,14,9);
            Gem(Jade,0,7.22f,-1.57f,.76f,.78f,.68f);
            Gem(Onyx,0,7.28f,-2.16f,.43f,.23f,.19f,0,8,4);
            for(int s=-1;s<=1;s+=2)
            {
                Gem(Ice,s*.67f,8.09f,-1.8f,.39f,.115f,.09f,s*22,8,4);
                Gem(Gold,s*.71f,8.37f,-1.78f,.69f,.14f,.16f,s*23,6,2);
                Gem(Wool,s*.81f,9.18f,-.94f,.69f,.65f,.76f);
                Gem(Gold,s*.73f,9.98f,-.56f,.37f,.91f,.36f,-s*25,5,2);
            }
            Gem(Wool,0,9.31f,-1.17f,.82f,.79f,.77f);
            Gem(Gold,0,8.95f,-1.88f,.42f,.68f,.24f,0,6,2);
            Gem(Ice,0,8.95f,-2,.23f,.41f,.18f,0,6,2);
            Gem(Brass,0,9.98f,-.55f,1.08f,.32f,.86f);
            Gem(Gold,0,10.48f,-.68f,.51f,1.03f,.45f,0,6,2);
            Gem(Ice,0,10.49f,-1,.21f,.51f,.18f,0,6,2);
            Finish("Crowned ram");
            Ring(0,3.76f,.045f,Light,true);
            Ring(0,3.91f,.024f,Ice,true);
            for(int i=0;i<32;i++)
            {
                float a=i*PI/16;
                Gem(i%4==0?Ice:Gold,4*Cos(a),4*Sin(a),0,i%4==0?.43f:.14f,.082f,.08f,a*Rad2Deg,4,2);
            }
            dial=Finish("Sun wheel");
            dial.localPosition=new Vector3(0,8,1.6f);
            for(int i=0;i<58;i++)
            {
                float a=i*2.4f,r=2.4f+2*Repeat(i*.384f,1),y=5.65f+Repeat(i*.754f,1)*5.65f;
                Gem(i%2==0?Ice:Light,r*Cos(a),y,r*Sin(a),.053f,.18f,.053f,0,4,2);
            }
            Ring(4.29f,2.12f,.038f,Ice);
            sparks=Finish("Star shower");
        }

        internal void Celebrate() => flare=Time.time;
        internal void Orient(Camera cam)
        {
            var dir=Vector3.ProjectOnPlane(transform.position-cam.transform.position,Vector3.up);
            if(dir.sqrMagnitude>.001f) transform.rotation=Quaternion.LookRotation(dir);
            float t=Time.time, pulse=Clamp01(1-(t-flare)/1.3f);
            dial.localRotation=Quaternion.Euler(0,0,t*9-55*pulse*pulse);
            dial.localScale=Vector3.one*(1+.18f*Sin(pulse*PI));
            sparks.localRotation=Quaternion.Euler(0,t*27,0);
            sparks.localPosition=Vector3.up*(.24f*Sin(2*t)+1.6f*Sin(pulse*PI));
        }

        void OnDestroy()
        {
            foreach(var mesh in meshes) Destroy(mesh);
            Destroy(gold);
        }
    }
}
