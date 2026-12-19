using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ToyDash
{
    // Bake each outfit once. All fabric, trim and jewels share one vertex-coloured draw.
    internal sealed class SheepFinery
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Color32> colors = new();
        private readonly List<Vector2> weights = new();
        private readonly List<int> faces = new();
        private const float Tau = PI * 2;
        private static readonly Color32 Gold = new(255,176,23,235);
        private static readonly Color32 Lemon = new(255,236,115,210);
        private static readonly Color32 Ruby = new(238,21,62,160);
        private static readonly Color32 Wine = new(134,9,53,54);
        private static readonly Color32 Cream = new(255,245,216,50);
        private static readonly Color32 Sky = new(81,229,255,200);
        private static readonly Color32 Iris = new(132,75,252,190);

        internal Mesh Build(int tier)
        {
            if (tier == 0) Bow();
            else if (tier == 1) Bell();
            else if (tier == 2) Royal();
            else if (tier == 3) Celestial();
            else if (tier == 5) WolfMantle();
            else if (tier == 6) Crown(Vector3.zero);
            else Orbit();
            var mesh = new Mesh { name = "Sheep finery " + tier };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, weights);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.up*.36f,Vector3.one*2f);
            return mesh;
        }

        private void Surface(int columns, int rows, Color32 tint, Func<float,float,Vector3> point,
            Func<float,float,Vector2> motion = null, Func<float,float,Color32> gradient = null)
        {
            for (int j=0; j<=rows; j++)
            for (int i=0; i<=columns; i++)
            {
                float u = (float)i/columns, t = (float)j/rows;
                int n = vertices.Count;
                vertices.Add(point(u,t));
                colors.Add(gradient == null ? tint : gradient(u,t));
                weights.Add(motion == null ? Vector2.zero : motion(u,t));
                if (i == 0 || j == 0) continue;
                int prev = n-columns-1;
                faces.Add(prev-1); faces.Add(prev); faces.Add(n);
                faces.Add(prev-1); faces.Add(n); faces.Add(n-1);
            }
        }

        private static Vector3 Radial(float u) => new(Sin(Tau*u),0,Cos(Tau*u));

        private void Bead(Vector3 center, Vector3 radius, Color32 tint, int segments=12)
        {
            Surface(segments,8,tint,(u,t) => center + Vector3.Scale(radius,
                Radial(u)*Sin(PI*t) - Vector3.up*Cos(PI*t)));
        }

        private void Ring(Vector3 center, float radius, float thickness, Color32 tint)
        {
            Surface(48,8,tint,(u,t) => center + Radial(u)*(radius+thickness*Cos(t*Tau))
                + Vector3.up*(thickness*Sin(t*Tau)));
        }

        private void Star(Vector3 center,float size, Color32 tint)
        {
            Surface(10,2,tint,(u,t) => {
                float a = u*Tau;
                float r = RoundToInt(u*10)%2 == 0 ? 1f : .48f;
                var rim = new Vector3(Sin(a),Cos(a),0) * (r*Sin(PI*t));
                return center + size*(rim+Vector3.forward*(.36f*Cos(PI*t)));
            });
        }

        private void Bow()
        {
            var knot = new Vector3(0,.14f,.211f);
            for (int side=-1; side<=1; side+=2)
            {
                Vector3 Loop(float u,float t)
                {
                    float a = Tau*u;
                    float fold = Sin(PI*t);
                    return knot + new Vector3(side*(.017f+.133f*t+.014f*fold-.012f*Cos(a*2)*t),
                        .019f*t+(.019f+.051f*t)*Cos(a),(.016f+.021f*fold)*Sin(a)-.018f*t);
                }
                Surface(20,12,Ruby,Loop,null,(u,t)=>Color32.Lerp(Wine,Ruby,.38f+.62f*Sin(PI*t)));
                Surface(20,2,Gold,(u,t)=>Loop(u,.91f+.065f*t)+Vector3.forward*.001f);
                Surface(10,8,Ruby,(u,t)=>knot + new Vector3(side*(.018f+.075f*t+.053f*(u-.5f)),
                    -.012f-.092f*t+.024f*(1-Abs(2*u-1))*t,.014f*Sin(PI*t)-.01f*t));
            }
            Bead(knot,new Vector3(.043f,.05f,.038f),Ruby);
            Star(knot+Vector3.forward*.04f,.036f,Lemon);
        }

        private void Bell()
        {
            // Hang a hollow, flared bell from a red collar. Tilt the mouth toward the viewer.
            var pivot = new Vector3(0,.184f,.237f);
            var tilt = Quaternion.Euler(-27,0,0);
            Vector3 BellPoint(float u, float radius, float drop) =>
                pivot + tilt * (Radial(u) * radius + Vector3.down * drop);


            Surface(48,12,Ruby,(u,t) => {
                float a = Tau*t;
                float band = .009f*Cos(a);
                return new Vector3((.183f+band)*Sin(Tau*u), .223f-.049f*Cos(Tau*u)+.022f*Sin(a),
                    .079f+(.157f+band)*Cos(Tau*u));
            },null,(u,t)=>Color32.Lerp(Wine,Ruby,.55f+.45f*Cos(Tau*t)));
            Surface(24,8,Gold,(u,t) => pivot + new Vector3(
                Sin(u*Tau)*(.026f+.008f*Cos(t*Tau)),Cos(u*Tau)*(.026f+.008f*Cos(t*Tau)),.008f*Sin(t*Tau)));
            Surface(36,10,Gold,(u,t) => BellPoint(u,.065f*Sin(.5f*PI*t),.012f+.059f*(1-Cos(.5f*PI*t))));
            Surface(36,10,Gold,(u,t) => BellPoint(u,.065f+.034f*Pow(t,3),.071f+.062f*t),
                null,(u,t) => Color32.Lerp(Gold,new Color32(198,89,7,190),t));
            Surface(36,4,new Color32(91,37,12,32),(u,t) => BellPoint(u,.098f*t,.088f+.045f*t));
            Surface(40,10,Lemon,(u,t) => BellPoint(u,.097f+.01f*Cos(Tau*t),.133f+.01f*Sin(Tau*t)));
            Bead(BellPoint(0,0,.14f),Vector3.one*.03f,new Color32(239,119,13,205));
            for(int i=0;i<3;i++)
                Star(new Vector3((i-1)*.122f,.23f+i*.081f,-.31f-i*.105f),.055f-i*.007f,Gold);
            Ring(new Vector3(0,.5f,.065f),.16f,.009f,Gold);
            Star(new Vector3(0,.53f,.22f),.067f,Lemon);
        }

        private void Crown(Vector3 center)
        {
            Bead(center+Vector3.up*.053f,new Vector3(.128f,.084f,.128f),Ruby,28);
            Surface(96,6,Gold,(u,t)=>{
                float tip = Pow(.5f+.5f*Cos(8*Tau*u),3);
                return center+Radial(u)*(.14f+.025f*t)+Vector3.up*(t*(.063f+.078f*tip));
            });
            Ring(center,.143f,.015f,Gold);
            Ring(center+Vector3.up*.032f,.15f,.007f,Lemon);
            for(int i=0;i<8;i++)
            {
                var outward = Radial(i/8f);
                Bead(center+outward*.164f+Vector3.up*.14f,Vector3.one*.019f,Lemon);
                Bead(center+outward*.157f+Vector3.up*.06f,new Vector3(.023f,.032f,.023f),i%2==0?Ruby:Sky,6);
            }
        }

        // Pleated velvet over the shoulders, swept back clear of the hind legs.
        private void WolfMantle()
        {
            Vector3 Cloth(float u,float t)
            {
                float x = 2*u-1;
                float hem = t*(.43f-.072f*x*x);
                return new Vector3(x*(.112f+.079f*t),
                    .34f-.125f*x*x-.065f*t+.012f*Cos(6*PI*x)*t+.035f*Sin(2*PI*t),
                    .115f-hem-.032f*Abs(x));
            }
            Vector2 Ripple(float u,float t) => new Vector2(0,t*t*.54f);
            Surface(36,16,Ruby,Cloth,Ripple,(u,t)=>Color32.Lerp(Wine,Ruby,.6f+.39f*Cos(12*PI*u)));
            void Trim(float from,float width,Color32 tint)
            {
                Surface(36,3,tint,(u,v)=>Cloth(u,from+width*v)+Vector3.up*.003f,
                    (u,v)=>Ripple(u,from+width*v));
            }
            Trim(.94f,.06f,Gold);
            Trim(.87f,.022f,Lemon);
            for (int i=0;i<22;i++)
            {
                var r = Radial(i/22f);
                var point = new Vector3(r.x*.106f,.264f+r.z*.082f,.115f-r.z*.016f);
                Bead(point,Vector3.one*.033f,Cream,8);
                if (i==5 || i==17)
                {
                    point.x *= 1.22f;
                    Bead(point,Vector3.one*.033f,Gold,10);
                    Bead(point+Vector3.right*Sign(r.x)*.02f,Vector3.one*.024f,Ruby,8);
                }
            }
        }

        private void Royal()
        {
            Crown(new Vector3(0,.485f,.078f));
            Vector3 Cape(float u,float t)
            {
                float x=2*u-1;
                return new Vector3(x*(.188f+.155f*t),.405f-.122f*t-.193f*x*x+.018f*Cos(14*x)*t+.031f*Sin(t*Tau),
                    .075f-.66f*t+.095f*x*x);
            }
            Surface(40,20,Ruby,Cape,(u,t)=>Vector2.up*t*t,
                (u,t)=>Color32.Lerp(Wine,Ruby,.6f+.36f*Cos(28*u)));
            Surface(40,4,new Color32(245,208,179,22),(u,t)=>Cape(u,.87f+.13f*t)+Vector3.up*.005f,
                (u,t)=>Vector2.up*Pow(.87f+.13f*t,2));
            Surface(40,2,Gold,(u,t)=>Cape(u,.82f+.03f*t)+Vector3.up*.006f,
                (u,t)=>Vector2.up*Pow(.82f+.03f*t,2));
            for(int i=-6;i<=6;i++)
            {
                float a=i*.26f;
                Bead(new Vector3(.198f*Sin(a),.298f-.154f*Cos(a),.224f*Cos(a)),Vector3.one*.049f,Cream);
            }
            Bead(new Vector3(0,.15f,.253f),Vector3.one*.063f,Gold);
            Bead(new Vector3(0,.15f,.282f),new Vector3(.043f,.048f,.044f),Ruby,7);
        }

        private void Celestial()
        {
            for(int side=-1;side<=1;side+=2)
            {
                Surface(8,42,Iris,(u,t)=>{
                    float angle=t*5.25f-.45f;
                    var radial=new Vector3(0,Sin(angle),Cos(angle));
                    float width=.072f*Pow(1-t,.68f)*(1+.07f*Cos(57*t));
                    return new Vector3(side*(.112f+.182f*Sqrt(t)),.432f,.055f)+radial*(.165f-.09f*t)
                        +width*(Vector3.right*Cos(Tau*u)+radial*Sin(Tau*u));
                },null,(u,t)=>Color32.Lerp(Iris,Sky,t+.16f*Cos(19*t+Tau*u)));
                AngelWing(side);
                Star(new Vector3(side*.155f,.35f,.025f),.071f,Lemon);
            }
            Star(new Vector3(0,.156f,.23f),.083f,Gold);
            Star(new Vector3(0,.156f,.251f),.048f,Sky);
        }

        private void AngelWing(int side)
        {
            // A swept shoulder, long outer primaries and a shorter overlapping row of coverts.
            Vector3 WingPoint(float x, float y, float depth) =>
                new Vector3(side*x, y, -.035f-.54f*x+depth);
            Vector2 Flap(float x) => Vector2.right * SmoothStep(0,1,InverseLerp(.12f,.32f,x));

            Vector3 Shoulder(float u, float t)
            {
                float x = .105f + .48f*t;
                float arch = .29f + .24f*t + .077f*Sin(PI*t);
                float radius = .134f*Sin(PI*Pow(t,.78f));
                return WingPoint(x,arch+radius*Cos(Tau*u),radius*.54f*Sin(Tau*u));
            }
            Surface(18,22,Sky,Shoulder,(u,t)=>Flap(.105f+.48f*t),
                (u,t)=>Color32.Lerp(Iris,Cream,.54f+.44f*Cos(Tau*u)));

            void Feather(Vector2 root, Vector2 tip, float width, float depth, Color32 baseColor)
            {
                var axis = tip-root;
                var normal = new Vector2(-axis.y,axis.x).normalized;
                Vector2 Spine(float t) => root + axis*t - normal*(.047f*Sin(PI*t));
                Surface(12,16,baseColor,(u,t)=>{
                    float r = width*Pow(Max(0,Sin(PI*t)),.65f)*(1.18f-.45f*t);
                    var p = Spine(t)+normal*(r*Cos(Tau*u));
                    return WingPoint(p.x,p.y,depth+.39f*r*Sin(Tau*u));
                },(u,t)=>Flap(Spine(t).x),
                (u,t)=>Color32.Lerp(baseColor,new Color32(233,254,255,110),
                    Clamp01(.14f+.84f*t+.22f*Cos(Tau*u))));
            }

            for (int i=0; i<6; i++)
            {
                float f = i/5f;
                var root = new Vector2(.31f-.16f*f,.516f-.192f*f);
                var tip = new Vector2(.69f-.36f*f*f,.822f-.63f*f);
                Feather(root,tip,.073f-.018f*f,.014f*i,i%2==0 ? Iris : Sky);
            }
            for (int i=0; i<5; i++)
            {
                float f = i/4f;
                Feather(new Vector2(.14f,.31f),new Vector2(.53f-.25f*f*f,.617f-.342f*f),
                    .061f,.079f+i*.011f,new Color32(113,120,243,138));
            }
        }

        private void Orbit()
        {
            Ring(Vector3.zero,.56f,.004f,Lemon);
            for(int i=0;i<7;i++)
                Star(Radial(i/7f)*.56f,i%2==0?.049f:.031f,i%2==0?Lemon:Sky);
        }
    }
}
