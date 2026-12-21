using UnityEngine;

using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float DryerStart = .38f, DryerExit = 3.15f, DryerTail = .55f;
        private readonly Transform[] nozzles = new Transform[2];
        private readonly LineRenderer[] gustLines = new LineRenderer[8];
        private Transform dryerModel;
        private AudioSource dryerSound;
        private int dryerLost, displaced, gustStartCount;
        private float dryerAge, gustRadius;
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
            dryerModel = GiftRoot("Twin crosswind");
            var prefab = Resources.Load<GameObject>("ToyDash/SalonDryer");
            for (int i=0; i<2; i++)
            {
                var pivot = nozzles[i] = new GameObject("Nozzle pivot").transform;
                pivot.SetParent(dryerModel,false);
                var body = Instantiate(prefab,pivot,false).transform;
                var outlet = body.Find("Outlet");
                var basis = Quaternion.LookRotation(outlet.position-body.position,body.Find("Top").position-body.position);
                body.rotation = pivot.rotation * Quaternion.Inverse(basis);
                body.localScale *= 1f / Vector3.Distance(body.position,outlet.position);
                body.position += pivot.position-outlet.position;
            }
            if (!tornadoInk) tornadoInk = new Material(Shader.Find("Sprites/Default") ?? redEye.shader);
            for (int j=0;j<gustLines.Length;j++)
            {
                var line = gustLines[j] = new GameObject("Air current").AddComponent<LineRenderer>();
                line.transform.SetParent(nozzles[j%2],false);
                line.sharedMaterial = tornadoInk;
                line.useWorldSpace = false;
                line.positionCount = 10;
                line.startColor = new Color(.83f,.94f,1,.55f);
                line.endColor = new Color(.98f,1,1,0);
                line.startWidth = .045f;
                line.endWidth = .012f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            dryerSound = dryerModel.gameObject.AddComponent<AudioSource>();
            dryerSound.clip = Resources.Load<AudioClip>("ToyDash/GiftAudio/Gust");
            dryerSound.volume = .55f * HunterOrPrey.HunterSettings.Effects;
            if (Application.isPlaying && !gustApplied) dryerSound.Play();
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
            if (!gustApplied && dryerAge >= DryerStart) BlowApart();
            if (dryerAge >= DryerExit)
            {
                ClearDryer();
                LiveMetrics.Current?.Done(HairDryerSlot, points: -dryerLost);
                actionDone[HairDryerSlot]++;
            }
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
            float scale = Mathf.Clamp(size*.52f,.35f,1.04f);
            float envelope = Ramp(0,DryerStart,dryerAge)*(1-Ramp(1.65f,2.45f,dryerAge));
            for (int i=0; i<2; i++)
            {
                var side = DryerRight*(i == 0 ? -1 : 1);
                var outlet = center - forward*(size*.48f) + side*(size+scale*(.58f+1.4f*(1-envelope)))
                    + Vector3.up*(size*.54f+scale*(.45f+.1f*Mathf.Sin(dryerAge*8+i)));
                nozzles[i].SetPositionAndRotation(outlet,Quaternion.LookRotation(center + forward*size - outlet,Vector3.up));
                nozzles[i].localScale = Vector3.one*(scale*envelope);
            }
            for (int j=0;j<gustLines.Length;j++)
            {
                var line = gustLines[j];
                float phase = Mathf.Repeat((dryerAge-.22f)*2.7f+j*.23f,1);
                line.enabled = dryerAge>.22f && dryerAge<1.54f;
                if (!line.enabled) continue;
                for (int k=0;k<line.positionCount;k++)
                {
                    float t = phase*.62f+.38f*k/(line.positionCount-1);
                    float angle = j*2.4f+t*3;
                    float width = .12f+.6f*t;
                    line.SetPosition(k,new Vector3(Mathf.Cos(angle)*width,Mathf.Sin(angle)*width,t*(1+size/scale)));
                }
            }
        }

        private void BlowApart()
        {
            gustApplied = true;
            gustRadius = Mathf.Max(.55f,radius);
            gustCenter = ball && ball.gameObject.activeSelf ? ball.position :
                player ? player.FootPosition + Vector3.up*gustRadius : transform.position;
            for (int i=0;i<ShellLimit;i++)
                gustOrigins[i] = i<visibleWool ? wool[i].position : gustCenter + surface[i]*gustRadius;

            int before = gustStartCount = Round.SheepCount;
            if (before == 0) return;
            Round.PenalizeGiftHit(DryerLoss);
            dryerLost = before-Round.SheepCount;
            suppressWolfBurst = true;
            for (int i=0;i<dryerLost;i++)
            {
                var part = blownAway[i] = ShellPart(dryerModel);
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
                float t = Mathf.Clamp01(age/(1.35f+.09f*(i%6)));
                float side = (i%2==0 ? -1 : 1)*(.36f+.42f*Mathf.Abs(Mathf.Sin(i*2.4f)));
                var dir = gustRight*side + forward*(.74f+.24f*Mathf.Cos(i*2.4f));
                var origin = gustOrigins[(gustStartCount-1-i)%ShellLimit];
                part.position = origin + follow + dir*((gustRadius+7)*t) + Vector3.up*(t*(4+i%3-2*t));
                part.rotation = Quaternion.AngleAxis(620*t,Vector3.Cross(Vector3.up,dir));
                part.localScale = Vector3.one*unitSize*(1-Ramp(.55f,1,t));
            }
            if (!ball || !ball.gameObject.activeSelf || age>=2.6f) return;
            displaced = visibleWool;
            for (int i=0;i<displaced;i++)
            {
                var part = wool[i];
                shellPoses[i] = new Pose(part.localPosition,part.localRotation);
                float a = i*2.39996f;
                float side = Mathf.Cos(a);
                // Even the frontmost shell mesh travels away from the camera before rolling back.
                float depth = gustRadius+1.25f+1.1f*(1+Mathf.Sin(a))+.24f*(i%5);
                var dir = gustRight*(Mathf.Sign(side)*.38f+.62f*side);
                float spread = gustRadius+1.1f+.21f*(i%8);
                float flight = Mathf.Clamp01(age/(.63f+.045f*(i%7)));
                float roll = Ramp(.91f+.06f*(i%6),2.02f+.08f*(i%8),age);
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
            LayoutFlockShell(40,4,0,unitSize*.5f);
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
                LayoutFlockShell(count,2,0,unitSize*.5f);
                ball.gameObject.SetActive(count>0);
                actionWaiting[HairDryerSlot]++;
                TickHairDryer(DryerStart-.01f);
                if (Round.SheepCount != count) throw new System.Exception("Early gust");
                TickHairDryer(.02f);
                int lost = Mathf.Min(count,DryerLoss);
                if (dryerLost != lost || Round.SheepCount != count-lost)
                    throw new System.Exception("Incorrect wind penalty");
                LayoutFlockShell(count-lost,2,0,unitSize*.5f);
                ball.gameObject.SetActive(count>lost);
                if (count>lost)
                {
                    var start = wool[0].localPosition;
                    foreach(float age in new[] { .68f,1.31f,2.15f,3.02f })
                    {
                        RestoreDryerPoses();
                        TickHairDryer(age-dryerAge);
                        FrameDryer();
                        DrawDryerFlock();
                        if (age==1.31f && (displaced==0 || Vector3.Distance(wool[0].position,ball.position)<radius))
                            throw new System.Exception("Flock did not scatter");
                        if (age<=1.31f)
                        {
                            var forward = Vector3.Cross(DryerRight,Vector3.up);
                            for (int i=0;i<displaced;i++)
                                if (Vector3.Dot(wool[i].position-gustOrigins[i],forward)<=0)
                                    throw new System.Exception("Returning sheep launched toward camera");
                            for (int i=0;i<dryerLost;i++)
                                if (Vector3.Dot(blownAway[i].position-gustOrigins[(count-1-i)%ShellLimit],forward)<=0)
                                    throw new System.Exception("Lost sheep launched toward camera");
                        }
                        CaptureDryer(folder+"dryer-gust-"+Mathf.RoundToInt(age*100)+".png");
                    }
                    if (displaced!=0 || wool[0].localPosition!=start) throw new System.Exception("Flock did not reform");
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
