using UnityEngine;

using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const int DryerLimit = 30;
        private const float DryerStart = .345f, IntervalPerStrike = .175f, DryerTail = .42f;
        private readonly LooseWool[] airborne = new LooseWool[DryerLimit];
        private readonly Transform[] nozzles = new Transform[2];
        private Transform dryerModel;
        private AudioSource dryerSound;
        private int dryerLost;
        private float dryerAge;
        private int dryerHits;
        private float dryerStop => DryerStart + (dryerHits-1)*IntervalPerStrike;
        private float DryerExit => dryerStop + DryerTail;
        private bool DryerStriking => dryerModel && dryerAge >= DryerStart && dryerAge < dryerStop;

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
                dryerHits = DryerLimit;
            }
            carriedDryerAge = null;
            dryerModel = GiftRoot("Double dryer strikes");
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
            dryerSound = dryerModel.gameObject.AddComponent<AudioSource>();
            dryerSound.clip = Resources.Load<AudioClip>("ToyDash/GiftAudio/Hammer");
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
            dryerModel = null;
            dryerSound = null;
            if (orbit) orbit.WindFocus = 0;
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
            if (orbit)
            {
                orbit.WindAlongDepth = false;
                orbit.WindFocus = Mathf.SmoothStep(0,1,dryerAge/.32f)*Mathf.SmoothStep(0,1,(DryerExit-dryerAge)/DryerTail);
            }
            while (dryerLost < dryerHits)
            {
                float hit = DryerStart + dryerLost*IntervalPerStrike;
                if (dryerAge < hit) break;
                if (Round.SheepCount <= 0 || !ball || !ball.gameObject.activeSelf)
                {
                    dryerHits = dryerLost;
                    break;
                }
                StrikeFlock(dryerLost++);
                if (Round.SheepCount == 0) dryerHits = dryerLost;
            }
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
            float size = Mathf.Max(.55f,radius);
            var crown = ball ? ball.position + Vector3.up*(size*palmSquash.localScale.y)
                : view.ViewportToWorldPoint(new Vector3(.5f,.5f,4));
            float scale = Mathf.Clamp(size*.77f,.48f,1.6f);
            for (int i=0; i<2; i++)
            {
                float t = dryerAge-i*IntervalPerStrike;
                float phase = Mathf.Repeat(t-DryerStart,2*IntervalPerStrike);
                // Hold the nozzle on the crown for one frame before recoil.
                float lift = Mathf.SmoothStep(0,1,(phase-.032f)/.11f)*Mathf.SmoothStep(1,0,(phase-.25f)/.1f);
                if (t < DryerStart) lift = Mathf.SmoothStep(1,0,(t-.245f)/.1f);
                float leave = Mathf.SmoothStep(0,1,(dryerAge-dryerStop-.11f)/.31f);
                if (dryerAge > dryerStop) lift = Mathf.Max(lift,Mathf.SmoothStep(0,1,(dryerAge-dryerStop-.032f)/.11f));
                var side = DryerRight*(i == 0 ? -1 : 1);
                var axis = side*(.56f+.45f*lift) + Vector3.up*(1f-.85f*lift);
                var point = crown + side*(size*.22f + scale*(lift*.82f+leave*2))
                    + Vector3.up*scale*(lift*1.16f+leave);
                nozzles[i].SetPositionAndRotation(point,Quaternion.LookRotation(-axis,Vector3.up));
                nozzles[i].localScale = Vector3.one*(scale*Mathf.SmoothStep(0,1,t/.12f)*(1-leave));
            }
        }

        private void ApplyDryerImpact()
        {
            if (!dryerModel || dryerLost == 0) return;
            float age = dryerAge - (DryerStart+(dryerLost-1)*IntervalPerStrike);
            float squash = .18f*Mathf.SmoothStep(1,0,age/.11f) - .05f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/IntervalPerStrike));
            palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                new Vector3(1+squash*.5f,1-squash,1+squash*.5f));
        }

        private void StrikeFlock(int index)
        {
            Round.PenalizeGiftHit();
            suppressWolfBurst = true;
            var side = DryerRight*(index%2 == 0 ? -1 : 1);
            var origin = ball.position + (Vector3.up*.94f+side*.22f)*radius;
            if (orbit && index%5 == 0) orbit.ShakeForStomp();
            if (dryerSound.clip && Application.isPlaying)
            {
                dryerSound.pitch = index%2 == 0 ? 1.14f : 1.28f;
                dryerSound.PlayOneShot(dryerSound.clip,.28f*HunterOrPrey.HunterSettings.Effects);
            }
            if (feedbackBurst)
            {
                EmitActionBurst(origin,Color.white,6,Vector3.up,.15f,.2f);
                EmitActionBurst(origin,new Color(1,.74f,.08f),5,-side*2,.2f,.24f);
            }
            ref var bit = ref airborne[index];
            if (!bit.Part) bit.Part = ShellPart(transform);
            bit.Origin = origin;
            bit.Travel = -side*Random.Range(4.5f,6f) + Vector3.Cross(side,Vector3.up)*Random.Range(-2f,2f)
                + Vector3.up*Random.Range(5f,6f);
            bit.Age = 0;
            bit.Part.SetPositionAndRotation(origin,Quaternion.LookRotation(-side));
            bit.Part.localScale = Vector3.one*unitSize;
            bit.Part.gameObject.SetActive(true);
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
            foreach (int count in new[] { 40, 3, 0 })
            {
                Round.ApplyGiftSheep(count-Round.SheepCount);
                actionWaiting[HairDryerSlot]++;
                TickHairDryer(DryerStart-.01f);
                if (Round.SheepCount != count) throw new System.Exception("Early dryer strike");
                int hits = Mathf.Min(count,DryerLimit);
                for (int i=0; i<hits; i++)
                {
                    if (i == 7) ClearDryer(true);
                    TickHairDryer(i == 0 ? .011f : IntervalPerStrike);
                    TickAirborneSheep(i == 0 ? .001f : IntervalPerStrike);
                    FrameDryer();
                    if (Round.SheepCount != count-i-1 || !airborne[i].Part.gameObject.activeSelf ||
                        Mathf.Abs(nozzles[i%2].position.y-ball.position.y-radius) > .01f)
                        throw new System.Exception($"Dryer hit {i+1}: sheep={Round.SheepCount}, hits={dryerLost}, height={nozzles[i%2].position.y-ball.position.y}");
                    if (count == 40 && i < 2)
                    {
                        ApplyDryerImpact();
                        FrameDryer();
                        CaptureDryer(folder+"dryer-impact-"+i+".png");
                        palmSquash.localScale = Vector3.one;
                    }
                }
                TickHairDryer(1f);
                if (dryerModel || dryerLost != hits || Round.SheepCount != count-hits)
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

        private void TickAirborneSheep(float dt)
        {
            if (!roomFloorY.HasValue) return;
            for (int i=0; i<airborne.Length; i++)
            {
                ref var bit = ref airborne[i];
                if (!bit.Part || !bit.Part.gameObject.activeSelf) continue;
                bit.Age += dt;
                var pos = bit.Origin + bit.Travel*bit.Age - Vector3.up*(9f*bit.Age*bit.Age);
                pos.x = Mathf.Clamp(pos.x,roomBounds.min.x,roomBounds.max.x);
                pos.z = Mathf.Clamp(pos.z,roomBounds.min.z,roomBounds.max.z);
                bit.Part.position = pos;
                bit.Part.Rotate(Vector3.Cross(bit.Travel, Vector3.up).normalized, (220+i%5*57)*dt, Space.World);
                if (pos.y <= roomFloorY.Value + sheepExtent*.65f && bit.Age > .34f)
                    bit.Part.gameObject.SetActive(false);
            }
        }
    }
}
