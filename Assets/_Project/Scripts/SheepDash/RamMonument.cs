using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ToyDash
{
    // Blender statue above a faceted plinth, plus a rotating solar dial and orbiting sparks.
    internal sealed class RamMonument : MonoBehaviour
    {
        readonly List<Vector3> points = new();
        readonly List<Color32> colors = new();
        readonly List<int> faces = new();
        readonly List<Mesh> meshes = new();
        Material gold, radiance, starlight;
        Transform dial;
        float flare = -10;
        internal const float PlaqueHeight=4.06f;
        static readonly Color32 Ice = new(115,255,252,0), Light = new(255,248,156,0);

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

        void AddSculpture(string model,float elevation,float pitch)
        {
            var statue=Instantiate(Resources.Load<GameObject>(model),transform,false);
            statue.transform.localPosition=Vector3.up*elevation;
            statue.transform.localRotation=Quaternion.Euler(pitch,180,0);
            var sculpture=statue.GetComponentInChildren<MeshRenderer>();
            sculpture.sharedMaterial=gold;
            sculpture.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal void Build()
        {
            gold=Resources.Load<Material>("RamMonumentGold");
            AddSculpture("RegentPlinth",PlaqueHeight,0);
            AddSculpture("Regent",8.52f,9);
            Ring(0,3.76f,.045f,Light,true);
            Ring(0,3.91f,.024f,Ice,true);
            dial=Finish("Sun wheel");
            dial.localPosition=new Vector3(0,8.25f,1.8f);

            // One batched quad per glint. Local z holds the particle index, not its depth.
            starlight=new Material(Resources.Load<Shader>("RamStarlight"));
            for(int i=0;i<84;i++)
            {
                int k=points.Count;
                points.Add(new Vector3(-1,-1,i));
                points.Add(new Vector3(-1,1,i));
                points.Add(new Vector3(1,1,i));
                points.Add(new Vector3(1,-1,i));
                faces.Add(k); faces.Add(k+1); faces.Add(k+2);
                faces.Add(k); faces.Add(k+2); faces.Add(k+3);
            }
            var stars=Finish("Orbiting starlight");
            stars.GetComponent<MeshFilter>().sharedMesh.bounds=new Bounds(new Vector3(0,10,0),new Vector3(18,14,4));
            stars.GetComponent<MeshRenderer>().sharedMaterial=starlight;
            // One depth-tested light plane behind the crown and the solar dial.
            radiance=new Material(Resources.Load<Shader>("RamRadiance"));
            points.Add(new Vector3(-11,2,2.22f));
            points.Add(new Vector3(-11,34,2.22f));
            points.Add(new Vector3(11,34,2.22f));
            points.Add(new Vector3(11,2,2.22f));
            faces.AddRange(new[]{0,1,2,0,2,3});
            var rays=Finish("Crown light").GetComponent<MeshRenderer>();
            rays.sharedMaterial=radiance;
            rays.receiveShadows=false;
        }

        internal void Celebrate() => flare=Time.time;
        internal void Orient(Camera cam)
        {
            var dir=Vector3.ProjectOnPlane(transform.position-cam.transform.position,Vector3.up);
            if(dir.sqrMagnitude>.001f) transform.rotation=Quaternion.LookRotation(dir);
            // Keep the crown within the upper part of a level view. Scale the plaque
            // and effects with the statue, leaving the fountain itself untouched.
            float halfHeight=dir.magnitude*Tan(cam.fieldOfView*.5f*Deg2Rad);
            float eyeHeight=cam.transform.position.y-transform.position.y;
            float scale=Clamp((Clamp(eyeHeight,0,3)+.65f*halfHeight)/12.2f,.28f,1.8f);
            transform.localScale=Vector3.one*scale;
            AnimateLight(Time.time,Clamp01(1-(Time.time-flare)/1.3f));
        }

        void AnimateLight(float t,float pulse)
        {
            radiance.SetVector("_Phase",new Vector4(t,Sin(pulse*PI),0,0));
            dial.localRotation=Quaternion.Euler(0,0,t*9-55*pulse*pulse);
            dial.localScale=Vector3.one*(1+.18f*Sin(pulse*PI));
            starlight.SetVector("_Phase",new Vector4(t,Sin(pulse*PI),0,0));
        }

        void OnDestroy()
        {
            foreach(var mesh in meshes) Destroy(mesh);
            Destroy(radiance);
            Destroy(starlight);
        }
    }
}
