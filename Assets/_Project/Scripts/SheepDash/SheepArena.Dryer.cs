using UnityEngine;

using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // SourcePublish x100 choreography: 30 drum notes and a separate center finisher.
        private static readonly (float time, int lane)[] DryerNotes = {
            (.07f,0),(.175f,1),(.345f,2),(.49f,3),(.635f,4),(.79f,5),(.945f,6),
            (1.115f,5),(1.26f,4),(1.41f,3),(1.565f,2),(1.715f,1),(1.87f,0),
            (2.03f,2),(2.19f,4),(2.34f,6),(2.495f,1),(2.645f,3),(2.8f,5),
            (2.945f,0),(3.1f,6),(3.265f,4),(3.415f,2),(3.59f,3),(3.72f,1),
            (3.87f,5),(4.04f,0),(4.185f,6),(4.345f,2),(4.5f,4),(4.66f,3)
        };
        private static readonly float[] DryerAngles = { -64,-43,-22,0,22,43,64 };
        private static float DryerBeat(int index) => .32f + DryerNotes[index].time;
        private static int DryerLimit => DryerNotes.Length;
        private static float DryerStart => DryerBeat(0);
        private readonly LooseWool[] airborne = new LooseWool[DryerLimit];
        private readonly SkinnedMeshRenderer[] strikers = new SkinnedMeshRenderer[DryerAngles.Length];
        private SahurArt sahur;
        private SpriteRenderer hitFlash, chargeStar;
        private Sprite bonk, burstSprite, starSprite;

        private void DisposeSahur()
        {
            sahur?.Dispose();
            if (bonk) DisposeCourierObject(bonk);
            if (burstSprite) DisposeCourierObject(burstSprite);
            if (starSprite) DisposeCourierObject(starSprite);
        }

        private static Sprite SahurSprite(string key, int columns = 1)
        {
            var tex = Resources.Load<Texture2D>(SahurArt.Folder+"Sahur-"+key);
            int width = tex.width/columns;
            return Sprite.Create(tex,new Rect(0,0,width,tex.height),new Vector2(.5f,.5f),width,0,SpriteMeshType.FullRect);
        }

        private Transform dryerModel;
        private AudioSource dryerSound;
        // Empty beats advance the choreography, but only real losses affect the gift ledger.
        private int dryerBeats, dryerLost;
        private float dryerAge;
        private bool dryerFinished => dryerBeats == DryerLimit;
        private static float FinisherTime => DryerBeat(DryerLimit-1);
        private const float DryerTail = .42f, DryerExit = 6.62f;
        private bool DryerStriking => dryerModel && dryerAge >= DryerStart && dryerAge < FinisherTime;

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
            if (!carriedDryerAge.HasValue) dryerBeats = dryerLost = 0;
            carriedDryerAge = null;
            dryerModel = GiftRoot("Sahur x100");
            if (sahur == null)
            {
                sahur = new SahurArt();
                bonk = SahurSprite("screen-bonk");
                burstSprite = SahurSprite("screen-burst");
                starSprite = SahurSprite("dizzy-symbols",6);
            }
            for (int i=0; i<strikers.Length; i++)
            {
                var actor = new GameObject("Sahur "+i);
                actor.transform.SetParent(dryerModel,false);
                var skin = strikers[i] = actor.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = sahur.Mesh;
                skin.sharedMaterial = sahur.Wood;
                skin.localBounds = sahur.Mesh.bounds;
                skin.updateWhenOffscreen = true;
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (i==3) sahur.AddCrown(actor.transform);
            }
            hitFlash = new GameObject("Sahur impact").AddComponent<SpriteRenderer>();
            hitFlash.transform.SetParent(dryerModel,false);
            chargeStar = new GameObject("King charge").AddComponent<SpriteRenderer>();
            chargeStar.transform.SetParent(dryerModel,false);
            chargeStar.sprite = starSprite;
            dryerSound = dryerModel.gameObject.AddComponent<AudioSource>();
            // Drum.wav includes the .32 s lead, charge and final impact on one sample clock.
            dryerSound.clip = Resources.Load<AudioClip>(SahurArt.Folder+"Drum");
            dryerSound.playOnAwake = false;
            dryerSound.spatialBlend = 0;
            dryerSound.priority = 40;
            dryerSound.volume = HunterOrPrey.HunterSettings.Effects;
            if (Application.isPlaying && dryerAge < dryerSound.clip.length)
            {
                dryerSound.time = dryerAge;
                dryerSound.Play();
            }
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
            while (dryerBeats < DryerLimit && dryerAge >= DryerBeat(dryerBeats))
            {
                int index = dryerBeats++;
                StrikeFlock(index);
            }
            if (dryerAge >= DryerExit)
            {
                ClearDryer();
                LiveMetrics.Current?.Done(HairDryerSlot, points: -dryerLost);
                actionDone[HairDryerSlot]++;
            }
        }

        internal bool TryGetDryerHud(out float remaining)
        {
            remaining = DryerExit-dryerAge;
            return dryerModel && view;
        }

        private Vector3 DryerRight => view ? Vector3.ProjectOnPlane(view.transform.right,Vector3.up).normalized : Vector3.right;

        private bool HasDryerBall => ball && ball.gameObject.activeSelf;

        private Vector3 DryerContact()
        {
            if (HasDryerBall) return ball.position + Vector3.up*(radius*palmSquash.localScale.y);
            // The inactive ball keeps its old position. Follow the shepherdess instead.
            if (player && player.RocketVisuals)
            {
                var forward = Vector3.ProjectOnPlane(player.RocketVisuals.forward,Vector3.up).normalized;
                return player.FootPosition + forward*.85f + Vector3.up*.06f;
            }
            return palmSquash ? palmSquash.position : view.ViewportToWorldPoint(new Vector3(.5f,.45f,4));
        }

        private void FrameDryer()
        {
            if (!dryerModel || !view) return;
            float size = HasDryerBall ? Mathf.Max(.55f,radius) : .55f;
            var camera = view.transform;
            var crown = DryerContact();
            // Keep the formation in viewport space. Only the swing follows the live contact.
            float depth = Mathf.Max(view.nearClipPlane + .5f, view.WorldToViewportPoint(crown).z);
            float span = Mathf.Min(.11f, view.aspect*.12f);
            float scale = 2f*depth*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f)*span;
            float fade = Mathf.Clamp01(dryerAge/.12f)*Mathf.Clamp01((DryerExit-dryerAge)/.3f);
            chargeStar.enabled = false;
            for (int i=0; i<strikers.Length; i++)
            {
                int next = dryerBeats, previous = dryerBeats-1, played = 0;
                while (next < DryerLimit && DryerNotes[next].lane != i) next++;
                while (previous >= 0 && DryerNotes[previous].lane != i) previous--;
                for (int j=0; j<dryerBeats; j++) if (DryerNotes[j].lane == i) played++;
                float until = next < DryerLimit ? DryerBeat(next)-dryerAge : 10;
                float since = previous < 0 ? 10 : dryerAge-DryerBeat(previous);
                bool charge = next == DryerLimit-1;
                float swing = charge ? .095f : .085f;
                float aim = Mathf.SmoothStep(0,1,Mathf.InverseLerp(charge ? 1.04f : .24f,swing,until));
                float strike = Mathf.SmoothStep(1,0,until/swing);
                float recoil = previous == DryerLimit-1
                    ? Mathf.SmoothStep(1,0,(since-.17f)/.16f)
                    : Mathf.SmoothStep(1,0,(since-.032f)/.064f);
                var skin = strikers[i];
                int pose = charge ? 0 : (played+i)%3;
                int last = previous == DryerLimit-1 ? 0 : (played+i+2)%3;
                int swingPose = recoil>strike ? last : pose;
                strike = Mathf.Max(strike,recoil);
                for (int j=0; j<6; j++)
                    skin.SetBlendShapeWeight(j,100*(j==swingPose*2+1 ? strike : j==pose*2 ? aim*(1-strike) : 0));

                float angle = DryerAngles[i]*Mathf.Deg2Rad;
                var outward = camera.right*Mathf.Sin(angle) + camera.forward*Mathf.Cos(angle);
                float arc = Mathf.Cos(angle);
                float laneDepth = depth + scale*1.7f*arc;
                var rest = view.ViewportToWorldPoint(new Vector3(
                    .5f + span*3.65f*Mathf.Sin(angle)/view.aspect, .42f + .06f*arc, laneDepth));
                float length = 1.6f*scale*(laneDepth/depth)*fade*(i==3 ? 1.15f : 1);
                var art = skin.transform;
                var facing = Quaternion.LookRotation(-outward,camera.up);
                var raised = facing*Quaternion.Euler(-13*aim,0,0);
                var impact = Quaternion.FromToRotation(facing*sahur.Tip,crown-rest)*facing;
                art.localScale = Vector3.one*length;
                art.SetPositionAndRotation(Vector3.Lerp(rest,crown-impact*sahur.Tip*length,strike),
                    Quaternion.Slerp(raised,impact,strike));
                if (charge && aim>0 && strike<.9f)
                {
                    chargeStar.enabled = true;
                    chargeStar.transform.SetPositionAndRotation(art.TransformPoint(new Vector3(-.33f,2.22f,-.37f)),
                        camera.rotation*Quaternion.Euler(0,0,dryerAge*360));
                    chargeStar.transform.localScale = Vector3.one*(length*aim*(.7f+.15f*Mathf.Sin(dryerAge*42)));
                }
            }
            float elapsed = dryerBeats>0 ? dryerAge-DryerBeat(dryerBeats-1) : 10;
            bool final = dryerFinished;
            float progress = elapsed/(final ? .38f : .11f);
            hitFlash.enabled = progress<1;
            if (!hitFlash.enabled) return;
            hitFlash.sprite = final ? burstSprite : bonk;
            hitFlash.color = new Color(1,1,1,(1-progress)*.9f);
            hitFlash.transform.SetPositionAndRotation(crown-camera.forward*size*.32f,camera.rotation);
            hitFlash.transform.localScale = Vector3.one*scale*(final ? 2.6f : 1.1f)*(.65f+progress);
        }

        private void ApplyDryerImpact()
        {
            if (!dryerModel || dryerBeats == 0 || !HasDryerBall) return;
            float age = dryerAge-DryerBeat(dryerBeats-1);
            bool final = dryerFinished;
            // Hold the flattened pose for a visible frame even on a 30 Hz display.
            float hold = final ? .24f : .042f;
            float release = Mathf.Clamp01((age-hold)/(final ? .56f : .096f));
            float strength = final ? .95f : Mathf.Lerp(.70f,.84f,dryerBeats/(float)DryerLimit);
            float rebound = Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.48f,1,release));
            float squash = strength*Mathf.SmoothStep(1,0,release*1.55f) - (final ? .34f : .18f)*rebound;
            palmSquash.localScale = Vector3.Scale(palmSquash.localScale,
                new Vector3(1+squash*.92f,1-squash,1+squash*.75f));
        }

        private void StrikeFlock(int index)
        {
            bool final = dryerFinished;
            int lane = DryerNotes[index].lane;
            var side = DryerRight*(lane==3 ? (index%2==0 ? -1 : 1) : Mathf.Sign(lane-3));
            var origin = DryerContact();
            if (orbit && final) orbit.ShakeForOwnerFoot(1.35f);
            else if (orbit && index%5 == 0) orbit.ShakeForStomp();
            if (feedbackBurst)
            {
                if (final)
                    for (int i=0; i<24; i++)
                        EmitActionBurst(origin,new Color(1,.65f,.07f),3,
                            Quaternion.AngleAxis(i*15,Vector3.up)*Vector3.forward*5+Vector3.up*2,.23f,.54f);
                EmitActionBurst(origin,Color.white,6,Vector3.up,.15f,.2f);
                EmitActionBurst(origin,new Color(1,.74f,.08f),5,-side*2,.2f,.24f);
            }
            if (Share(DryerPrice, index, DryerLimit) == 0 || Round.SheepCount <= 0 || !HasDryerBall) return;
            Round.PenalizeGiftHit();
            dryerLost++;
            suppressWolfBurst = true;
            ref var bit = ref airborne[index];
            if (!bit.Part) bit.Part = ShellPart(transform);
            bit.Origin = origin;
            bit.Travel = -side*Random.Range(4.5f,6f) + Vector3.Cross(side,Vector3.up)*Random.Range(-2f,2f)
                + Vector3.up*(final ? 8f : Random.Range(5f,6f));
            bit.Age = 0;
            bit.Part.SetPositionAndRotation(origin,Quaternion.LookRotation(-side));
            bit.Part.localScale = Vector3.one*unitSize;
            bit.Part.gameObject.SetActive(true);
        }

