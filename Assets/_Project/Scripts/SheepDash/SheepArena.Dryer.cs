using UnityEngine;

using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float DryerStart = .38f, DryerExit = 3.15f, DryerTail = .55f;
        private readonly Transform[] brooms = new Transform[2];
        private const float SweepSeconds = .72f, SweepOrigin = .18f, SweepTravel = 1.32f;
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
            }
            dryerSound = dryerModel.gameObject.AddComponent<AudioSource>();
            dryerSound.clip = Resources.Load<AudioClip>("ToyDash/GiftAudio/Sweep");
            dryerSound.volume = .55f * HunterOrPrey.HunterSettings.Effects;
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

        private const float SweepCycle = (DryerExit-DryerStart-SweepSeconds)*.5f;

        // The round charges once. Split that actual loss across the three visual strokes.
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

        private void FrameDryer()
        {
            if (!dryerModel || !view) return;
            float size = Mathf.Max(.55f, gustApplied ? gustRadius : radius);
            var center = ball && ball.gameObject.activeSelf ? ball.position : player ? player.FootPosition + Vector3.up*size : gustApplied ? gustCenter :
                view.ViewportToWorldPoint(new Vector3(.5f,.42f,4));
            var forward = Vector3.Cross(DryerRight,Vector3.up);
            float scale = Mathf.Clamp(size*.72f,.42f,1.35f * Mathf.Max(1f, 2f * size / GiftReferenceDiameter));
            float enter = Ramp(0,DryerStart,dryerAge);
            // Three outward strokes with two lifted returns. Only the first triggers SweepFlock.
            const float cycle = SweepCycle;
            float phase = Mathf.Max(0,dryerAge-DryerStart)%cycle;
            float back = Mathf.Clamp01((phase-SweepSeconds)/(cycle-SweepSeconds));
            float stroke = Mathf.Clamp01(phase/SweepSeconds)-Mathf.SmoothStep(0,1,back);
            float lift = Mathf.Sin(Mathf.PI*back);
            float arc = Mathf.Sin(Mathf.PI*stroke);
            // The FBX outlet is the tip of the straw. Keep it against the front of the flock.
            float reach = SweepOrigin + SweepTravel*stroke + .24f*lift;
            float height = 1.25f*(1-enter) - .08f - .16f*arc + .85f*lift;
            for (int i=0; i<brooms.Length; i++)
            {
                var side = DryerRight*(i == 0 ? -1 : 1);
                var tip = center + size*(side*reach + Vector3.up*height - forward*(.93f-.53f*stroke));
                float lean = Mathf.Lerp(-14,46,stroke) + 16*lift;
                var shaft = Quaternion.AngleAxis(lean,Vector3.Cross(Vector3.down,side))*Vector3.down;
                brooms[i].SetPositionAndRotation(tip,Quaternion.LookRotation(shaft+forward*.16f,side));
                brooms[i].localScale = Vector3.one*(scale*enter);
            }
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
            Round.PenalizeGiftHit(DryerLoss);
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
                    foreach(float age in new[] { .40f,.52f,.68f,.94f,1.31f,2.15f,3.02f })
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
                        CaptureDryer(folder+"broom-sweep-"+Mathf.RoundToInt(age*100)+".png");
                    }
                    if (displaced!=0 || wool[0].localPosition!=start) throw new System.Exception("Flock did not reform");
                }
                if(count==0)
                {
                    TickHairDryer(.35f);
                    FrameDryer();
                    CaptureDryer(folder+"broom-empty.png");
                    foreach(float age in new[]{1.60f,2.08f,2.62f,DryerExit-.01f})
                    {
                        var previousTip=brooms[0].position;
                        TickHairDryer(age-dryerAge);
                        FrameDryer();
                        if(!dryerModel || brooms[0].localScale.x<=0 || brooms[1].localScale.x<=0 ||
                            Vector3.Distance(previousTip,brooms[0].position)<.01f)
                            throw new System.Exception("Empty sweep stopped early");
                    }
                    CaptureDryer(folder+"broom-empty-end.png");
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

        private void CaptureDryer(string path)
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
