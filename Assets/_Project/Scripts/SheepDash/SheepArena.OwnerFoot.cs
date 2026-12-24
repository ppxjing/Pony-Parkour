using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // The surrounding formations share one mesh and 24 marks.
        // All ribbons, impact stars and shock fronts share a single dynamic mesh.
        private Mesh impactMesh;
        private Material impactInk;
        private Transform inkSpace;
        private Matrix4x4 inkFromWorld;
        private readonly List<Vector3> inkPoints = new(8192);
        private readonly List<Color32> inkColors = new(8192);
        private readonly List<int> inkFaces = new(12288);
        private readonly Vector3[] flightPath = new Vector3[32];
        private int flightCount;
        private float flightSample;
        private Vector3 fxRight, fxUp;
        private static readonly Color sparkGold = new(1,.75f,.06f);
        private static readonly Color sparkIce = new(.06f,.86f,1);
        private static readonly Color sparkPink = new(1,.09f,.41f);
        private static readonly Color sparkViolet = new(.38f,.13f,1);

        private void BuildImpactInk()
        {
            inkSpace = new GameObject("67 | shock trails").transform;
            inkSpace.SetParent(stormRoot.transform,false);
            impactMesh = new Mesh { name="67 | kinetic ink" };
            impactMesh.MarkDynamic();
            inkSpace.gameObject.AddComponent<MeshFilter>().sharedMesh=impactMesh;
            impactInk=new Material(footStormPaint);
            impactInk.SetFloat("_ScreenFX",2);
            impactInk.renderQueue=3050;
            var renderer=inkSpace.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=impactInk;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        private void Stroke(Vector3 a,Vector3 b,float start,float end,Color color,float opacity)
        {
            Vector3 normal=Vector3.Cross(b-a,Vector3.Cross(fxRight,fxUp)).normalized;
            int n=inkPoints.Count;
            a=inkFromWorld.MultiplyPoint3x4(a);
            b=inkFromWorld.MultiplyPoint3x4(b);
            normal=inkFromWorld.MultiplyVector(normal);
            inkPoints.Add(a-normal*start); inkPoints.Add(a+normal*start);
            inkPoints.Add(b+normal*end); inkPoints.Add(b-normal*end);
            color.a=Mathf.Clamp01(opacity);
            for(int j=0;j<4;j++) inkColors.Add(color);
            inkFaces.Add(n); inkFaces.Add(n+1); inkFaces.Add(n+2);
            inkFaces.Add(n); inkFaces.Add(n+2); inkFaces.Add(n+3);
        }

        private void Flare(Vector3 p,float size,Color color,float opacity)
        {
            for(int i=0;i<4;i++)
            {
                Vector3 direction=(i%2==0 ? fxUp : fxRight*.76f)*(i<2 ? 1 : -1);
                Stroke(p,p+direction*size,size*.21f,0,color,opacity);
                Stroke(p,p+direction*size*.74f,size*.08f,0,Color.white,opacity);
            }
        }

        private void ShockArc(Vector3 center, Vector3 u, Vector3 v, float radius,
            float width, float angle, float length, Color color, float opacity, bool jagged=false)
        {
            Vector3 previous=center+u*(radius*Mathf.Cos(angle))+v*(radius*Mathf.Sin(angle));
            for(int i=1;i<=48;i++)
            {
                float q=i/48f, a=angle+length*q;
                float r=radius*(jagged ? 1+.055f*Mathf.Sin(113*q)+.035f*Mathf.Sin(39*q) : 1);
                Vector3 point=center+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*r;
                float w=width*Mathf.Sin(Mathf.PI*q);
                Stroke(previous,point,w,w,color,opacity);
                previous=point;
            }
        }

        // A bright core and broad coloured rim keep the lightning legible against the arena.
        private void FootBolt(Vector3 start, Vector3 end, Vector3 bend, float width, Color rim, float fade)
        {
            Vector3 a = start;
            for (int k = 1; k <= 7; k++)
            {
                float q = k / 7f;
                Vector3 b = Vector3.Lerp(start, end, q);
                if (k < 7) b += bend * ((k % 2 == 0 ? -.54f : .83f) * Mathf.Sin(q * Mathf.PI));
                float w = width * (1.12f - q);
                Stroke(a, b, w * 2.4f, w * 1.8f, rim, fade * .84f);
                Stroke(a, b, w, w * .72f, Color.white, fade);
                if (k == 3)
                    Stroke(b, b + (end - start) * .24f + bend * 1.5f, w, 0, rim, fade);
                a = b;
            }
        }

        private void DrawStompCrown(Vector3 center, int beat, float elapsed, float interval)
        {
            bool finale = beat == FootHits.Length;
            bool heavy = finale || beat == SkyKick + 1;
            float size = finale ? 3.05f : heavy ? 1.95f : 1.1f;
            float t = elapsed / (finale ? .75f : heavy ? .69f : Mathf.Min(.48f, interval));
            if (t >= 1) return;
            float spread = 1 - Mathf.Pow(1 - t, 3);
            float fade = 1 - Ramp(.45f, 1, t);
            Color hot = heavy ? sparkGold : beat % 2 == 0 ? sparkIce : sparkPink;
            Color edge = heavy ? sparkPink : sparkViolet;
            int count = heavy ? 18 : 10;
            for (int j = 0; j < count; j++)
            {
                float a = j * (2 * Mathf.PI / count) + beat * .73f;
                Vector3 radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Vector3 side = new Vector3(radial.z, 0, -radial.x);
                float variation = Mathf.Repeat(j * .618f + beat * .37f, 1);
                // Fractures spread across the floor and linger after the shoe lifts.
                Vector3 root = center + radial * size * (finale ? 2.4f : 1.35f);
                Vector3 tip = root + radial * (size * (1.7f + variation * 2.4f) * spread);
                FootBolt(root, tip, side * (.49f * size * spread), .088f * size, hot, fade);
                // Two-tone shards erupt in a crown, then break into falling stars.
                float life = Mathf.Clamp01(t * (1 + variation * .55f));
                float arc = 4 * life * (1 - life);
                Vector3 shard = root + (radial * (3.2f * life) + Vector3.up * ((1.3f + 2.7f * variation) * arc)) * size;
                float w = (.12f + .22f * variation) * size * arc;
                Vector3 tail = Vector3.Lerp(root, shard, Ramp(.15f, .77f, life));
                Stroke(tail, shard, w * 1.6f, 0, edge, fade);
                Stroke(tail, shard, w, 0, hot, fade);
                Stroke(tail, shard, w * .43f, 0, Color.white, fade);
                if (life > .28f) Flare(shard, w * 1.6f, hot, fade * arc);
                if (heavy && j % 3 == 0 && t < .55f)
                {
                    // Keep near-side bolts low, so the descending shoe reads in silhouette.
                    float near = Ramp(.05f, .65f, Vector3.Dot(radial, -view.transform.forward));
                    float scale = 1 - near * .64f;
                    Vector3 sky = root + (radial * (2.6f + variation) + Vector3.up * (5.4f * scale)) * size;
                    FootBolt(root, sky, side * size * scale * (.83f + .21f * Mathf.Sin(54 * t + j)),
                        .135f * size * scale, j % 2 == 0 ? sparkIce : sparkPink, 1 - Ramp(.18f, .55f, t));
                }
            }
            if (!heavy) return;
            // A second wave rolls out as the giant shoe starts to retract.
            float echo = Ramp(.32f, 1, t);
            if (echo > 0)
            {
                Vector3 p = center + Vector3.up * (size * .66f * echo);
                for (int j = 0; j < 4; j++)
                    ShockArc(p, Vector3.right, Vector3.forward, size * (1.2f + echo * 4.6f),
                        .22f * size, j * 1.571f + echo * 2, 1.47f, j % 2 == 0 ? hot : Color.white, 1 - echo);
            }
        }

        private void DrawFinalCharge(float age)
        {
            float t = Mathf.InverseLerp(13.02f, 14.24f, age);
            float alpha = Ramp(0, .35f, t) * (1 - Ramp(.86f, 1, t));
            Vector3 p = finalMark.stamp.position + Vector3.up * .14f;
            for (int j = 0; j < 3; j++)
            {
                float angle = t * t * 6 + j * 2.0944f;
                ShockArc(p, Vector3.right, Vector3.forward, 10 * (1 - t * t),
                    .16f, angle, 1.72f, sparkGold, alpha);
            }
            for (int j = 0; j < 32; j++)
            {
                float q = Mathf.Repeat(t * 1.65f + j * .618f, 1);
                float angle = j * 2.4f + q * q * .74f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 tip = p + radial * (11 - 10 * q * q) + Vector3.up * (2 * (1 - q));
                float glow = Mathf.Sin(q * Mathf.PI) * alpha;
                Stroke(tip, tip + radial * (2 * q), .09f, 0, sparkGold, glow);
                if (j % 3 == 0) Flare(tip, .37f, Color.white, glow);
            }
        }

        // One depth-writing batch for the solid, tumbling fireballs and ejecta.
        // A shared spherical hull has three staggered rings and two poles.
        private Mesh blastMesh;
        private Material blastPaint;
        private readonly List<Vector3> blastVertices = new(8192);
        private readonly List<Color32> blastColors = new(8192);
        private readonly List<int> blastIndices = new(49152);
        private readonly Vector3[] blastHull = new Vector3[26];
        private readonly int[] blastHullFaces = new int[144];

        private void BuildFootBlasts()
        {
            var go = new GameObject("67 | rolling fire");
            go.transform.SetParent(inkSpace, false);
            blastMesh = new Mesh { name = "67 | solid bursts" };
            blastMesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = blastMesh;
            blastPaint = new Material(impactInk) { renderQueue = 2450 };
            blastPaint.SetFloat("_Depth", 1);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = blastPaint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            blastHull[24] = Vector3.down;
            blastHull[25] = Vector3.up;
            int cursor = 0;
            void Face(int a, int b, int c)
            {
                blastHullFaces[cursor++] = a;
                blastHullFaces[cursor++] = b;
                blastHullFaces[cursor++] = c;
            }
            for (int i = 0; i < 8; i++)
            {
                int next = (i + 1) % 8;
                Face(24, i, next);
                Face(25, next + 16, i + 16);
                for (int row = 0; row < 3; row++)
                {
                    float a = (i + (row == 1 ? .5f : 0)) * Mathf.PI / 4;
                    float r = row == 1 ? 1 : .72f;
                    int k = row * 8 + i, n = row * 8 + next;
                    blastHull[k] = new Vector3(Mathf.Cos(a) * r, (row - 1) * .7f, Mathf.Sin(a) * r);
                    if (row == 2) continue;
                    Face(k, k + 8, row == 0 ? n : n + 8);
                    Face(n, row == 0 ? k + 8 : k, n + 8);
                }
            }
        }

        private void BlastLobe(Vector3 p, Quaternion spin, Vector3 scale, Color shade, Color light, bool taper = false)
        {
            // Each lobe shares the same topology. Grow the index cache only at a new peak.
            int start = blastVertices.Count;
            if (start / blastHull.Length == blastIndices.Count / blastHullFaces.Length)
                foreach (int index in blastHullFaces) blastIndices.Add(start + index);
            var localToInk = inkFromWorld * Matrix4x4.TRS(p, spin, scale);
            var heatAxis = Quaternion.Inverse(spin) * new Vector3(.18f, -.6f, 0);
            foreach (var v in blastHull)
            {
                Vector3 local = v;
                if (taper)
                {
                    local.x *= 1 - v.y * .86f;
                    local.z *= 1 - v.y * .86f;
                }
                blastVertices.Add(localToInk.MultiplyPoint3x4(local));
                float heat = Mathf.Clamp01(.48f + Vector3.Dot(heatAxis, v));
                blastColors.Add(Color.Lerp(shade, light, heat));
            }
        }

        private void FootExplosion(Vector3 origin, float t, int seed, int jets, float size)
        {
            if (t < 0 || t >= 1) return;
            Color ember = new Color(1, .17f, .025f);
            Color lemon = new Color(1, .97f, .55f);
            Color ash = new Color(.24f, .10f, .31f);
            for (int i = 0; i < jets; i++)
            {
                float angle = seed * 2.4f + i * (2 * Mathf.PI / jets);
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 axis = Vector3.Cross(Vector3.up, dir);
                float noise = Mathf.Repeat(i * .618f + seed * .37f, 1);
                float life = Mathf.Clamp01(t * (1 + .27f * noise));
                if (life >= 1) continue;
                float rise = 1 - (1 - life) * (1 - life);
                float bloom = Ramp(0, .16f, life) * (1 - Ramp(.45f, 1, life));
                float radius = size * bloom * (.64f + .45f * noise);
                Vector3 foot = origin + dir * (size * (1.65f + rise * 1.25f));
                Vector3 p = foot + Vector3.up * (size * (.28f + rise * (3.9f + 2 * noise)));
                float clearance = Vector3.Dot(p - view.transform.position, view.transform.forward);
                radius *= Ramp(size * 1.6f, size * 5.2f, clearance);
                if (radius < .015f) continue;
                Quaternion spin = Quaternion.AngleAxis(angle * 57 + life * 240, axis);
                float cool = Ramp(.23f, .73f, life);
                Color shade = Color.Lerp(Color.Lerp(ember, sparkGold, noise * .68f), ash, cool);
                Color light = Color.Lerp(lemon, ember, cool);
                BlastLobe(p, spin, new Vector3(1, 1.13f, .88f) * radius, shade, light);
                BlastLobe(p + (axis * .72f - Vector3.up * .52f) * radius, spin,
                    Vector3.one * (radius * .72f), Color.Lerp(sparkGold, shade, cool), light);
                BlastLobe(p - (axis * .60f + Vector3.up * .78f) * radius, spin,
                    Vector3.one * (radius * .65f), light, Color.Lerp(Color.white, sparkGold, cool));
                Vector3 curl = spin * Vector3.right;
                BlastLobe(p + (curl * .77f + Vector3.up * .32f) * radius, spin,
                    Vector3.one * (radius * .58f), shade, light);
                // A tapered solid plume connects the rising cloud to the flash below it.
                Vector3 plume = p - dir * size * .44f - Vector3.up * radius;
                Vector3 basePoint = origin + dir * size * 1.4f;
                float length = (plume - basePoint).magnitude;
                Quaternion upright = Quaternion.FromToRotation(Vector3.up, plume - basePoint);
                BlastLobe((basePoint + plume) * .5f, upright,
                    new Vector3(radius * .45f, length * .55f, radius * .45f), light, Color.white, true);
                // Leading molten fragments follow a ballistic arc above the cloud.
                Vector3 shard = foot + size * (dir * (life * 2.6f) +
                    Vector3.up * (4 * life * (1 - life) * (5.5f + noise * 3)));
                BlastLobe(shard, Quaternion.AngleAxis(480 * life + 25, axis),
                    new Vector3(.14f, .72f, .14f) * radius, ember, lemon, true);
                if (life > .12f && life < .75f)
                {
                    Vector3 burst = p + (axis * 1.28f + Vector3.up * .8f) * radius;
                    Flare(burst, radius * .52f, sparkGold, 1 - cool);
                    Stroke(burst, burst + (axis + Vector3.up) * radius * 1.45f, .085f * radius,
                        0, lemon, 1 - cool);
                }
            }
        }

        private void DrawFootBlasts(GiftEffect gift, float elapsed)
        {
            blastVertices.Clear();
            blastColors.Clear();
            int hit = gift.StompIndex;
            if (hit == SkyKick + 1 || hit == FootHits.Length)
                FootExplosion(gift.Origin, elapsed / .74f, hit, 10, hit == FootHits.Length ? 2.65f : 1.36f);
            else if (hit > SkyKick)
                FootExplosion(gift.Origin, elapsed / .39f, hit, 5, .83f);
            foreach (var foot in stormFeet)
            {
                if (foot.cue < 0) continue;
                float t = (gift.Age - StormBeat(foot.cue)) / .68f;
                FootExplosion(foot.stamp.position, t, foot.cue, 3, foot.cue < 23 ? 1.12f : 1.34f);
            }
            blastMesh.Clear();
            if (blastVertices.Count == 0) return;
            blastMesh.SetVertices(blastVertices);
            blastMesh.SetColors(blastColors);
            blastMesh.SetTriangles(blastIndices, 0, blastVertices.Count / blastHull.Length * blastHullFaces.Length, 0);
        }

        private void DrawFormationSparks(float age)
        {
            foreach (var foot in stormFeet)
            {
                if (foot.cue < 0) continue;
                float t = (age - StormBeat(foot.cue)) / .33f;
                if (t < 0 || t >= 1) continue;
                Vector3 p = foot.stamp.position;
                Color tint = foot.cue % 2 == 0 ? sparkGold : sparkIce;
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * 1.0472f + foot.cue;
                    Vector3 dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 basePoint = p + dir * (1.6f + 1.7f * t);
                    Vector3 tip = basePoint + dir * 1.4f + Vector3.up * ((i % 3 + 2) * 4 * t * (1 - t));
                    Stroke(basePoint, tip, .34f * (1 - t), 0, tint, 1 - t);
                    Stroke(basePoint, tip, .14f * (1 - t), 0, Color.white, 1 - t);
                }
            }
        }

        private void DrawKickEffects(GiftEffect gift, Vector3 feet, float elapsed, float interval,
            bool kick, bool nextKick, bool impact)
        {
            if (!view) return;
            fxRight=view.transform.right;
            fxUp=view.transform.up;
            inkPoints.Clear(); inkColors.Clear(); inkFaces.Clear();
            inkFromWorld = inkSpace.worldToLocalMatrix;
            DrawFootBlasts(gift, elapsed);
            int hit=gift.StompIndex;
            bool final=hit==FootHits.Length;
            Vector3 center=gift.Origin+Vector3.up*(kick ? .68f : .16f);
            Color accent=hit == SkyKick || hit == SkyKick + 1 || final ? sparkGold : hit is >= 4 and <= 8 ? sparkPink : sparkIce;
            float duration=final ? .75f : kick ? .45f : Mathf.Min(.38f,interval);
            float t=Mathf.Clamp01(elapsed/duration);
            if (gift.Age > 13.02f && !final) DrawFinalCharge(gift.Age);
            if (!kick) DrawStompCrown(center, hit, elapsed, interval);
            if (gift.Age >= 9.1f && gift.Age <= 12.94f) DrawFormationSparks(gift.Age);
            if (impact) { flightCount=0; flightSample=-1; }
            if (t<1)
            {
                float energy=final ? 3.5f : hit == SkyKick + 1 ? 2.45f : kick ? 1.45f : 1;
                float radius=(.6f+3.7f*(1-(1-t)*(1-t)))*energy;
                float alpha=1-t*t;
                // Broken lightning hoops in the impact plane, plus sweeping crescents.
                Vector3 u=kick ? fxRight : Vector3.right;
                Vector3 v=kick ? fxUp : Vector3.forward;
                ShockArc(center,u,v,radius,.115f*energy,t*4,6.2f,accent,alpha,true);
                ShockArc(center,u,v,radius*.97f,.045f*energy,t*4,6.2f,Color.white,alpha,true);
                for(int i=0;i<3;i++)
                {
                    float a=i*2.0944f-5*t;
                    ShockArc(center,u,v,radius*.82f,.16f*energy,a,1.48f,i==1?sparkGold:accent,alpha);
                }
                int rays=final ? 88 : kick ? 42 : 20;
                for(int j=0;j<rays;j++)
                {
                    float angle=j*2.39996f+hit*.7f;
                    Vector3 dir=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                    float speed=.72f+.58f*Mathf.Repeat(j*.618f,1);
                    Vector3 p=center+dir*(radius*speed)+Vector3.up*((kick?.8f:2.7f)*energy*4*t*(1-t)*(j%7)/7f);
                    Color color=j%3==0?sparkGold:j%3==1?accent:Color.white;
                    float width=energy*(.045f+.018f*(j%4))*(1-t);
                    Stroke(p-dir*energy*(1-t)*1.36f,p,0,width*1.55f,color,alpha);
                    Stroke(p-dir*energy*(1-t),p,0,width*.68f,Color.white,alpha);
                    if(j%4==0) Flare(p,width*4.8f,color,alpha);
                }
            }
            if (kick)
            {
                Vector3 pos=feet+Vector3.up*.74f;
                if(elapsed-flightSample>=.012f)
                {
                    flightCount=Mathf.Min(flightCount+1,flightPath.Length);
                    for(int i=flightCount-1;i>0;i--) flightPath[i]=flightPath[i-1];
                    flightPath[0]=pos;
                    flightSample=elapsed;
                }
                // Tapered, braided contrails follow actual collision-resolved positions.
                float fade=1-Ramp(hit == SkyKick ? .96f : .78f,1,elapsed/interval);
                if(hit == SkyKick && interval-elapsed < SkyDropTime)
                {
                    for(int j=0;j<14;j++)
                    {
                        float angle=j*2.39996f;
                        Vector3 start=pos+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.15f;
                        Stroke(start,start+Vector3.up*(3+j%5),.085f,0,j%2==0?sparkGold:Color.white,fade);
                    }
                }
                for(int i=1;i<flightCount;i++)
                {
                    float q=i/(float)flightCount;
                    Vector3 a=flightPath[i-1], b=flightPath[i];
                    float w=(1-q)*fade;
                    Stroke(a,b,.46f*w,.45f*w,sparkViolet,.57f*w);
                    Stroke(a,b,.28f*w,.27f*w,accent,.94f*w);
                    Stroke(a,b,.09f*w,.08f*w,Color.white,w);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float phase=elapsed*17+q*6;
                        Vector3 shift=side*(fxUp*Mathf.Cos(phase)+fxRight*Mathf.Sin(phase))*(.58f+.25f*q);
                        Stroke(a+shift,b+shift,.066f*w,.05f*w,side>0?accent:sparkGold,w);
                        if(i%6==0) Flare(b+shift,.29f*w,accent,w);
                    }
                }
                ShockArc(pos,fxRight,fxUp,1.15f,.075f,elapsed*14,4.9f,accent,fade);
                ShockArc(pos,fxRight,fxUp,.99f,.039f,elapsed*14+2,3.9f,Color.white,fade);
            }
            float remaining=interval-elapsed;
            if(nextKick && remaining<.32f)
            {
                float charge=1-remaining/.32f;
                Vector3 aim=KickVelocity(hit+1).normalized;
                Vector3 p=feet+Vector3.up*.72f-aim*(2.5f-2*charge);
                ShockArc(p,fxRight,fxUp,2.55f-1.62f*charge,.12f,charge*8,5.7f,sparkGold,charge);
                Flare(p,.6f*charge,Color.white,charge);
            }
            impactMesh.Clear();
            if(inkPoints.Count==0) return;
            impactMesh.SetVertices(inkPoints);
            impactMesh.SetColors(inkColors);
            impactMesh.SetTriangles(inkFaces,0);
        }
        private sealed class StormFoot
        {
            internal Transform shoe, stamp;
            internal Renderer ink;
            internal int cue = -1;
            internal float scale;
        }
        private readonly StormFoot[] stormFeet = new StormFoot[24];
        private Material footStormPaint;
        private Mesh stormSneaker;
        private MaterialPropertyBlock stormBlock;
        private StormFoot finalMark;
        internal int FootCombo { get; private set; }
        internal float FootClock { get; private set; }
        internal string FootSender, FootAvatar;
        internal float FootPulse;
        private const int StormHits = 47;
        private const int StormPoints = 20;
        internal event System.Action<Vector3, int, string, string> OuterFootImpact;
        private int stormLanded;
        private int stormGroup;
        private Quaternion stormFacing;
        private Vector3 stormCenter;
        private float stormScale;
        private bool stormMirror, spiralFirst;
        private GameObject stormRoot;
        private static float Ramp(float a, float b, float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        private StormFoot StormNode(bool shoe)
        {
            var node = new StormFoot();
            if (shoe)
            {
                node.shoe = CreateSneaker(stormRoot.transform);
                node.shoe.GetComponent<MeshFilter>().sharedMesh=stormSneaker;
                node.shoe.name = "67 formation";
                node.shoe.gameObject.SetActive(false);
            }
            var mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mark.GetComponent<Collider>().enabled = false;
            mark.name = "Impact sunburst";
            node.stamp = mark.transform;
            node.stamp.SetParent(stormRoot.transform,false);
            node.stamp.rotation = Quaternion.Euler(90,0,0);
            node.ink = mark.GetComponent<Renderer>();
            node.ink.sharedMaterial = footStormPaint;
            mark.SetActive(false);
            return node;
        }

        private void PrepareFootStorm()
        {
            if (!stormRoot)
            {
                stormRoot = new GameObject("67 storm");
                stormRoot.transform.SetParent(transform,false);
                footStormPaint = new Material(Resources.Load<Shader>("ToyDash/FootStorm"));
                stormSneaker = MakeSneakerMesh(echo:true);
                stormBlock = new MaterialPropertyBlock();
                BuildImpactInk();
                BuildFootBlasts();
                finalMark = StormNode(false);
                for (int i=0;i<stormFeet.Length;i++) stormFeet[i]=StormNode(true);
            }
            stormRoot.SetActive(false);
        }

        private void BeginFootStorm(GiftEffect gift)
        {
            impactMesh.Clear();
            blastMesh.Clear();
            stormRoot.SetActive(true);
            FootSender = gift.Name;
            FootAvatar = gift.Avatar;
            FootCombo = stormLanded = 0;
#if UNITY_EDITOR
            LabStormLoss = LabStormHits = 0;
#endif
            stormGroup = -1;
            FootPulse = 0;
            stormMirror = Random.value < .5f;
            spiralFirst = Random.value < .5f;
            foreach (var foot in stormFeet) foot.cue = -1;
        }

        private void EndFootStorm()
        {
            FootClock = FootPulse = 0;
            if (orbit) orbit.FootWide = orbit.FootFinal = 0;
            if (feedbackAudio != null) feedbackAudio.FootHush = 0;
            if (!stormRoot || !stormRoot.activeSelf) return;
            stormRoot.SetActive(false);
            finalMark.stamp.gameObject.SetActive(false);
            foreach (var foot in stormFeet)
            {
                foot.shoe.gameObject.SetActive(false);
                foot.stamp.gameObject.SetActive(false);
            }
        }

        private static float StormBeat(int i)
        {
            // Flood the arena only after the solo volley and accelerating stomp chain.
            // Release each pooled shoe before its next warning (i + 24).
            if (i<23) return 9.1f + i*.068f;
            int k=i-23;
            return 11.28f + (k/6)*.28f + (k%6)*.028f;
        }

        private Vector3 StormPoint(int i)
        {
            if (i<2) return new Vector3(i==0 ? -3.7f : 3.7f,0,1);
            if (i<7) return new Vector3((i-4)*3.1f,0,3.8f);
            if (!spiralFirst && i<23) i += i<15 ? 8 : -8;
            if (i<15) return Quaternion.Euler(0,(i-7)*45f,0)*Vector3.forward*(7f-(i-7)*.45f);
            if (i<23) return new Vector3(((i&1)==0 ? -1 : 1)*(8.2f-((i-15)/2)*1.45f),0,4f-((i-15)/2)*2.25f);
            int k=i-23;
            // A central aisle keeps the player visible between the two banks.
            float x=k%6-2.5f;
            return new Vector3(x*3.45f+Mathf.Sign(x)*1.2f,0,6.2f-(k/6)*3.55f);
        }

        private void StormStamp(StormFoot foot,float t,float diameter)
        {
            foot.stamp.gameObject.SetActive(true);
            foot.stamp.localScale = Vector3.one*diameter;
            stormBlock.SetFloat("_Beat",t);
            foot.ink.SetPropertyBlock(stormBlock);
        }

#if UNITY_EDITOR
        public int LabStormLoss { get; private set; }
        public int LabStormHits { get; private set; }
#endif
        private void LandStormFoot(GiftEffect gift, int index, Vector3 origin)
        {
            // The animation can restart after a round change. Settle each contact only once.
            if (index < gift.PaidStormHits) return;
            gift.PaidStormHits = index + 1;
            int before = Round.SheepCount;
            Round.ApplyGiftDelta(gift.Slot, -StormPoints,gift.MetricTag);
            int lost = Mathf.Max(0, before - Round.SheepCount);
            animatedLoss += lost;
#if UNITY_EDITOR
            LabStormLoss += lost;
            LabStormHits++;
#endif
            Vector3 screen = view ? view.WorldToScreenPoint(origin + Vector3.up * .8f) : Vector3.zero;
            FlyGiftSheep(screen, true, lost, origin + Vector3.up * .8f, iconLimit: 3);
            OuterFootImpact?.Invoke(screen, StormPoints, gift.Name, gift.Avatar);
        }

        private void TickFootStorm(GiftEffect gift,Vector3 feet,Vector3 ground,float mainShake)
        {
            float age=FootClock=gift.Age;
            // Keep a high sightline over the crates after a long volley.
            float wide=Ramp(2.5f,9.6f,age)*(1-Ramp(14.65f,15,age));
            float finale=Ramp(12.8f,13.85f,age)*(1-Ramp(14.55f,15,age));
            if (orbit) { orbit.FootWide=wide; orbit.FootFinal=finale*.2f; }
            if (feedbackAudio!=null) feedbackAudio.FootHush=Ramp(12.63f,12.91f,age)*(1-Ramp(14.24f,14.9f,age));
            var facing=Quaternion.LookRotation(ViewForward());
            int landed=0;
            for (int i=0;i<StormHits;i++)
            {
                float t=age-StormBeat(i);
                if (t>=0) landed++;
                if (t<-.72f) break;
                var foot=stormFeet[i%24];
                float end=i<23 ? .82f : 12.94f-StormBeat(i);
                if (t>end)
                {
                    // A slow frame can skip the entire shoe animation.
                    if (i >= stormLanded)
                        LandStormFoot(gift, i, ground);
                    if (foot.cue==i)
                    {
                        foot.cue=-1;
                        foot.shoe.gameObject.SetActive(false);
                        foot.stamp.gameObject.SetActive(false);
                    }
                    continue;
                }
                if (foot.cue!=i)
                {
                    foot.cue=i;
                    Vector3 delta=StormPoint(i);
                    if (stormMirror) delta.x=-delta.x;
                    // The camera can orbit between warnings. Keep a formation rigid once cued.
                    int group = i < 2 ? 0 : i < 7 ? 1 : i < 15 ? 2 : i < 23 ? 3 : 4;
                    if (group != stormGroup)
                    {
                        stormGroup = group;
                        stormFacing = facing;
                        stormCenter = ground;
                        stormScale = 1.2f * Mathf.Sqrt(WorldGiftScale);
                    }
                    foot.scale = stormScale;
                    Vector3 target=stormCenter+stormFacing*delta*foot.scale;
                    var point=GroundBelowPlayer(target+Vector3.up*2f,target);
                    foot.stamp.position=point+Vector3.up*.055f;
                    foot.shoe.rotation=stormFacing*Quaternion.Euler(0,delta.x>0 ? -106 : 106,0);
                }
                float size=GiftModelScale * foot.scale * (i<7 ? 1.08f : i<23 ? 1.26f : 1.44f);
                if (t >= 0 && i >= stormLanded)
                {
                    StompBurst(foot.stamp.position, 3.6f * size);
                    LandStormFoot(gift, i, foot.stamp.position);
                }
                float retract=Ramp(i<23 ? .24f : end-.32f,end,t);
                float squash=.16f*(1-Ramp(0,.16f,t))*Ramp(-.06f,0,t);
                foot.shoe.gameObject.SetActive(t>=-.5f);
                float fall=Mathf.Clamp01(1+t/.32f);
                foot.shoe.position=foot.stamp.position+Vector3.up*(9*(1-fall*fall)+11*retract);
                foot.shoe.localScale=new Vector3(1.17f+squash,1-squash,1+squash)*size*(1-retract);
                StormStamp(foot,t,7.2f*size);
            }
            // One impulse per frame, even when a main hit and several outer shoes coincide.
            int contacts = landed - stormLanded;
            float stormShake = contacts > 0 ? Mathf.Min(.88f, .34f + .18f * (contacts - 1)) : 0f;
            if (orbit && (mainShake > 0f || contacts > 0))
                orbit.ShakeForOwnerFoot(Mathf.Max(mainShake, stormShake));
            if (contacts > 0 && feedbackAudio!=null)
                feedbackAudio.PlayOneShot(feedbackAudio.Stomp,.18f,1,.79f+.06f*(landed%5));
            stormLanded=landed;
            if (FootCombo!=landed+gift.StompIndex) FootPulse=1;
            else FootPulse=Mathf.MoveTowards(FootPulse,0,Time.deltaTime*5);
            FootCombo=landed+gift.StompIndex;
            if (age<12.61f) return;
            var hero=gift.Actors[1];
            float f=age-14.24f;
            float exit=Ramp(.37f,.76f,f);
            if (age<13.02f)
            {
                hero.position+=Vector3.up*(15*Ramp(12.69f,13.02f,age));
                return;
            }
            finalMark.stamp.position=ground+Vector3.up*.06f;
            StormStamp(finalMark,Mathf.Max(-.72f,f),38*Ramp(13,14.08f,age));
            float fallIn=Mathf.Clamp01((age-13.86f)/.38f);
            hero.rotation=facing*Quaternion.Euler(0,108,0);
            hero.position=feet+facing*Vector3.forward*2f+Vector3.up*(22*(1-fallIn*fallIn)+24*exit);
            hero.localScale*=5f*(1-exit);
            if (f>=0) AnimateImpactWave(gift.Actors[2],Mathf.Clamp01(f/.72f),4.6f);
        }
        private Mesh sneakerMesh;

        private Transform CreateSneaker(Transform parent)
        {
            if (!sneakerMesh)
            {
                shoeLeather = GiftPaint(new Color(.045f, .27f, .87f));
                shoeWhite = GiftPaint(new Color(.97f, .98f, 1f));
                waveBlue = new Material(lightImpact) { color = new Color(.18f, .79f, 1f) };
                sneakerMesh = MakeSneakerMesh();
            }
            var shoe = new GameObject("Owner 67 Sneaker").transform;
            shoe.SetParent(parent, false);
            shoe.gameObject.AddComponent<MeshFilter>().sharedMesh = sneakerMesh;
            shoe.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                new[] { shoeLeather, shoeWhite, giftInk, giftGold };
            return shoe;
        }

        // All shoes share one mesh. Each horizontal section describes height, width radius,
        // rear and front edges. Rounded rectangles keep the sides flat for the stitched digits.
        private static Mesh MakeSneakerMesh(bool spring = false, bool echo = false)
        {
            const int blue = 0, white = 1, navy = 2, gold = 3;
            const int sides = 40;
            var vertices = new List<Vector3>();
            var faces = new List<int>[] { new(), new(), new(), new() };
            void Join(int material, int first, int count)
            {
                var triangles = faces[material];
                for (int i = 0; i < count; i++)
                {
                    int a = first + i, b = first + (i + 1) % count;
                    triangles.Add(a); triangles.Add(a + count); triangles.Add(b);
                    triangles.Add(b); triangles.Add(a + count); triangles.Add(b + count);
                }
            }
            void Section(int material, float exponent, params (float y, float radius, float back, float front)[] rings)
            {
                float Rounded(float value) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), exponent);
                for (int row = 0; row < rings.Length; row++)
                {
                    var ring = rings[row];
                    for (int i = 0; i < sides; i++)
                    {
                        float angle = i * 2f * Mathf.PI / sides;
                        float z = Mathf.Lerp(ring.back, ring.front, .5f + .5f * Rounded(Mathf.Sin(angle)));
                        vertices.Add(new Vector3(ring.radius * Rounded(Mathf.Cos(angle)), ring.y, z));
                    }
                    if (row > 0) Join(material, vertices.Count - 2 * sides, sides);
                }
            }
            void Cord(int material, Vector3 from, Vector3 to, float radius)
            {
                var orientation = Quaternion.FromToRotation(Vector3.up, (to - from).normalized);
                const int steps = 10;
                for (int end = 0; end < 2; end++)
                for (int i = 0; i < steps; i++)
                {
                    float angle = i * 2f * Mathf.PI / steps;
                    Vector3 normal = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    vertices.Add((end == 0 ? from : to) + orientation * normal * radius);
                }
                Join(material, vertices.Count - steps * 2, steps);
            }

            Section(navy, .62f, (0,0,0,0), (.01f,.82f,-1.51f,1.52f), (.09f,.92f,-1.59f,1.61f), (.17f,.92f,-1.59f,1.61f));
            Section(white, .62f, (.13f,.915f,-1.58f,1.6f), (.17f,.95f,-1.62f,1.64f),
                (.36f,.95f,-1.62f,1.64f), (.42f,.92f,-1.59f,1.61f), (.43f,.82f,-1.52f,1.54f));
            Section(blue, .55f, (.41f,.88f,-1.55f,1.57f), (.56f,.9f,-1.56f,1.56f),
                (.76f,.89f,-1.54f,1.49f), (.85f,.88f,-1.53f,1.32f), (.94f,.87f,-1.52f,.81f),
                (1.18f,.83f,-1.48f,.47f), (1.43f,.76f,-1.43f,.25f), (1.5f,.69f,-1.38f,.16f), (1.5f,0,-.7f,-.7f));
            Section(white, .75f, (.52f,.85f,.49f,1.59f), (.71f,.84f,.48f,1.56f),
                (.85f,.76f,.44f,1.42f), (.93f,.58f,.42f,1.16f), (.96f,0,.74f,.74f));
            Section(navy, .7f, (1.36f,.77f,-1.46f,.21f), (1.47f,.79f,-1.45f,.2f), (1.55f,.69f,-1.4f,.15f), (1.55f,.55f,-1.3f,.05f));
            if (!spring)
            {
                Section(white, 1, (1.45f,.6f,-1.31f,-.02f), (1.94f,.63f,-1.32f,0), (2.34f,.69f,-1.37f,.05f),
                    (2.46f,.69f,-1.37f,.05f), (2.5f,.59f,-1.27f,-.05f));
                foreach (float y in new[] { 2.03f, 2.23f })
                    Section(blue, 1, (y,.699f,-1.39f,.07f), (y+.095f,.699f,-1.39f,.07f));
                if (!echo)
                    Section(blue, 1, (2.41f,.62f,-1.3f,-.02f), (4.4f,.76f,-1.41f,.08f), (18,.84f,-1.5f,.18f));
                else
                {
                    // The short echoes leave the next row visible from above.
                    Section(gold,1,(2.42f,.72f,-1.38f,.06f),(2.54f,.75f,-1.41f,.09f),
                        (2.62f,.66f,-1.32f,0),(2.62f,.53f,-1.19f,-.13f));
                    Section(white,1,(2.57f,.57f,-1.23f,-.09f),(2.78f,.41f,-1.07f,-.25f),(3.62f,0,-.85f,-.85f));
                    for(int j=0;j<10;j++)
                    {
                        float a=j*Mathf.PI*.2f;
                        Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                        Vector3 tangent=Vector3.Cross(radial,Vector3.up);
                        Vector3 start=new Vector3(0,2.53f,-.66f)+radial*.56f;
                        int n=vertices.Count;
                        vertices.Add(start-tangent*.19f);
                        vertices.Add(start+tangent*.19f);
                        vertices.Add(start+radial*.32f+Vector3.up*(j%2==0 ? 1.48f : .78f)+tangent*.24f);
                        // Separate back-face vertices keep recalculated normals from cancelling out.
                        vertices.Add(vertices[n+2]);
                        vertices.Add(vertices[n+1]);
                        vertices.Add(vertices[n]);
                        faces[j%2==0 ? blue : gold].AddRange(new[]{n,n+1,n+2,n+3,n+4,n+5});
                    }
                }
            }

            for (int i = 0; i < 4; i++)
            {
                float y = 1.48f - .135f * i, z = .24f + .17f * i;
                Cord(white, new Vector3(-.54f,y,z), new Vector3(.54f,y-.07f,z+.08f), .061f);
                Cord(white, new Vector3(.54f,y,z), new Vector3(-.54f,y-.07f,z+.08f), .061f);
                foreach (int sign in new[] { -1, 1 })
                    Cord(gold, new Vector3(sign*.53f,y,z-.05f), new Vector3(sign*.53f,y,z+.055f), .085f);
            }
            foreach (int sign in new[] { -1, 1 })
            {
                if (spring)
                {
                    for (int point = 0; point < 5; point++)
                    {
                        Vector3 StarPoint(int index)
                        {
                            float angle = index * Mathf.PI * .8f;
                            return new Vector3(sign * .9f, .88f + .32f * Mathf.Cos(angle), -.65f + .32f * Mathf.Sin(angle));
                        }
                        Cord(white, StarPoint(point), StarPoint(point + 1), .047f);
                    }
                    continue;
                }
                void Stitch(params (float z, float y)[] points)
                {
                    Vector3 Side((float z, float y) p) => new Vector3(sign * (.905f - .095f * (p.y - .6f)),
                        p.y, -.52f + sign * p.z + .14f * (p.y - .6f));
                    for (int i = 1; i < points.Length; i++)
                    {
                        Vector3 a = Side(points[i-1]), b = Side(points[i]);
                        Vector3 overlap = (b-a).normalized * .028f;
                        Cord(white, a-overlap, b+overlap, .055f);
                    }
                }
                Stitch((-.1f,1.21f),(-.39f,1.21f),(-.49f,1.1f),(-.49f,.71f),(-.41f,.63f),
                    (-.16f,.63f),(-.08f,.71f),(-.08f,.9f),(-.49f,.9f));
                Stitch((.07f,1.11f),(.07f,1.21f),(.48f,1.21f),(.21f,.63f));
            }
            var mesh = new Mesh { name = spring ? "Star sneaker" : "67 varsity high top" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Transform BuildStompWave(Transform parent, Material outer = null, Material inner = null)
        {
            var wave = new GameObject("Stomp wave").transform;
            wave.SetParent(parent, false);
            wave.localScale = Vector3.zero;
            for (int layer = 0; layer < 2; layer++)
            {
                var ring = new GameObject("Pressure ring").AddComponent<LineRenderer>();
                ring.transform.SetParent(wave, false);
                ring.useWorldSpace = false;
                ring.loop = true;
                ring.sharedMaterial = layer == 0 ? outer ?? waveBlue : inner ?? shoeWhite;
                ring.positionCount = 72;
                for (int i = 0; i < ring.positionCount; i++)
                {
                    float angle = i * 2f * Mathf.PI / ring.positionCount;
                    float radius = 1f - layer * .08f + .035f * Mathf.Sin(9 * angle);
                    ring.SetPosition(i, new Vector3(Mathf.Cos(angle)*radius, .1f + .06f * Mathf.Sin(7*angle), Mathf.Sin(angle)*radius));
                }
            }
            for (int i = 0; i < 12; i++)
            {
                var spark = Mark(wave, PrimitiveType.Cube, Vector3.zero, new Vector3(.075f,.38f,.075f), giftGold);
                Mark(spark, PrimitiveType.Cube, Vector3.zero, new Vector3(4f,.2f,1), giftGold);
            }
            for (int i = 0; i < 6; i++)
                Mark(wave, PrimitiveType.Cube, Vector3.zero, Vector3.one * .23f,
                    i % 3 == 0 ? giftPink : i % 3 == 1 ? trainBlue : giftGold);
            for (int i = 0; i < 22; i++)
                Mark(wave, PrimitiveType.Sphere, Vector3.zero, Vector3.one, inner ?? shoeWhite);
            return wave;
        }

        private static void AnimateStomp(GiftEffect gift, float elapsed, float shoeScale)
        {
            float t = Mathf.Clamp01(elapsed / .55f);
            AnimateImpactWave(gift.Actors[2], t, 1.18f * shoeScale);
            float squash = t > 0 ? .1f * Mathf.Max(0, 1 - t * 4) : 0;
            gift.Actors[1].localScale = new Vector3(FootHalfWidth / .95f * (1 + squash),
                1.18f * GiftModelScale * (1 - squash), FootHalfLength / 1.6f * (1 + squash)) * shoeScale;
        }

        private static void AnimateImpactWave(Transform wave, float t, float scale)
        {
            wave.gameObject.SetActive(t > 0 && t < 1);
            if (t <= 0 || t >= 1) return;
            float radius = 1.5f + 3.3f * (1 - (1-t)*(1-t));
            wave.localScale = Vector3.one * scale;
            for (int i = 0; i < 2; i++)
            {
                var ring = wave.GetChild(i);
                ring.localScale = new Vector3(radius, 1f, radius);
                ring.GetComponent<LineRenderer>().widthMultiplier = (i == 0 ? .18f : .09f) * (1-t);
            }
            float arc = 4 * t * (1-t);
            for (int i = 2; i < wave.childCount; i++)
            {
                var bit = wave.GetChild(i);
                float angle = i * 2.4f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                if (i >= 20)
                {
                    float size = (.29f + .09f * (i%4)) * (1-t);
                    bit.localPosition = direction * (1.32f + t * (1.6f + .28f * (i%3))) + Vector3.up * (.08f + arc * .22f);
                    bit.localScale = new Vector3(size * 1.4f, size, size);
                    continue;
                }
                float height = .85f + .39f * (i%5);
                bit.localPosition = direction * (1.35f + t * (3f + i%3)) + Vector3.up * (.1f + height * arc);
                bit.localRotation = Quaternion.Euler(i >= 14 ? t*360 : 0, -108f, angle*57f + t*220);
                bit.localScale = (i >= 14 ? Vector3.one * .29f : new Vector3(.075f,.38f,.075f)) * Mathf.Clamp01((1-t)*4);
            }
        }

        private void StompBurst(Vector3 origin, float radius, Vector3 kickDirection = default)
        {
            foreach (var sheep in flock)
            {
                var agent = sheep.Agent;
                if (!agent || sheep == king || sheep.Boosted || sheep.Trap != null || sheep.MagnetPull ||
                    sheep.BubbleBouncing || sheep.JumpDuration > 0) continue;
                Vector3 start = agent.transform.position;
                Vector3 delta = start - origin;
                if (Mathf.Abs(delta.y) > 1.2f) continue;
                delta.y = 0;
                if (delta.sqrMagnitude > radius * radius || !agent.isOnNavMesh || agent.isOnOffMeshLink) continue;

                // Side kicks carry the flock along with the player. Stomps spread it radially.
                Vector3 direction = delta.normalized + kickDirection * 1.35f;
                bool kicked = kickDirection.sqrMagnitude > .001f;
                BounceSheep(sheep, start, direction.sqrMagnitude > .001f ? direction.normalized : ViewForward(),
                    kicked ? 6f + WorldGiftScale : 3.8f, kicked ? 10f + 4f * WorldGiftScale : 4f);
            }
        }
    }
}
