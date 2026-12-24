using UnityEngine;

using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float DryerStart = .38f, DryerExit = 3.15f, DryerTail = .55f;
        private readonly Transform[] brooms = new Transform[2];
        private const float SweepSeconds = .16f, SweepOrigin = .18f, SweepTravel = 1.32f;
        private const float SweepCycle = 1.025f;
        private const int PuffSamples = 16;
        private Mesh brushSmoke;
        private readonly Vector3[] dustCorners = new Vector3[2*PuffSamples*4];
        private readonly Color32[] dustTints = new Color32[2*PuffSamples*4];
        private readonly LineRenderer[,] broomStreaks = new LineRenderer[2,3];
        private readonly float[] sweepOffsets = new float[ShellLimit];
        private Transform dryerModel;
        private AudioSource dryerSound;
        private int dryerLost, displaced, gustStartCount;
        private float dryerAge, gustRadius, gustSheepSize;
        private Vector3 gustCenter;
        private bool gustApplied;
        private readonly Pose[] shellPoses = new Pose[ShellLimit];
        private readonly Vector3[] gustOrigins = new Vector3[ShellLimit];
        private readonly Transform[] blownAway = new Transform[DryerLoss];
        private bool DryerStriking => dryerModel && gustApplied && dryerAge < DryerExit-DryerTail;

        internal void PauseDryer(bool paused)
        {
            if (!dryerSound) return;
            if (paused) dryerSound.Pause();
            else dryerSound.UnPause();
        }
        private float? carriedDryerAge;

        private void BuildDryer()
        {
            dryerAge = carriedDryerAge ?? 0;
            if (!carriedDryerAge.HasValue)
            {
                dryerLost = 0;
                gustApplied = false;
            }
            carriedDryerAge = null;
            dryerModel = GiftRoot("Broom sweep");
            var prefab = Resources.Load<GameObject>("ToyDash/SalonDryer");
            for (int i=0; i<2; i++)
            {
                var pivot = brooms[i] = new GameObject("Bristle tip").transform;
                pivot.SetParent(dryerModel,false);
                var body = Instantiate(prefab,pivot,false).transform;
                var outlet = body.Find("Outlet");
                var basis = Quaternion.LookRotation(outlet.position-body.position,body.Find("Top").position-body.position);
                body.rotation = pivot.rotation * Quaternion.Inverse(basis);
                body.localScale *= 1f / Vector3.Distance(body.position,outlet.position);
                body.position += pivot.position-outlet.position;
                for (int j=0;j<3;j++)
                {
                    var line = broomStreaks[i,j] = PeelLine(dryerModel,12,1,0);
                    line.useWorldSpace = true;
                    line.enabled = false;
                }
            }
            BuildBrushSmoke();
            dryerSound = dryerModel.gameObject.AddComponent<AudioSource>();
            dryerSound.clip = Resources.Load<AudioClip>("ToyDash/GiftAudio/Sweep");
            dryerSound.volume = .55f * HunterOrPrey.HunterSettings.Effects;
        }

        // One dynamic mesh for both wakes. Use the soft tuft variant of the streak shader.
        private void BuildBrushSmoke()
        {
            var dust = new GameObject("Broom dust");
            dust.transform.SetParent(dryerModel,false);
            brushSmoke = new Mesh { name = "Broom smoke" };
            brushSmoke.MarkDynamic();
            var uv = new Vector2[dustCorners.Length];
            var triangles = new int[2*PuffSamples*6];
            for (int n=0;n<2*PuffSamples;n++)
            {
                int v = n*4, t = n*6;
                uv[v] = Vector2.zero;
                uv[v+1] = Vector2.right;
                uv[v+2] = Vector2.one;
                uv[v+3] = Vector2.up;
                triangles[t] = triangles[t+3] = v;
                triangles[t+1] = v+1;
                triangles[t+2] = triangles[t+4] = v+2;
                triangles[t+5] = v+3;
            }
            brushSmoke.vertices = dustCorners;
            brushSmoke.uv = uv;
            brushSmoke.triangles = triangles;
            dust.AddComponent<MeshFilter>().sharedMesh = brushSmoke;
            var renderer = dust.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = broomStreaks[0,0].sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var props = new MaterialPropertyBlock();
            props.SetFloat("_Shape",4);
            renderer.SetPropertyBlock(props);
        }

        private void ClearDryer(bool keepProgress = false)
        {
            // Round end removes the model before the next round resets action gifts.
            if (!keepProgress) carriedDryerAge = null;
            else if (dryerModel)
            {
                carriedDryerAge = dryerAge;
                actionWaiting[HairDryerSlot]++;
            }
            if (dryerModel)
            {
                if (Application.isPlaying) Destroy(dryerModel.gameObject);
                else DestroyImmediate(dryerModel.gameObject);
            }
            RestoreDryerPoses();
            if (brushSmoke)
            {
                if (Application.isPlaying) Destroy(brushSmoke);
                else DestroyImmediate(brushSmoke);
                brushSmoke = null;
            }
            dryerModel = null;
            dryerSound = null;
        }

        private void TickHairDryer(float dt)
        {
            if (dt <= 0 || !roomFloorY.HasValue || usingClaw) return;
            if (!dryerModel)
            {
                if (actionWaiting[HairDryerSlot] == 0) return;
                bool resuming = carriedDryerAge.HasValue;
                BuildDryer();
                actionWaiting[HairDryerSlot]--;
                if (!resuming) GiftStarted?.Invoke(HairDryerSlot, 1);
            }
            dryerAge += dt;
            if (!gustApplied && dryerAge >= DryerStart) SweepFlock();
            if (dryerAge >= DryerExit)
            {
                ClearDryer();
                LiveMetrics.Current?.Done(HairDryerSlot, points: -dryerLost);
                actionDone[HairDryerSlot]++;
            }
        }

        // The round charges once. Each receipt covers a burst of three strokes.
        internal int BroomStrokeLoss(out float age)
        {
            age = dryerAge - DryerStart;
            if (!dryerModel || !gustApplied || age < 0) return 0;
            int stroke = Mathf.Min(2, Mathf.FloorToInt(age / SweepCycle));
            age -= stroke * SweepCycle;
            return dryerLost / 3 + (stroke < dryerLost % 3 ? 1 : 0);
        }

        internal bool TryGetDryerHud(out Vector2 center, out bool vertical, out float remaining)
        {
            vertical = false;
            remaining = DryerExit-dryerAge;
            center = new Vector2(.5f,.43f);
            return dryerModel && view;
        }

        private Vector3 DryerRight => view ? Vector3.ProjectOnPlane(view.transform.right,Vector3.up).normalized : Vector3.right;

        // Camera-relative x/y, arrival time and bend of the incoming stroke.
        // Only the opening stroke must track ContactTime exactly.
        private static readonly Vector4[][] BrushRoutes =
        {
            new Vector4[]
            {
                new(-SweepOrigin,-.08f,0,0), new(-SweepOrigin-SweepTravel,.08f,SweepSeconds,-.34f),
                new(1.35f,-.55f,.49f,-.22f), new(-1.95f,.46f,.84f,.38f),
                new(-.46f,-.83f,1.09f,-.41f), new(1.92f,.35f,1.43f,-.25f),
                new(.28f,.65f,1.69f,.33f), new(-1.79f,-.54f,1.96f,.24f),
                new(1.48f,.45f,2.32f,-.68f), new(-2.32f,.29f,DryerExit-DryerStart,-.96f)
            },
            new Vector4[]
            {
                new(SweepOrigin,-.08f,0,0), new(SweepOrigin+SweepTravel,.08f,SweepSeconds,-.34f),
                new(-.88f,.51f,.42f,.4f), new(1.86f,-.59f,.75f,-.56f),
                new(.82f,.73f,1.03f,.22f), new(-1.91f,-.29f,1.33f,-.48f),
                new(-.41f,-.74f,1.58f,-.24f), new(1.97f,.59f,2.03f,.43f),
                new(-1.32f,-.43f,2.39f,.47f), new(2.32f,.49f,DryerExit-DryerStart,.39f)
            }
        };

        private static Vector3 BrushPoint(int hand,float time)
        {
            var route = BrushRoutes[hand];
            int n = 1;
            while (n<route.Length-1 && time>route[n].z) n++;
            var a = route[n-1];
            var b = route[n];
            float t = Mathf.InverseLerp(a.z,b.z,time);
            if (n>1) t = Mathf.SmoothStep(0,1,t);
            float x = Mathf.Lerp(a.x,b.x,t);
            float y = Mathf.Lerp(a.y,b.y,t)+b.w*Mathf.Sin(Mathf.PI*t);
            float depth = n==1 ? .93f-.53f*t : .4f+(.68f+(hand==0 ? .17f : -.17f))*Mathf.Clamp01(1-Mathf.Abs(x)/1.6f);
            return new Vector3(x,y,-depth);
        }

        private void FrameDryer()
        {
            if (!dryerModel || !view) return;
            float size = Mathf.Max(.55f, gustApplied ? gustRadius : radius);
            var center = ball && ball.gameObject.activeSelf ? ball.position : player ? player.FootPosition + Vector3.up*size : gustApplied ? gustCenter :
                view.ViewportToWorldPoint(new Vector3(.5f,.42f,4));
            var right = DryerRight;
            var forward = Vector3.Cross(right,Vector3.up);
            Vector3 World(Vector3 p) => center + size*(right*p.x + Vector3.up*p.y + forward*p.z);
            float scale = Mathf.Clamp(size*.72f,.42f,1.35f * Mathf.Max(1f, 2f * size / GiftReferenceDiameter));
            float enter = Ramp(0,DryerStart,dryerAge);
            float age = Mathf.Max(0,dryerAge-DryerStart);
            int vertex = 0;
            var local = dryerModel.worldToLocalMatrix;
            var across = local.MultiplyVector(view.transform.right);
            var up = local.MultiplyVector(view.transform.up);
            for (int i=0; i<brooms.Length; i++)
            {
                var p = BrushPoint(i,age);
                var motion = p-BrushPoint(i,age-.085f);
                float speed = Mathf.Clamp01(motion.magnitude);
                var tip = World(p + Vector3.up*(1.25f*(1-enter)));
                float lean = Mathf.Clamp(48*motion.x+13*p.x,-68,68);
                var shaft = Quaternion.AngleAxis(lean,forward)*Vector3.down;
                brooms[i].SetPositionAndRotation(tip,Quaternion.LookRotation(shaft+forward*.16f,i==0 ? -right : right));
                brooms[i].localScale = Vector3.one*(scale*enter*(1+.18f*speed));

                // Sample both trails and smoke from the same clock, including after a pause or camera turn.
                for (int j=0;j<3;j++)
                {
                    var line = broomStreaks[i,j];
                    line.enabled = speed>.035f;
                    if (!line.enabled) continue;
                    line.widthMultiplier = size*(j==1 ? .125f : .047f);
                    line.startColor = new Color(1,.97f,.68f,Mathf.Min(1,speed*2));
                    line.endColor = new Color(1,.39f,.02f,0);
                    for (int k=0;k<line.positionCount;k++)
                    {
                        float u = k/(line.positionCount-1f);
                        var sample = BrushPoint(i,age-u*(.16f-.024f*j));
                        sample.y += (j-1)*(.085f+.12f*u);
                        line.SetPosition(k,World(sample)-forward*(.06f*size));
                    }
                }

                const float interval = .032f;
                int latest = Mathf.FloorToInt(age/interval);
                for (int k=latest;k>=0 && k>latest-PuffSamples;k--)
                {
                    float birth = k*interval;
                    var point = BrushPoint(i,birth);
                    var drift = point-BrushPoint(i,birth-interval);
                    if (drift.sqrMagnitude<.006f) continue;
                    float seed = Mathf.Repeat(k*.618f+i*.37f,1);
                    float life = (age-birth)/(.34f+.16f*seed);
                    if (life>=1) continue;
                    point += drift*(life*1.8f);
                    point.y += -.14f+seed*.21f+life*(.32f+.57f*seed);
                    point.z -= .09f;
                    var origin = local.MultiplyPoint3x4(World(point));
                    float half = size*(.19f+.195f*seed+.24f*life);
                    float angle = (seed-.5f)*(.96f+2*life);
                    float c = half*Mathf.Cos(angle), s = half*Mathf.Sin(angle);
                    var dx = across*c+up*s;
                    var dy = up*c-across*s;
                    dustCorners[vertex] = origin-dx-dy;
                    dustCorners[vertex+1] = origin+dx-dy;
                    dustCorners[vertex+2] = origin+dx+dy;
                    dustCorners[vertex+3] = origin-dx+dy;
                    Color32 tint = new Color(1,.9f,.75f,.75f*(1-Ramp(.12f,1,life)));
                    for (int j=0;j<4;j++) dustTints[vertex++] = tint;
                }
            }
            System.Array.Clear(dustTints,vertex,dustTints.Length-vertex);
            brushSmoke.vertices = dustCorners;
            brushSmoke.colors32 = dustTints;
            brushSmoke.RecalculateBounds();
        }
        // Each side starts at the centre and sweeps outwards. Cache contact at impact
        // so orbiting the camera cannot cause an already swept sheep to stop moving.
        private float ContactTime(int index) =>
            SweepSeconds*Mathf.Clamp01((Mathf.Abs(sweepOffsets[index])-SweepOrigin)/SweepTravel);

        private void SweepFlock()
        {
            gustApplied = true;
            if (Application.isPlaying) dryerSound.Play();
            gustRadius = Mathf.Max(.55f,radius);
            gustSheepSize = ShellSize;
            gustCenter = ball && ball.gameObject.activeSelf ? ball.position :
                player ? player.FootPosition + Vector3.up*gustRadius : transform.position;
            var right = DryerRight;
            for (int i=0;i<ShellLimit;i++)
            {
                gustOrigins[i] = i<visibleWool ? wool[i].position : gustCenter + surface[i]*gustRadius;
                sweepOffsets[i] = Vector3.Dot(gustOrigins[i]-gustCenter,right)/gustRadius;
            }

            int before = gustStartCount = Round.SheepCount;
            if (before == 0) return;
            Round.ApplyGiftDelta(HairDryerSlot, -DryerLoss);
            dryerLost = before-Round.SheepCount;
            suppressWolfBurst = true;
            for (int i=0;i<dryerLost;i++)
            {
                var part = blownAway[i] = ShellPart(dryerModel);
                part.localScale = Vector3.one * gustSheepSize;
                part.position = gustOrigins[(before-1-i)%ShellLimit];
            }
        }

        // Borrow the existing shell meshes for the return flight. Restore their exact
        // local poses before the next layout, even if the count or radius changes.
        private void RestoreDryerPoses()
        {
            if (displaced > 0) woolCore.gameObject.SetActive(true);
            for (int i=0;i<displaced;i++)
                wool[i].SetLocalPositionAndRotation(shellPoses[i].position,shellPoses[i].rotation);
            displaced = 0;
        }

        private void DrawDryerFlock()
        {
            if (!dryerModel || !gustApplied || gustStartCount == 0) return;
            float age = dryerAge-DryerStart;
            var gustRight = DryerRight;
            var forward = Vector3.Cross(gustRight,Vector3.up);
            var center = ball && ball.gameObject.activeSelf ? ball.position :
                player ? player.FootPosition + Vector3.up*gustRadius : gustCenter;
            var follow = center-gustCenter;
            for (int i=0;i<dryerLost;i++)
            {
                var part = blownAway[i];
                if (!part) continue;
                int index = (gustStartCount-1-i)%ShellLimit;
                float t = Mathf.Clamp01((age-ContactTime(index))/(1.10f+.07f*(i%6)));
                float side = Mathf.Sign(sweepOffsets[index]);
                var dir = gustRight*side + forward*(.28f+.12f*Mathf.Cos(i*2.4f));
                var origin = gustOrigins[index];
                part.position = origin + follow + dir*((gustRadius+6)*t) + Vector3.up*(t*(2+i%3-3*t));
                part.rotation = Quaternion.AngleAxis(620*t,Vector3.Cross(Vector3.up,dir));
                part.localScale = Vector3.one * gustSheepSize * (1-Ramp(.75f,1,t));
            }
            if (!ball || !ball.gameObject.activeSelf || age>=2.6f) return;
            displaced = visibleWool;
            if (displaced > 0) woolCore.gameObject.SetActive(false);
            for (int i=0;i<displaced;i++)
            {
                var part = wool[i];
                shellPoses[i] = new Pose(part.localPosition,part.localRotation);
                float a = i*2.39996f;
                float side = Mathf.Sign(sweepOffsets[i]);
                // Even the frontmost shell mesh travels away from the camera before rolling back.
                float depth = gustRadius+.2f+.32f*(1+Mathf.Sin(a))+.09f*(i%5);
                var dir = gustRight*side;
                float spread = gustRadius+1.1f+.21f*(i%8);
                float flight = Mathf.Clamp01((age-ContactTime(i))/(.43f+.032f*(i%7)));
                float roll = Ramp(1.31f+.04f*(i%6),2.02f+.08f*(i%8),age);
                var landing = center + forward*depth + dir*spread;
                landing.y = center.y-radius+sheepExtent*.6f;
                var pos = Vector3.Lerp(gustOrigins[i]+follow,landing,flight*(2-flight))
                    + Vector3.up*(4*flight*(1-flight)*(.32f+.13f*(i%5)));
                var home = part.position;
                float height = Mathf.Lerp(pos.y,home.y,Ramp(.5f,1,roll));
                pos = Vector3.Lerp(pos,home,roll);
                pos.y = height;
                var travel = landing-home;
                travel.y = 0;
                var spin = Quaternion.AngleAxis((flight-roll)*travel.magnitude*Mathf.Rad2Deg/Mathf.Max(.16f,sheepExtent*.75f),
                    Vector3.Cross(Vector3.up,travel));
                part.SetPositionAndRotation(pos, spin*part.rotation);
            }
        }

