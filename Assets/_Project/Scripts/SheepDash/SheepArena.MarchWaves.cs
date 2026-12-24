using System.Collections.Generic;
using UnityEngine;
using static ToyDash.RumblingConfig;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        struct MarchWave
        {
            public Vector3 origin;
            public float start, radius;
            public bool touched;
            public int dustBand;
        }

        const int WaveSegments = 48;
        readonly List<MarchWave> marchWaves = new();
        readonly Vector3[] waveDirections = new Vector3[WaveSegments];
        readonly List<Vector3> wavePoints = new(), waveUV = new();
        readonly List<int> waveIndices = new();
        Mesh waveMesh;
        Material wavePaint;
        float waveReach, waveRangeSq;
#if UNITY_EDITOR
        public int LabMarchWaveHits { get; private set; }
#endif

        void BeginMarchWaves()
        {
            waveReach = WaveReach(marchWidth/Columns);
            // Include foot offset and the distance a running player can close during expansion.
            waveRangeSq = Mathf.Pow(DustRange+waveReach+Speed*StepSeconds,2);
            for (int i=0;i<WaveSegments;i++)
            {
                float a = i*(2*Mathf.PI/WaveSegments);
                waveDirections[i] = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            }
            // All footprints share one world-space mesh, independent of the moving rigs.
            var root = new GameObject("March pressure fronts",typeof(MeshFilter),typeof(MeshRenderer));
            root.transform.SetParent(trailRoot,true);
            waveMesh = new Mesh { name="March pressure fronts" };
            waveMesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh = waveMesh;
            var renderer = root.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = wavePaint = new Material(Resources.Load<Shader>("ToyDash/MarchWave"));
#if UNITY_EDITOR
            LabMarchWaveHits = 0;
#endif
        }

        void EndMarchWaves()
        {
            marchWaves.Clear();
            if (waveMesh) Destroy(waveMesh);
            if (wavePaint) Destroy(wavePaint);
        }

        void StartMarchWave(Vector3 landing,float time,bool close)
        {
            marchWaves.Add(new MarchWave { origin=landing, start=time });
            if (close) MarchDust(landing,true);
            else if (chargeDust)
                chargeDust.Emit(new ParticleSystem.EmitParams {
                    position=landing+Vector3.up, velocity=Vector3.up*4,
                    startLifetime=1.6f, startSize=12, startColor=new Color(.82f,.56f,.34f,.55f)
                },1);
        }

        // Sweep the crest relative to the target. Standing in the cleared centre
        // after the front passes must not count as a second impact.
        static bool CrossedMarchWave(MarchWave wave,float reach,Vector3 now,Vector3 last,float extent)
        {
            var delta=now-wave.origin;
            delta.y=0;
            var previous=last-wave.origin;
            previous.y=0;
            float before=previous.magnitude-wave.radius, after=delta.magnitude-reach;
            float band=extent+WaveHalfWidth;
            return Mathf.Min(before,after)<=band && Mathf.Max(before,after)>=-band;
        }

        void TickMarchWaves(float time,Vector3 feet,bool hasBall,Vector3 center)
        {
            if (marchWaves.Count==0) return;
            wavePoints.Clear();
            waveUV.Clear();
            waveIndices.Clear();
            bool grounded=feet.y-MarchFloor(feet)<=WaveHeight;
            float ballReach=0;
            if (hasBall)
            {
                float above=Mathf.Max(0,center.y-MarchFloor(center)-WaveHeight);
                ballReach=Mathf.Sqrt(Mathf.Max(0,radius*radius-above*above));
            }
            for (int i=marchWaves.Count-1;i>=0;i--)
            {
                var wave=marchWaves[i];
                float age=Mathf.Clamp01((time-wave.start)/WaveSeconds);
                float reach=Mathf.Lerp(FootRadius,waveReach,age*(1.4f-.4f*age));
                if (!wave.touched)
                {
                    bool fresh=wave.radius==0;
                    bool heroHit=grounded && CrossedMarchWave(wave,reach,feet,
                        fresh ? feet : priorMarchFeet,playerCapsule.radius);
                    bool ballHit=ballReach>0 && CrossedMarchWave(wave,reach,center,
                        fresh || !hadMarchBall ? center : previousBallCenter,ballReach);
                    if (heroHit || ballHit)
                    {
                        wave.touched=true;
                        var away=Vector3.ProjectOnPlane((heroHit ? feet : center)-wave.origin,Vector3.up);
                        LaunchFromMarch(away.sqrMagnitude>.01f ? away.normalized : marchFrame.forward,
                            time,ballHit,heroHit,true);
                    }
                }
                if (age>=1) { marchWaves.RemoveAt(i); continue; }
                wave.radius=reach;
                bool close=(wave.origin-feet).sqrMagnitude<DustRange*DustRange;
                int band=Mathf.FloorToInt(age*5);
                bool dust=close && chargeDust && band>wave.dustBand;
                wave.dustBand=band;
                marchWaves[i]=wave;
                DrawMarchWave(wave,age,close,dust);
            }
            waveMesh.Clear();
            if (wavePoints.Count==0) return;
            waveMesh.SetVertices(wavePoints);
            waveMesh.SetUVs(0,waveUV);
            waveMesh.SetTriangles(waveIndices,0);
        }

        void DrawMarchWave(MarchWave wave,float age,bool close,bool dust)
        {
            int first=wavePoints.Count;
            int stride=close ? 1 : 2;
            float fade=1-Mathf.SmoothStep(0,1,(age-.76f)/.24f);
            float width=Mathf.Min(wave.radius*.8f,4.2f);
            for (int j=0;j<WaveSegments;j+=stride)
            {
                var dir=waveDirections[j];
                var p=wave.origin+dir*wave.radius;
                if (close) p.y=MarchFloor(p);
                float seed=Mathf.Repeat(j*.618f+wave.start*.7f,1);
                if (dust && (j+wave.dustBand)%4==0)
                    chargeDust.Emit(new ParticleSystem.EmitParams {
                        position=p+Vector3.up*.38f, velocity=dir*(3+seed*4)+Vector3.up*(1+3*seed),
                        startSize=2.4f+seed*2, startLifetime=.48f+.36f*seed,
                        startColor=new Color(.93f,.65f,.37f,.56f*fade)
                    },1);

                int a=wavePoints.Count, b=j+stride==WaveSegments ? first : a+3;
                wavePoints.Add(p-dir*width+Vector3.up*.12f);
                wavePoints.Add(p+Vector3.up*((.76f+.9f*seed)*fade+.1f));
                wavePoints.Add(p+dir*WaveHalfWidth+Vector3.up*.08f);
                waveUV.Add(new Vector3(-1,seed,fade));
                waveUV.Add(new Vector3(0,seed,fade));
                waveUV.Add(new Vector3(1,seed,fade));
                for (int k=0;k<2;k++)
                {
                    waveIndices.Add(a+k); waveIndices.Add(b+k); waveIndices.Add(b+k+1);
                    waveIndices.Add(a+k); waveIndices.Add(b+k+1); waveIndices.Add(a+k+1);
                }
            }
        }
    }
}