#if UNITY_EDITOR
        public void LabPreviewDryer(float age)
        {
            BuildDryer();
            dryerAge = age;
            while (dryerBeats < DryerLimit && DryerBeat(dryerBeats) <= age) dryerBeats++;
            FrameDryer();
        }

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
            palmSquash.position = view.ViewportToWorldPoint(new Vector3(.5f,.38f,4))-Vector3.up*radius;
            ball.position = palmSquash.position+Vector3.up*radius;
            var drums = Resources.Load<AudioClip>(SahurArt.Folder+"Drum");
            if (!drums || drums.length < FinisherTime+1f) throw new System.Exception("Sahur finisher missing");
            var samples = new float[drums.samples*drums.channels];
            if (!drums.GetData(samples,0)) throw new System.Exception("Sahur mix unreadable");
            float Rms(float from, float to)
            {
                int first = Mathf.RoundToInt(from*drums.frequency)*drums.channels;
                int end = Mathf.RoundToInt(to*drums.frequency)*drums.channels;
                double energy = 0;
                for (int i=first; i<end; i++) energy += samples[i]*samples[i];
                return Mathf.Sqrt((float)(energy/(end-first)));
            }
            float groove = Rms(.32f,FinisherTime);
            if (groove < .2f || Rms(FinisherTime,FinisherTime+.2f) < groove*1.5f)
                throw new System.Exception("Sahur drum or finishing blow too quiet");
            foreach (int count in new[] { 0, 1, 3, 40 })
            {
                Round.ApplyGiftSheep(count-Round.SheepCount);
                actionWaiting[HairDryerSlot]++;
                TickHairDryer(DryerStart-.01f);
                if (count == 0)
                {
                    float savedAge = dryerAge;
                    dryerAge = .15f;
                    var pose = camera.transform;
                    var position = pose.position;
                    var rotation = pose.rotation;
                    float fov = camera.fieldOfView, oldRadius = radius;
                    var center = ball.position;
                    FrameDryer();
                    var anchors = System.Array.ConvertAll(strikers,
                        skin => (Vector2)camera.WorldToViewportPoint(skin.transform.position));
                    radius *= 1.5f;
                    ball.position += new Vector3(.4f,.3f,.2f);
                    pose.SetPositionAndRotation(position + rotation*new Vector3(.3f,.2f,-1),
                        rotation*Quaternion.Euler(8,12,0));
                    camera.fieldOfView = fov*.85f;
                    FrameDryer();
                    for (int lane=0; lane<strikers.Length; lane++)
                    {
                        Vector2 actual = camera.WorldToViewportPoint(strikers[lane].transform.position);
                        if (Vector2.Distance(actual,anchors[lane]) > .0001f)
                            throw new System.Exception("Sahur lane drift: "+lane);
                    }
                    pose.SetPositionAndRotation(position,rotation);
                    camera.fieldOfView = fov;
                    radius = oldRadius;
                    ball.position = center;
                    dryerAge = savedAge;
                }
                if (Round.SheepCount != count) throw new System.Exception("Early dryer strike");
                int expected = count, losses = 0;
                for (int i=0; i<DryerLimit; i++)
                {
                    if (i == 7) ClearDryer(true);
                    // A mid-combo pickup must be visible to subsequent beats.
                    if (count == 3 && i == 15)
                    {
                        Round.ApplyGiftSheep(2);
                        expected += 2;
                    }
                    bool canDrop = expected > 0;
                    ball.gameObject.SetActive(canDrop);
                    bool drop = canDrop && (i+1)*20/DryerLimit > i*20/DryerLimit;
                    if (drop) { expected--; losses++; }
                    float step = DryerBeat(i)+.001f-dryerAge;
                    TickHairDryer(step);
                    TickAirborneSheep(step);
                    ApplyDryerImpact();
                    if (!dryerModel || dryerBeats != i+1 || dryerFinished != (i==DryerLimit-1) ||
                        (canDrop && palmSquash.localScale.y > (i==DryerLimit-1 ? .06f : .31f)))
                        throw new System.Exception("Missing Sahur beat "+i);
                    FrameDryer();
                    var actor = strikers[DryerNotes[i].lane];
                    var baked = new Mesh();
                    actor.BakeMesh(baked);
                    var head = actor.transform.TransformPoint(baked.vertices[sahur.TipIndex]);
                    DestroyImmediate(baked);
                    if (!dryerSound.clip || !sahur.Wood.mainTexture || sahur.Wood.mainTexture.name != "Sahur")
                        throw new System.Exception("Missing Sahur original skin or drum track");
                    if (Round.SheepCount != expected || dryerLost != losses ||
                        (airborne[i].Part && airborne[i].Part.gameObject.activeSelf) != drop ||
                        Vector3.Distance(head,DryerContact()) > .01f)
                        throw new System.Exception($"Dryer hit {i+1}: sheep={Round.SheepCount}, losses={dryerLost}, head={head}");
                    if (count == 0 && i == DryerLimit-1) CaptureDryer(folder+"dryer-empty-final.png");
                    if (count == 40 && (i == 0 || i == 14 || i == 29 || i == 30))
                    {
                        CaptureDryer(folder+"dryer-impact-"+i+".png");
                    }
                    palmSquash.localScale = Vector3.one;
                }
                TickHairDryer(DryerExit-dryerAge-.05f);
                if (!dryerModel) throw new System.Exception("Sahur cut short");
                TickHairDryer(.1f);
                if (dryerModel || dryerLost != losses || Round.SheepCount != expected)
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