#if UNITY_EDITOR
        public void LabCheckDryer(Camera camera, string folder)
        {
            view = camera;
            Round.TryStart(0);
            sheepModel = animatedSheepModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ToyDashSheep/kindSheep.fbx");
            wildModelMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/ToyDashSheep/Sheep_Normal.mat");
            BuildShell();
            radius = baseRadius = .82f;
            LayoutFlockShell(40,0);
            var light = gameObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35,-30,0);
            roomBounds = new Bounds(Vector3.zero, Vector3.one*50);
            roomFloorY = -5;
            ball.gameObject.SetActive(true);
            ball.position = view.ViewportToWorldPoint(new Vector3(.5f,.38f,4));
            foreach (int count in new[] { DryerLoss+40, 3, 0 })
            {
                Round.ApplyGiftSheep(count-Round.SheepCount);
                LayoutFlockShell(count,0);
                ball.gameObject.SetActive(count>0);
                if(count==0) transform.position=ball.position;
                actionWaiting[HairDryerSlot]++;
                TickHairDryer(DryerStart-.01f);
                if (!dryerSound.clip || Round.SheepCount != count) throw new System.Exception("Missing brush sound or early sweep");
                TickHairDryer(.02f);
                int lost = Mathf.Min(count,DryerLoss);
                if (dryerLost != lost || Round.SheepCount != count-lost)
                    throw new System.Exception("Incorrect sweep penalty");
                LayoutFlockShell(count-lost,0);
                ball.gameObject.SetActive(count>lost);
                if (count>lost)
                {
                    var start = wool[0].localPosition;
                    bool partialSweep = false;
                    foreach(float age in new[] { .40f,.52f,.68f,.94f,1.07f,1.31f,2.15f,3.02f,3.13f })
                    {
                        RestoreDryerPoses();
                        TickHairDryer(age-dryerAge);
                        FrameDryer();
                        DrawDryerFlock();
                        if (age==1.31f && (displaced==0 || Vector3.Distance(wool[0].position,ball.position)<radius))
                            throw new System.Exception("Flock did not scatter");
                        if (age<=1.31f)
                        {
                            int moving = 0;
                            void CheckSweep(Transform sheep,int index)
                            {
                                var delta = sheep.position-gustOrigins[index];
                                if (age-DryerStart<=ContactTime(index))
                                {
                                    if (delta.sqrMagnitude>.0001f) throw new System.Exception("Sheep moved before contact");
                                    return;
                                }
                                if (Vector3.Dot(delta,DryerRight)*Mathf.Sign(sweepOffsets[index])<=0)
                                    throw new System.Exception("Sheep moved against broom");
                                moving++;
                            }
                            for (int i=0;i<displaced;i++) CheckSweep(wool[i],i);
                            for (int i=0;i<dryerLost;i++) CheckSweep(blownAway[i],(count-1-i)%ShellLimit);
                            partialSweep |= moving>0 && moving<displaced+dryerLost;
                            if (age==1.31f && !partialSweep)
                                throw new System.Exception("Sweep should stagger the flock");
                        }
                        CaptureGiftFrame(folder+"broom-sweep-"+Mathf.RoundToInt(age*100)+".png");
                    }
                    if (displaced!=0 || wool[0].localPosition!=start) throw new System.Exception("Flock did not reform");
                }
                if(count==0)
                {
                    TickHairDryer(.35f);
                    FrameDryer();
                    CaptureGiftFrame(folder+"broom-empty.png");
                    foreach(float age in new[]{1.60f,2.08f,2.62f,DryerExit-.01f})
                    {
                        var previousTip=brooms[0].position;
                        TickHairDryer(age-dryerAge);
                        FrameDryer();
                        if(!dryerModel || brooms[0].localScale.x<=0 || brooms[1].localScale.x<=0 ||
                            Vector3.Distance(previousTip,brooms[0].position)<.01f)
                            throw new System.Exception("Empty sweep stopped early");
                    }
                    CaptureGiftFrame(folder+"broom-empty-end.png");
                }
                ClearDryer(true);
                TickHairDryer(DryerExit);
                if (dryerModel || dryerLost != lost || Round.SheepCount != count-lost)
                    throw new System.Exception("Dryer did not finish cleanly");
            }
            DestroyImmediate(shellMesh);
            if (shellMaterial) DestroyImmediate(shellMaterial);
            wildModelMaterial = null;
        }

        private void CaptureGiftFrame(string path)
        {
            var previous = RenderTexture.active;
            var target = view.targetTexture;
            var rt = RenderTexture.GetTemporary(960,540,24);
            var frame = new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                view.targetTexture = rt;
                view.Render();
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0,0,960,540),0,0);
                frame.Apply();
                System.IO.File.WriteAllBytes(path,frame.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = target;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                DestroyImmediate(frame);
            }
        }
#endif

    }
}
