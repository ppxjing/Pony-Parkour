using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        Mesh armorMesh;
        Material armorPaint;

        // All shoulder plates, bevels and luminous strips share one vertex-coloured mesh.
        void BuildViewerArmor()
        {
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            Color rubber = new(.065f,.05f,.085f), steel = new(.25f,.26f,.32f);
            Color orange = new(1,.39f,.035f), gold = new(1,.75f,.12f), rust = new(.62f,.15f,.025f);
            Color beacon = new(1,.24f,.015f,0);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 e,Color paint)
            {
                int n = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(e);
                for (int i=0;i<4;i++) colors.Add(paint);
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
            }

            // A profile revolved around the vertical axis, measured in disc diameters.
            void Band(float from,float to,float r0,float y0,float r1,float y1,Color paint,float z=0)
            {
                int steps = Mathf.CeilToInt((to-from)/8);
                Vector3 Point(float degrees,float radius,float height)
                {
                    float rad = degrees*Mathf.Deg2Rad;
                    return new Vector3(Mathf.Sin(rad)*radius,height,z+Mathf.Cos(rad)*radius);
                }
                for (int i=0;i<steps;i++)
                {
                    float a = Mathf.Lerp(from,to,i/(float)steps), b = Mathf.Lerp(from,to,(i+1f)/steps);
                    Quad(Point(a,r0,y0),Point(a,r1,y1),Point(b,r1,y1),Point(b,r0,y0),paint);
                }
            }

            Band(0,360,.497f,.06f,.497f,.30f,rubber);
            Band(0,360,.497f,.30f,.46f,.327f,steel);
            Band(0,360,.46f,.327f,0,.327f,rubber);
            for (int i=0;i<8;i++)
            {
                float a = i*45;
                Band(a-20,a+20,.50f,.08f,.50f,.24f,rust);
                Band(a-19,a+19,.501f,.15f,.501f,.19f,beacon);
                Band(a-20,a+20,.5f,.24f,.47f,.31f,orange);
                Band(a-19,a+19,.466f,.326f,.44f,.351f,gold);
                Band(a-19,a+19,.44f,.351f,.329f,.351f,orange);
                Band(a-19,a+19,.329f,.351f,.31f,.328f,rust);
                if (i%2==0)
                    Band(a-12,a+12,.427f,.354f,.39f,.354f,rubber);
                else
                    for (int j=-1;j<=1;j++)
                        Band(a+j*10-2,a+j*10+2,.444f,.354f,.35f,.354f,rubber);
            }

            // Swept visor and two bright inward-sloping eyes on the leading half.
            Band(0,360,.295f,.329f,.27f,.354f,steel);
            Band(0,360,.27f,.354f,0,.354f,rubber);
            for (int side=-1;side<=1;side+=2)
            {
                Vector3 Eye(float x,float z,float height=.36f) => new Vector3(side*x,height,z);
                Quad(Eye(.027f,.058f),Eye(.213f,-.045f),Eye(.18f,.096f),Eye(.056f,.147f),gold);
                Quad(Eye(.043f,.067f,.365f),Eye(.19f,-.012f,.365f),Eye(.165f,.073f,.365f),Eye(.057f,.125f,.365f),Color.white);
            }
            Band(-29,29,.24f,.356f,.20f,.356f,beacon);
            Band(0,360,.14f,.328f,.14f,.41f,rubber,-.22f);
            Band(0,360,.141f,.364f,.141f,.398f,beacon,-.22f);
            Band(0,360,.14f,.41f,.117f,.441f,gold,-.22f);
            Band(0,360,.117f,.441f,.072f,.441f,orange,-.22f);
            Band(0,360,.072f,.441f,0,.441f,rubber,-.22f);
            Band(0,360,.042f,.444f,0,.444f,beacon,-.22f);

            var shell = new GameObject("Armored vacuum shell",typeof(MeshFilter),typeof(MeshRenderer));
            shell.transform.SetParent(viewerDisc,false);
            shell.transform.localScale = Vector3.one*discSize;
            armorMesh = new Mesh { name = "Orange bumper and sensor" };
            armorMesh.SetVertices(points);
            armorMesh.SetColors(colors);
            armorMesh.SetTriangles(triangles,0);
            armorPaint = new Material(Resources.Load<Shader>("ToyDash/VacuumArmor"));
            shell.GetComponent<MeshFilter>().sharedMesh = armorMesh;
            shell.GetComponent<MeshRenderer>().sharedMaterial = armorPaint;
        }
    }
}
