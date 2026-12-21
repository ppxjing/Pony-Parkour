using UnityEngine;
using Adventure.Player;
using UnityEngine.UI;
using UnityEngine.AI;
using UnityEngine.Networking;
using System.Collections.Generic;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        bool creatorActive;
        GameObject fountainMonument;

        internal void RegisterMonument(GameObject root)
        {
            fountainMonument = root;
            root.SetActive(!creatorActive);
        }

        float creatorTime;
        int creatorVersion;
        Texture2D creatorFace;
        string creatorName;
        readonly List<(Transform body, Vector3 position, Vector3 scale, Vector3 site)> creatorBodies = new();

        internal void BeginCreator(string viewer, string url)
        {
            EndCreator();
            creatorActive = true;
            if (fountainMonument) fountainMonument.SetActive(false);
            if (Round.Side == Polarity.Chase)
            {
                // Drop existing chase paths before moving the player to the platform.
                foreach (var wolf in flock)
                {
                    wolf.CloseAttacker = wolf.Pursuing = wolf.Roaming = false;
                    wolf.NextPathUpdate = 0;
                    if (wolf.JumpDuration <= 0 && wolf.Agent && wolf.Agent.isActiveAndEnabled)
                        RestWolf(wolf.Agent);
                }
                nextAttackSelection = 0;
                foreach (var wolf in namedSheep)
                    wolf.Strike = wolf.PursuitTime = 0;
            }
            creatorTime = 0;
            returnCaptured=false;
            if (cabinet)
                foreach (var renderer in cabinet.GetComponentsInChildren<Renderer>())
                    if (!renderer.forceRenderingOff)
                    {
                        renderer.forceRenderingOff=true;
                        maskedCabinet.Add(renderer);
                    }
            StageCreatorView();
            SelectCreatorFlock();
            feedbackAudio?.Cue(ToyGiftQueue.CreatorSlot, false);
            creatorName = string.IsNullOrWhiteSpace(viewer) ? GameLanguage.T("Creator Descends") : viewer;
            if (System.Uri.TryCreate(url, System.UriKind.Absolute, out var uri) && uri.Scheme == "https")
                StartCoroutine(FetchCreator(url, creatorVersion));
        }

        System.Collections.IEnumerator FetchCreator(string url, int version)
        {
            using var request = UnityWebRequestTexture.GetTexture(url, true);
            request.timeout = 4;
            yield return request.SendWebRequest();
            if (creatorVersion == version && request.result == UnityWebRequest.Result.Success)
                creatorFace = DownloadHandlerTexture.GetContent(request);
        }

        void EndCreator(bool completed = false)
        {
            RestoreCreator();
            RestoreCreatorView(completed);
            foreach (var renderer in maskedCabinet)
                if (renderer) renderer.forceRenderingOff=false;
            maskedCabinet.Clear();
            foreach (var animal in creatorGroup)
            {
                if (!animal.Agent || !animal.Agent.isActiveAndEnabled) continue;
                var agent = animal.Agent;
                if (!agent.isOnNavMesh) continue;
                if (completed)
                {
                    var site = animal.CreatorSite;
                    agent.Warp(site);
                    agent.ResetPath();
                    animal.PreviousPosition = agent.transform.position;
                    var outward = Vector3.ProjectOnPlane(site - rainCenter, Vector3.up);
                    animal.CreatorRun = outward.sqrMagnitude > .01f ? outward.normalized :
                        Quaternion.Euler(0, 360 * animal.PathPhase, 0) * Vector3.forward;
                    animal.CreatorRunUntil = actionTime + 1.15f;
                }
                SetParcelFrozen(animal, false);
            }
            creatorGroup.Clear();
            creatorLift.Clear();
            if (Application.isPlaying) ClearCreatorRain();
            if (filmCanvas) DisposeCourierObject(filmCanvas.gameObject);
            if (filmMaterial)
            {
                if (Application.isPlaying) Destroy(filmMaterial);
                else DestroyImmediate(filmMaterial);
            }
            filmCanvas=null;
            if (creatorCanvas) DisposeCourierObject(creatorCanvas.gameObject);
            if (skyMaterial)
            {
                if (Application.isPlaying) Destroy(skyMaterial);
                else DestroyImmediate(skyMaterial);
            }
            creatorCanvas = null;
            creatorActive = false;
            if (fountainMonument) fountainMonument.SetActive(true);
            creatorVersion++;
            if (creatorFace) Destroy(creatorFace);
            creatorFace = null;
        }

        bool stagedBall;
        Vector3 savedBallPosition, savedBallScale;
        void RestoreCreator()
        {
            if (stagedBall && ball)
            {
                ball.position=savedBallPosition;
                ball.localScale=savedBallScale;
            }
            stagedBall=false;
            foreach (var entry in creatorBodies)
                if (entry.body)
                {
                    entry.body.localPosition = entry.position;
                    entry.body.localScale = entry.scale;
                }
            creatorBodies.Clear();
        }

        bool creatorStaged;
        Pose savedCreatorCamera;
        Vector3 savedCreatorPosition, creatorLanding;
        Quaternion savedCreatorFacing;
        float savedCreatorFov;
        Transform creatorVisual;
        const float SkyDistance = 11f;
        static readonly Quaternion SkyTilt = Quaternion.Euler(-28,0,0);

        void MoveCreatorPlayer(Vector3 position)
        {
            bool live = playerCapsule && playerCapsule.enabled;
            if (live) playerCapsule.enabled = false;
            player.transform.position = position;
            if (live) playerCapsule.enabled = true;
        }

        void StageCreatorView()
        {
            if (!player || !view) return;
            if (ForestActive)
            {
                // Leave space for the flock and the camera dive in front of the fountain.
                creatorLanding = forestPond.position + Vector3.back * 5.5f;
            }
            else
            {
                var platform = GameObject.Find("Crest_Landing");
                if (!platform || !platform.TryGetComponent<Collider>(out var deck)) return;
                var b = deck.bounds;
                var ray = new Ray(new Vector3(b.center.x,b.max.y+1,b.max.z-1.55f),Vector3.down);
                if (!deck.Raycast(ray,out var hit,2)) return;
                creatorLanding = hit.point;
            }
            creatorVisual = player.transform.Find("Visuals");
            if (!creatorVisual) return;
            creatorStaged = true;
            savedCreatorPosition = player.transform.position;
            savedCreatorFacing = creatorVisual.rotation;
            savedCreatorCamera = new Pose(view.transform.position,view.transform.rotation);
            savedCreatorFov = view.fieldOfView;
            player.WatchingCreator = true;
            if (orbit) orbit.WatchingCreator = true;
            var feet = playerCapsule.bounds.min.y;
            MoveCreatorPlayer(creatorLanding + Vector3.up*(savedCreatorPosition.y-feet+playerCapsule.skinWidth));
            creatorVisual.rotation = Quaternion.Euler(0,8,0);
        }

        void RestoreCreatorView(bool completed)
        {
            if (!creatorStaged) return;
            creatorStaged = false;
            if (player)
            {
                player.WatchingCreator = false;
                if (!completed) MoveCreatorPlayer(savedCreatorPosition);
                else if (Application.isPlaying)
                {
                    player.TeleportAndReset(player.transform.position,player.transform.rotation,keepSpringShoes:true);
                    previousPlayerFeet = player.FootPosition;
                }
            }
            if (!completed && creatorVisual) creatorVisual.rotation = savedCreatorFacing;
            if (orbit) orbit.WatchingCreator = false;
            if (view)
            {
                if (!completed) view.transform.SetPositionAndRotation(savedCreatorCamera.position,savedCreatorCamera.rotation);
                else if (orbit) orbit.ResumeAfterCreator();
                view.fieldOfView = savedCreatorFov;
            }
        }

        Vector3 SkyEye => creatorLanding + new Vector3(Mathf.Min(.93f,view.aspect*.64f),.17f,-2.58f);

        readonly List<Renderer> maskedCabinet=new();
        bool returnCaptured;
        Pose returnPose;
        Canvas filmCanvas;
        Material filmMaterial;

        void FrameCreator()
        {
            float t=creatorTime;
            float approach=CreatorEase(t/.98f);
            float ascent=CreatorEase((t-.75f)/1.54f);
            float close=CreatorEase((t-2.64f)/.78f)*(1-CreatorEase((t-4.15f)/1.1f));
            float dive=CreatorEase((t-5.48f)/1.12f);
            float home=CreatorEase((t-6.8f)/1.48f);
            float blend=CreatorEase((t-8.12f)/1.03f);
            var deck=SkyEye+new Vector3(.21f,2,-.18f);
            var eye=Vector3.Lerp(deck,SkyEye,ascent);
            eye+=new Vector3(.62f*Mathf.Sin((t-3.64f)*1.65f),.64f,1.9f)*close;
            var aim=Quaternion.Euler(Mathf.Lerp(24,-28,ascent),0,0);
            var icon=SkyEye+SkyTilt*new Vector3(0,2.19f,SkyDistance);
            aim=Quaternion.Slerp(aim,Quaternion.LookRotation(icon-eye),close);
            float fov=Mathf.Lerp(60,70,ascent)-12*close;
            // Ride the shower down, then arc back behind the player.
            var pass=creatorLanding+new Vector3(Mathf.Lerp(2.6f,-.65f,home),2.7f,3.8f);
            var passAim=Quaternion.LookRotation(creatorLanding+new Vector3(0,-2,10)-pass);
            eye=Vector3.Lerp(Vector3.Lerp(eye,pass,dive),deck,home);
            aim=Quaternion.Slerp(Quaternion.Slerp(aim,passAim,dive),Quaternion.Euler(24,0,0),home);
            float roll=3.5f*Mathf.Sin(ascent*Mathf.PI)-5*Mathf.Sin(dive*Mathf.PI);
            aim*=Quaternion.AngleAxis(roll,Vector3.forward);
            fov=Mathf.Lerp(fov,64,dive)+9*Mathf.Sin(dive*Mathf.PI);
            eye=Vector3.Lerp(savedCreatorCamera.position,eye,approach)+Vector3.up*(1.7f*Mathf.Sin(approach*Mathf.PI));
            aim=Quaternion.Slerp(savedCreatorCamera.rotation,aim,approach);
            fov=Mathf.Lerp(savedCreatorFov,fov,approach);
            if (blend>0)
            {
                if (!returnCaptured)
                {
                    view.transform.SetPositionAndRotation(deck,Quaternion.Euler(24,0,0));
                    view.fieldOfView=savedCreatorFov;
                    if (orbit) orbit.ResumeAfterCreator();
                    returnPose=new Pose(view.transform.position,view.transform.rotation);
                    returnCaptured=true;
                }
                eye=Vector3.Lerp(eye,returnPose.position,blend);
                aim=Quaternion.Slerp(aim,returnPose.rotation,blend);
                fov=Mathf.Lerp(fov,savedCreatorFov,blend);
            }
            view.fieldOfView=fov;
            view.transform.SetPositionAndRotation(eye,aim);
            if (!filmCanvas)
            {
                filmCanvas=new GameObject("Creator light",typeof(Canvas)).GetComponent<Canvas>();
                filmCanvas.renderMode=RenderMode.ScreenSpaceCamera;
                filmCanvas.worldCamera=view;
                filmCanvas.planeDistance=view.nearClipPlane+.03f;
                filmCanvas.sortingOrder=91;
                var plate=new GameObject("Sparks",typeof(RectTransform)).AddComponent<RawImage>();
                plate.transform.SetParent(filmCanvas.transform,false);
                plate.raycastTarget=false;
                plate.rectTransform.anchorMin=Vector2.zero;
                plate.rectTransform.anchorMax=Vector2.one;
                plate.rectTransform.sizeDelta=Vector2.zero;
                filmMaterial=new Material(Resources.Load<Shader>("ToyDash/CreatorLight"));
                plate.material=filmMaterial;
            }
            filmMaterial.SetVector("_Shot",new Vector4(t,view.aspect,approach,1-blend));
        }

        static float CreatorEase(float t) => Mathf.SmoothStep(0, 1, t);
        float CreatorSize => Mathf.Min(view.pixelWidth * .285f, view.pixelHeight * .19f);

        // A lightweight airborne pose hands off to a regular agent on contact.
        private sealed partial class Sheep
        {
            public bool FromCreator;
            public Vector3 CreatorSite, CreatorRun;
            public float CreatorRunUntil;
        }

        readonly HashSet<Sheep> creatorGroup = new();
        Vector3 rainCenter;
        float rainRadius;
        int CountRainVisitors()
        {
            if (!hasVisitors) return 0;
            int count=0;
            foreach (var animal in flock)
            {
                if (!animal.FromCreator) continue;
                if (animal.Follows || animal.NameTag || animal.Boosted) animal.FromCreator=false;
                else count++;
            }
            hasVisitors=count>0;
            return count;
        }
        bool hasVisitors;
        int rainLanded;
        int liveCursor;
        readonly Queue<Sheep> rainReserve = new();
        int rainPrepared;

        void PrepareRainAgents()
        {
            // Build the rigs while the camera is looking up. Inactive agents neither
            // participate in avoidance nor count towards the live flock until impact.
            int due = Mathf.CeilToInt(rainGoal * Mathf.Clamp01((creatorTime - .5f) / 6.8f));
            for (int budget = 5; budget > 0 && rainPrepared < due; budget--)
            {
                var animal = CreateSheep(rainSites[rainPrepared % rainSites.Count], false);
                animal.Agent.gameObject.SetActive(false);
                rainReserve.Enqueue(animal);
                rainPrepared++;
            }
        }

        void LandCreatorAnimal(int i,Transform body,Vector3 ground)
        {
            Sheep animal;
            if (rainReserve.Count > 0)
            {
                animal = rainReserve.Dequeue();
                animal.Agent.transform.position = ground;
                animal.PreviousPosition = ground;
                animal.Agent.gameObject.SetActive(true);
            }
            else
            {
                animal = CreateSheep(ground,false);
                rainPrepared++;
            }
            if (!animal.Agent.isOnNavMesh)
            {
                Destroy(animal.Agent.gameObject);
                return;
            }
            animal.Agent.transform.rotation=body.rotation;
            animal.FromCreator=true;
            animal.CreatorSite = ground;
            creatorGroup.Add(animal);
            SetParcelFrozen(animal, true);
            flock.Add(animal);
            hasVisitors=true;
            rainLanded++;
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
            creatorRain[i]=(null,ground,creatorRain[i].launch);
        }

        void RetireLiveRain()
        {
            int checks=Mathf.Min(flock.Count,48);
            while (checks-->0 && retireCredit>=1 && flock.Count>0)
            {
                liveCursor%=flock.Count;
                var sheep=flock[liveCursor++];
                if (!sheep.FromCreator || sheep.Follows || sheep==king || sheep.Boosted || sheep.NameTag ||
                    sheep.Trap!=null || sheep.HammerReserved || sheep.StarReserved || sheep.MagnetPull ||
                    sheep.BubbleBouncing || !sheep.Visual.gameObject.activeInHierarchy ||
                    driftingFlock.ContainsKey(sheep) || clawLocks.Contains(sheep)) continue;
                if (GeometryUtility.TestPlanesAABB(spawnViewPlanes,new Bounds(sheep.Visual.position,Vector3.one*3))) continue;
                RemoveGiftSheep(sheep);
                retireCredit--;
            }
        }
        readonly HashSet<Sheep> creatorLift = new();
        readonly List<(Transform body, Vector3 floor, float launch)> creatorRain = new();
        readonly List<Vector3> rainSites = new();
        Mesh rainWool;
        Material rainCoat;
        int rainStart, rainGoal, rainCursor;
        float retireCredit;
        bool rainNight;
        float RainFloor => roomFloorY ?? .15f;
        int FloorCount()
        {
            int n=0;
            foreach (var animal in flock)
                if (animal.Visual && animal.Visual.gameObject.activeInHierarchy &&
                    (animal.Agent ? animal.Agent.transform.position.y : animal.Visual.position.y) <= RainFloor+.6f) n++;
            return n;
        }

        void SelectCreatorFlock()
        {
            int index=0;
            foreach (var animal in flock)
            {
                if (!animal.Visual || !animal.Visual.gameObject.activeInHierarchy || animal.Follows ||
                    animal.Trap!=null || animal.MagnetPull || animal.BubbleBouncing ||
                    animal.Visual.position.y>RainFloor+.8f) continue;
                if (animal == king || animal.JumpDuration > 0 || animal.RestingOutside) continue;
                if (index++%3==1)
                {
                    creatorLift.Add(animal);
                    creatorGroup.Add(animal);
                    animal.CreatorSite = animal.Visual.position;
                }
            }
            rainLanded=0;
            rainPrepared=0;
            rainStart=creatorRain.Count;
            rainGoal=-1;
            retireCredit=0;
        }

        void PrepareRain()
        {
            rainNight=Round.Side==Polarity.Chase;
            int cap=rainNight ? SheepRound.ChaseSheepCount : DayPopulation;
            rainGoal=Mathf.Max(0,2*cap-FloorCount()-rainStart);
            rainSites.Clear();
            if (rainNight && !wolfMesh) LoadWolf();
            if (!rainNight && !rainWool)
            {
                foreach (var animal in flock)
                {
                    if (!animal.Model) continue;
                    if (animal.Model is SkinnedMeshRenderer skin)
                    {
                        rainWool=new Mesh { name="Creator wool" };
                        skin.BakeMesh(rainWool);
                    }
                    else if (animal.Model.TryGetComponent<MeshFilter>(out var filter))
                        rainWool=Instantiate(filter.sharedMesh);
                    if (!rainWool) continue;
                    rainCoat=wildModelMaterial ? wildModelMaterial : animal.Model.sharedMaterial;
                    break;
                }
                if (!rainWool) { rainGoal=0; return; }
            }
            // Keep both the lifted animals and new arrivals in the camera dive.
            int count = Mathf.Max(1, rainGoal + creatorLift.Count);
            rainRadius = Mathf.Clamp(Mathf.Sqrt(count) * (rainNight ? .39f : .29f), 3f, 8f);
            rainCenter = creatorLanding + Vector3.forward * Mathf.Max(10f, rainRadius + 4f);
            rainCenter.y = RainFloor;
            var nav = sheepPrefab ? new NavMeshQueryFilter {agentTypeID=sheepPrefab.agentTypeID,areaMask=sheepPrefab.areaMask} : default;
            if (sheepPrefab && NavMesh.SamplePosition(rainCenter, out var center, rainRadius, nav)
                && Mathf.Abs(center.position.y - RainFloor) < .45f) rainCenter = center.position;

            // Golden-angle order spreads consecutive impacts throughout the disc.
            for (int pass = 1; pass <= 4 && rainSites.Count < count; pass *= 2)
            {
                rainSites.Clear();
                for (int i = 0; i < count * pass && rainSites.Count < count; i++)
                {
                    float r = rainRadius * Mathf.Sqrt((i + .5f) / (count * pass));
                    float a = i * 2.399963f;
                    var point = rainCenter + new Vector3(Mathf.Cos(a)*r, 0, Mathf.Sin(a)*r);
                    if (sheepPrefab)
                    {
                        if (!NavMesh.SamplePosition(point,out var hit,.12f,nav) || Mathf.Abs(hit.position.y-RainFloor)>.45f ||
                            (hit.position-rainCenter).sqrMagnitude > rainRadius*rainRadius ||
                            Physics.Raycast(hit.position+Vector3.up*.45f,Vector3.up,11,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                        point = hit.position;
                    }
                    rainSites.Add(point);
                }
            }
            if (rainSites.Count == 0) { rainGoal = 0; return; }
            var rng = new System.Random(187);
            for (int i=rainSites.Count-1;i>0;i--)
            {
                int j=rng.Next(i+1);
                (rainSites[i],rainSites[j])=(rainSites[j],rainSites[i]);
            }
            int slot = rainGoal;
            foreach (var animal in creatorLift) animal.CreatorSite = rainSites[slot++ % rainSites.Count];
        }

        Mesh landingRing;
        Material landingLight;
        void DrawLanding(Vector3 point,float age)
        {
            if (age<0 || age>.52f) return;
            if (!landingRing)
            {
                landingRing=new Mesh { name="Creator impact" };
                landingRing.vertices=new[]{new Vector3(-1,0,-1),new Vector3(1,0,-1),new Vector3(1,0,1),new Vector3(-1,0,1)};
                landingRing.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
                landingRing.triangles=new[]{0,2,1,0,3,2};
                landingLight=new Material(Resources.Load<Shader>("ToyDash/CreatorImpact"));
            }
            float u=age/.52f;
            float size=.19f+.74f*u;
            var matrix=Matrix4x4.TRS(point+Vector3.up*.06f,Quaternion.identity,new Vector3(size,1-u,size));
            Graphics.DrawMesh(landingRing,matrix,landingLight,0,view,0,null,false,false);
        }

        void RainCreatorFlock()
        {
            if (creatorTime < (Application.isPlaying ? .5f : 4.6f)) return;
            if (rainGoal<0) PrepareRain();
            if (Application.isPlaying && rainSites.Count > 0) PrepareRainAgents();
            if (creatorTime<4.6f) return;
            int desired=Mathf.CeilToInt(rainGoal*Mathf.Clamp01((creatorTime-4.6f)/2.35f));
            while (creatorRain.Count-rainStart<desired)
            {
                int i=creatorRain.Count-rainStart;
                var point=rainSites[i%rainSites.Count];
                var obj=new GameObject("Creator rain",typeof(MeshFilter),typeof(MeshRenderer));
                obj.transform.SetParent(transform,false);
                var mesh=rainNight ? wolfMesh : rainWool;
                obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                var paint=obj.GetComponent<MeshRenderer>();
                paint.sharedMaterial=rainNight ? wolfMaterial : rainCoat;
                paint.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if (rainNight)
                {
                    float frame=WolfFrame(Running,i*.073f);
                    wolfPose.SetVector(WolfPoseId,new Vector4(frame,frame,1,0));
                    paint.SetPropertyBlock(wolfPose);
                }
                float scale=rainNight ? 1.65f * WolfModelScale : .46f * SheepModelScale / Mathf.Max(.001f,mesh.bounds.size.z);
                obj.transform.localScale=Vector3.one*scale;
                obj.transform.rotation=Quaternion.Euler(0,i*137.5f,0);
                if (!rainNight)
                    point-=obj.transform.TransformVector(new Vector3(mesh.bounds.center.x,mesh.bounds.min.y,mesh.bounds.center.z));
                obj.SetActive(false);
                creatorRain.Add((obj.transform,point,5.18f+1.87f*i/rainGoal));
            }
            for (int i=rainStart;i<creatorRain.Count;i++)
            {
                var drop=creatorRain[i];
                float age=creatorTime-drop.launch;
                if (rainNight || i%2==0) DrawLanding(drop.floor,age-.9f);
                if (!drop.body) continue;
                if (Application.isPlaying && age>=.9f)
                {
                    LandCreatorAnimal(i,drop.body,rainSites[(i-rainStart)%rainSites.Count]);
                    continue;
                }
                if (age<0) continue;
                if (!drop.body.gameObject.activeSelf) drop.body.gameObject.SetActive(true);
                float fall=Mathf.Clamp01(age/.9f);
                float bounce=Mathf.Clamp01((age-.9f)/.16f);
                drop.body.position=drop.floor+Vector3.up*(15*(1-fall*fall)+.10f*Mathf.Sin(Mathf.PI*bounce));
            }
        }

        void RetireCreatorRain(float dt)
        {
            if (!view || dt<=0 || (creatorRain.Count==0 && !hasVisitors)) return;
            retireCredit=Mathf.Min(4,retireCredit+dt*22);
            if (retireCredit<1) return;
            GeometryUtility.CalculateFrustumPlanes(view,spawnViewPlanes);
            if (Application.isPlaying) { RetireLiveRain(); return; }
            int checks=Mathf.Min(24,creatorRain.Count);
            while (checks-->0 && retireCredit>=1 && creatorRain.Count>0)
            {
                rainCursor%=creatorRain.Count;
                var drop=creatorRain[rainCursor];
                if (GeometryUtility.TestPlanesAABB(spawnViewPlanes,new Bounds(drop.floor,Vector3.one*2.5f)))
                { rainCursor++; continue; }
                DisposeCourierObject(drop.body.gameObject);
                int last=creatorRain.Count-1;
                creatorRain[rainCursor]=creatorRain[last];
                creatorRain.RemoveAt(last);
                retireCredit--;
            }
        }

        void ClearCreatorRain()
        {
            while (rainReserve.Count > 0)
            {
                var agent = rainReserve.Dequeue().Agent;
                if (agent) DisposeCourierObject(agent.gameObject);
            }
            foreach (var drop in creatorRain)
                if (drop.body) DisposeCourierObject(drop.body.gameObject);
            creatorRain.Clear();
            if (landingRing)
            {
                if (Application.isPlaying) { Destroy(landingRing); Destroy(landingLight); }
                else { DestroyImmediate(landingRing); DestroyImmediate(landingLight); }
            }
            landingRing=null;
            if (rainWool)
            {
                if (Application.isPlaying) Destroy(rainWool);
                else DestroyImmediate(rainWool);
            }
            rainWool=null;
        }

        void TickCreator()
        {
            if (!creatorActive)
            {
                if (Round.Status == RoundStatus.Playing && !SheepHud.CinematicPlaying)
                    RetireCreatorRain(Time.deltaTime);
                return;
            }
            if (creatorCanvas) creatorCanvas.enabled = !SheepHud.CinematicPlaying;
            if (filmCanvas) filmCanvas.enabled = !SheepHud.CinematicPlaying;
            if (SheepHud.CinematicPlaying) return;
            if (Round.Status != RoundStatus.Paused) creatorTime += Time.deltaTime;
            PoseCreator();
        }

        void PoseCreator()
        {
            if (!view || creatorTime >= 9.2f)
            {
                EndCreator(creatorTime >= 9.2f);
                return;
            }
            if (creatorStaged)
            {
                FrameCreator();
                if (ball && ball.gameObject.activeSelf && radius>0)
                {
                    savedBallPosition=ball.position;
                    savedBallScale=ball.localScale;
                    stagedBall=true;
                    float display=Mathf.Min(radius,.53f);
                    // UpdateRollingFlock already computed the normal contact point on this platform.
                    float handoff = CreatorEase((creatorTime-8.35f)/.8f);
                    ball.localScale*=Mathf.Lerp(display/radius,1,handoff);
                    var beside = creatorLanding+new Vector3(.37f+display,display,.06f);
                    ball.position=Vector3.Lerp(beside,savedBallPosition,handoff);
                }
            }
            RainCreatorFlock();
            foreach (var animal in creatorLift)
            {
                var body = animal.Visual;
                if (body && body.gameObject.activeInHierarchy)
                    creatorBodies.Add((body, body.localPosition, body.localScale, animal.CreatorSite));
            }
            float size = CreatorSize;
            float depth = 12.5f;
            float unit = 2 * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad / 2) / view.pixelHeight;
            for (int i = 0; i < creatorBodies.Count; i++)
            {
                var body = creatorBodies[i].body;
                float seed = Mathf.Repeat(i * .618034f, 1);
                float rise = CreatorEase((creatorTime - seed * .45f) / 1.25f);
                float gather = CreatorEase((creatorTime - 1.25f - seed * .4f) / 1.2f);
                float scatter = CreatorEase((creatorTime - 5.18f - seed * .63f) / .7f);
                float fall = Mathf.Clamp01((creatorTime - 5.88f - seed * 1.06f) / .96f);
                float angle = i * 2.399963f + creatorTime * .49f + 3.8f * gather;
                float orbit = CreatorEase((creatorTime - 2.35f) / .85f);
                float radiusFraction = Mathf.Sqrt((i + .5f) / creatorBodies.Count);
                float r = size * Mathf.Lerp(.68f * radiusFraction,1.10f+.31f*Mathf.Repeat(i*.137f,1),orbit);
                float centerY = view.pixelHeight * .715f;
                float spread = Mathf.Min(1.92f, view.pixelWidth*.34f/size);
                var ring = view.ScreenToWorldPoint(new Vector3(view.pixelWidth * .5f + r * Mathf.Cos(angle)*Mathf.Lerp(1,spread,orbit),
                    centerY + r * Mathf.Sin(angle)*Mathf.Lerp(1,.88f,orbit), depth + orbit * Mathf.Cos(angle)));
                if (creatorStaged)
                {
                    float factor=2*depth*Mathf.Tan(35*Mathf.Deg2Rad)/view.pixelHeight;
                    var v=new Vector3(r*Mathf.Cos(angle)*Mathf.Lerp(1,spread,orbit),view.pixelHeight*.215f+r*Mathf.Sin(angle)*Mathf.Lerp(1,.88f,orbit),0);
                    ring=SkyEye+SkyTilt*(v*factor+Vector3.forward*(depth+orbit*Mathf.Cos(angle)));
                }
                float spiral = i*2.399963f + rise*3.2f;
                var sky = view.ScreenToWorldPoint(new Vector3(view.pixelWidth * (.5f + .46f*Mathf.Cos(spiral)),
                    centerY + size*(.74f*Mathf.Sin(spiral)+.7f), depth + i % 6));
                var ground = body.position;
                var flight = Vector3.Lerp(Vector3.Lerp(ground, sky, rise), ring, gather);
                ground = creatorBodies[i].site;
                var rain = ground + Vector3.up * 13;
                body.position = Vector3.Lerp(Vector3.Lerp(flight, rain, scatter), ground, fall * fall);
                float depthPerModel = Round.Side == Polarity.Chase ? .72f : NormalSheepDepth;
                float scale = Mathf.Clamp(size * unit * 1.65f / Mathf.Sqrt(creatorBodies.Count + 1), .08f, .8f) / depthPerModel;
                body.localScale *= Mathf.Lerp(1, scale / Mathf.Max(.01f, body.lossyScale.y), gather * (1 - scatter));
            }
            UpdateCreatorPortrait();
        }

        Canvas creatorCanvas;
        CreatorMosaic mosaic;
        Text creatorLabel;
        RawImage skyPlate, leftWing, rightWing, sunSeal;
        Material skyMaterial;

        RawImage CreatorLayer(string layer,Texture texture)
        {
            var plane = new GameObject(layer,typeof(RectTransform)).AddComponent<RawImage>();
            plane.transform.SetParent(creatorCanvas.transform,false);
            plane.texture = texture;
            plane.raycastTarget = false;
            return plane;
        }

        void SpreadWing(RawImage wing,float side,float d,float unfold)
        {
            var rect = wing.rectTransform;
            rect.pivot = new Vector2(side<0 ? 1 : 0,.45f);
            rect.sizeDelta = new Vector2(Mathf.Min(view.pixelWidth*.48f,d*2.49f),d*2.78f);
            rect.anchoredPosition = mosaic.rectTransform.anchoredPosition - Vector2.up*d*.08f;
            float pitch = -48*(1-unfold) + 3*Mathf.Sin(creatorTime*3);
            rect.localRotation = Quaternion.Euler(0,0,pitch*side);
            wing.color = new Color(1,1,1,unfold);
        }

        void UpdateCreatorPortrait()
        {
            float t = CreatorEase((creatorTime - 1.7f) / 1.15f) * (1 - CreatorEase((creatorTime - 5.2f) / .8f));
            if (!creatorCanvas)
            {
                creatorCanvas = new GameObject("Creator", typeof(Canvas)).GetComponent<Canvas>();
                creatorCanvas.renderMode = RenderMode.WorldSpace;
                creatorCanvas.worldCamera = view;

                creatorCanvas.sortingOrder = 90;
                skyPlate = CreatorLayer("Heavenly light",Texture2D.whiteTexture);
                skyMaterial = new Material(Resources.Load<Shader>("ToyDash/CreatorHeavens"));
                skyPlate.material = skyMaterial;
                var wings = Resources.Load<Texture2D>("ToyDash/CreatorWings");
                leftWing = CreatorLayer("West",wings);
                leftWing.uvRect = new Rect(0,0,.5f,1);
                rightWing = CreatorLayer("East",wings);
                rightWing.uvRect = new Rect(.5f,0,.5f,1);
                mosaic = new GameObject("Mosaic", typeof(RectTransform)).AddComponent<CreatorMosaic>();
                mosaic.transform.SetParent(creatorCanvas.transform,false);
                mosaic.raycastTarget = false;
                sunSeal = CreatorLayer("Solar crown",Resources.Load<Texture2D>("ToyDash/CreatorCrown"));
                creatorLabel = new GameObject("Viewer", typeof(RectTransform)).AddComponent<Text>();
                creatorLabel.transform.SetParent(creatorCanvas.transform,false);
                creatorLabel.font = GameLanguage.Font ? GameLanguage.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                creatorLabel.supportRichText = false;
                creatorLabel.raycastTarget = false;
                creatorLabel.alignment = TextAnchor.MiddleCenter;
                creatorLabel.resizeTextForBestFit = true;
                creatorLabel.resizeTextMinSize = 9;
                creatorLabel.text = creatorName;
                var outline = creatorLabel.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.15f,.06f,.02f,.95f);
                outline.effectDistance = new Vector2(2,-2);
                if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            }
            creatorCanvas.enabled = true;
            float d = CreatorSize;
            mosaic.texture = creatorFace ? creatorFace : defaultViewerPortrait;
            float open = CreatorEase((creatorTime-1.85f)/1.02f)*(1-CreatorEase((creatorTime-5.26f)/.93f));
            float beat = 1+.075f*Mathf.Exp(-Mathf.Pow((creatorTime-2.85f)*5,2));
            float seal = d*beat;
            var skyRoot = (RectTransform)creatorCanvas.transform;
            var orientation = creatorStaged ? SkyTilt : view.transform.rotation;
            var eye = creatorStaged ? SkyEye : view.transform.position;
            skyRoot.SetPositionAndRotation(eye+orientation*Vector3.forward*SkyDistance,orientation);
            skyRoot.sizeDelta = new Vector2(view.pixelWidth,view.pixelHeight);
            skyRoot.localScale = Vector3.one*(2*SkyDistance*Mathf.Tan((creatorStaged?70:view.fieldOfView)*Mathf.Deg2Rad*.5f)/view.pixelHeight);
            skyPlate.rectTransform.sizeDelta = skyRoot.sizeDelta*5;
            skyPlate.uvRect=new Rect(-.75f,-.75f,2.5f,2.5f);
            skyPlate.rectTransform.localPosition = Vector3.forward*SkyDistance/skyRoot.localScale.x;
            skyMaterial.SetVector("_Stage",new Vector4(view.pixelWidth/d,view.pixelHeight/d,creatorTime,open));
            mosaic.rectTransform.sizeDelta = Vector2.one*seal;
            mosaic.rectTransform.anchoredPosition = Vector2.up * (view.pixelHeight*.215f);
            mosaic.Progress = t;
            SpreadWing(leftWing,-1,d,open);
            SpreadWing(rightWing,1,d,open);
            sunSeal.rectTransform.anchoredPosition = mosaic.rectTransform.anchoredPosition;
            sunSeal.rectTransform.sizeDelta = Vector2.one*seal*1.765f*(1+.36f*(1-open));
            sunSeal.color = new Color(1,1,1,open);
            creatorLabel.color = new Color(1,.94f,.69f,CreatorEase((t-.65f)/.35f));
            creatorLabel.resizeTextMaxSize = Mathf.Max(10,(int)(d*.41f));
            creatorLabel.rectTransform.sizeDelta = new Vector2(view.pixelWidth*1.8f,d*.58f);
            creatorLabel.rectTransform.localScale=Vector3.one*.5f;
            creatorLabel.rectTransform.anchoredPosition = mosaic.rectTransform.anchoredPosition - Vector2.up*d*(1.43f+.21f*(1-t));
        }

#if UNITY_EDITOR
        public float CreatorShotTime => creatorActive ? creatorTime : -1;
        public int CreatorLanded => rainLanded;
        public void CheckCreatorCluster()
        {
            foreach (var animal in creatorGroup)
            {
                if (!animal.Visual || (creatorTime < 8.1f && creatorLift.Contains(animal))) continue;
                var delta = Vector3.ProjectOnPlane(animal.Visual.position - rainCenter, Vector3.up);
                if (delta.magnitude > rainRadius + .1f || (animal.Visual.position - animal.CreatorSite).sqrMagnitude > .04f)
                    throw new System.Exception($"Creator drift at {creatorTime}: {animal.Visual.position} expected {animal.CreatorSite}, radius {rainRadius}");
            }
        }
        public void LabQueueCreatorWolf() => QueueNamedSheep("creator-check", "WolfCheck");
        public bool LabCreatorPursuit => flock.Exists(s => s.Pursuing || s.CloseAttacker);
        public bool LabCreatorWolfIdle => namedSheep.Count == 1 && namedSheep[0].Strike == 0 &&
            namedSheep[0].PursuitTime == 0 && namedSheep[0].DamageLeft == ToyGiftQueue.WolfPrice;
        public int MovingVisitors()
        {
            int n=0;
            foreach (var s in flock)
                if (s.FromCreator && s.Agent && s.Agent.isOnNavMesh && s.Agent.velocity.sqrMagnitude>.01f) n++;
            return n;
        }
        public void LabCheckCreator(Camera camera,string folder)
        {
            view = camera;
            var rt = RenderTexture.GetTemporary(960,540,24);
            var old = RenderTexture.active;
            var frame = new Texture2D(960,540,TextureFormat.RGB24,false);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35,-35,0);
            try
            {
                camera.targetTexture = rt;
                player = Object.FindFirstObjectByType<ThirdPersonMotor>();
                if (player)
                {
                    playerCapsule = player.GetComponent<CharacterController>();
                    player.transform.localScale *= PlayerBodyScale;
                    typeof(SelectedPlayerCharacter).GetMethod("ApplyToScene",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null,new object[]{player.gameObject.scene,UnityEngine.SceneManagement.LoadSceneMode.Single});
                    var rider = player.GetComponentInChildren<ShepherdAnimator>();
                    if (!rider) throw new System.Exception("Shepherdess missing");
                    typeof(ShepherdAnimator).GetMethod("Awake",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(rider,null);
                    var anim = rider.GetComponentInChildren<Animator>();
                    anim.Rebind();
                    anim.Play("Idle",0,0);
                    anim.Update(0);
                    rider.LookAtCreator();
                    Physics.SyncTransforms();
                    camera.transform.SetPositionAndRotation(new Vector3(1,5.8f,.65f),Quaternion.Euler(23,0,0));
                    light.enabled = false;
                }
                animatedSheepModel = sheepModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ToyDashSheep/Sheep_Fixed.prefab");
                var coat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(UnityEditor.AssetDatabase.GUIDToAssetPath("71401dfd7e2fdbd44a0b994d09272e77"));
                Round.TryStart(0);
                if (player)
                {
                    wildModelMaterial=coat;
                    Round.ApplyGiftSheep(32);
                    BuildShell();
                    float maximum=MaxRadiusInHeights*SelectedPlayerCharacter.ShepherdHeight*PlayerBodyScale*(BallScale/IslandScale);
                    radius=baseRadius=FlockRadius(Round.SheepCount,maximum);
                    LayoutFlockShell(Round.SheepCount,maximum,0,unitSize*.5f);
                }
                for (int i=0;i<300;i++)
                {
                    var ground = camera.ViewportToWorldPoint(new Vector3((i%20+.5f)/20,.04f+.04f*(i/20),12+i%4));
                    if (player) ground = new Vector3(((i*67%300)%25-12)*.81f+.48f*Mathf.Sin(i*4.32f),.24f,6.3f+(i*67%300)/25*1.12f+.48f*Mathf.Cos(i*1.09f));
                    var body = new GameObject("Visual").transform;
                    body.SetParent(transform,false);
                    body.position = ground;
                    body.rotation = Quaternion.Euler(0,i*137.51f,0);
                    var model = Instantiate(sheepModel,body,false).GetComponentInChildren<Renderer>();
                    model.sharedMaterial = coat;
                    var root = body.GetChild(0);
                    root.localScale *= NormalSheepDepth / model.bounds.size.z;
                    flock.Add(new Sheep { Visual=body, Model=model });
                }
                var start = flock[0].Visual.position;
                var guardian = new GameObject("Monument visibility check");
                guardian.transform.SetParent(transform, false);
                RegisterMonument(guardian);
                foreach (var side in new[]{Polarity.Catch,Polarity.Chase})
                {
                    if (player) camera.transform.SetPositionAndRotation(new Vector3(1,5.8f,.65f),Quaternion.Euler(23,0,0));
                    Round.EnterPhase(side);
                    int cap=side==Polarity.Catch ? SheepRound.WildSheepCount : SheepRound.ChaseSheepCount;
                    for (int j=0;j<flock.Count;j++) flock[j].Visual.gameObject.SetActive(j<cap);
                    SyncWolves();
                    var queue = new ToyGiftQueue();
                    if (!queue.Enqueue("CreatorDescends",1,"牧羊女 · Aurora_888",null)) throw new System.Exception("Creator route");
                    queue.DispatchNamed(1,(slot,name,url) => {
                        if (slot != ToyGiftQueue.CreatorSlot) throw new System.Exception("Wrong creator slot");
                        BeginCreator(name,url);
                    });
                    if (player && !creatorStaged) throw new System.Exception("Missing upper platform");
                    Vector3 platformPosition = player ? player.transform.position : default;
                    if (player && ball)
                        ball.position=creatorLanding+Vector3.up*radius+creatorVisual.forward*(radius+playerCapsule.bounds.extents.x);
                    bool record = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-creatorFrames") >= 0;
                    float[] samples = {.65f,2.35f,2.85f,4f,5.6f,7.1f,8.4f,9.18f,9.3f};
                    int frameCount = record ? 277 : samples.Length;
                    string prefix = side==Polarity.Catch?"creator-":"wolf-";
                    for (int index=0;index<frameCount;index++)
                    {
                        float time = record ? index/30f : samples[index];
                        RestoreCreator();
                        creatorTime = time;
                        PoseCreator();
                        if (guardian.activeSelf == creatorActive)
                            throw new System.Exception("Incorrect monument visibility at " + time);
                        Canvas.ForceUpdateCanvases();
                        camera.Render();
                        if (time==4 && ((player && !filmMaterial.shader.isSupported) || !skyMaterial.shader.isSupported || !leftWing.texture || !sunSeal.texture || !mosaic.texture || creatorLabel.cachedTextGenerator.characterCountVisible==0))
                            throw new System.Exception("Missing creator portrait or viewer");
                        RenderTexture.active = rt;
                        frame.ReadPixels(new Rect(0,0,960,540),0,0);
                        frame.Apply();
                        if (record)
                            System.IO.File.WriteAllBytes(folder+prefix+index.ToString("D4")+".jpg",frame.EncodeToJPG(95));
                        if (!record || time==4)
                            System.IO.File.WriteAllBytes(folder+prefix+Mathf.RoundToInt(time*100)+".png",frame.EncodeToPNG());
                    }
                    if (player && creatorRain.Count+FloorCount()!=cap*2) throw new System.Exception("Creator density mismatch "+creatorRain.Count+" / "+FloorCount());
                    camera.transform.SetPositionAndRotation(new Vector3(0,1,-3),Quaternion.identity);
                    RetireCreatorRain(.25f);
                    if (player && creatorRain.Count!=cap) throw new System.Exception("Removed visible rain");
                    camera.transform.rotation=Quaternion.Euler(0,180,0);
                    RetireCreatorRain(.25f);
                    if (player && (creatorRain.Count>=cap || creatorRain.Count==0)) throw new System.Exception("Rain retirement rate");
                    ClearCreatorRain();
                    camera.transform.rotation=Quaternion.identity;
                    if (creatorStaged || (player && (player.transform.position!=platformPosition || player.WatchingCreator || !ball || Vector3.Distance(ball.position,creatorLanding)>2f)) || creatorActive || flock[0].Visual.position != start || flock.Count!=300)
                        throw new System.Exception("Creator restoration failed");
                }
            }
            finally
            {
                EndCreator();
                ClearCreatorRain();
                if (shellMesh) DestroyImmediate(shellMesh);
                if (shellMaterial) DestroyImmediate(shellMaterial);
                flock.Clear();
                camera.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                DestroyImmediate(frame);
                DestroyImmediate(light.gameObject);
            }
        }
#endif
    }

    // Each patch follows a spiral from the flock to its final UV coordinates.
    internal sealed class CreatorMosaic : RawImage
    {
        float progress;
        public float Progress
        {
            set { if (progress != value) { progress=value; SetVerticesDirty(); } }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            const int rows=12, sectors=64;
            float diameter = rectTransform.rect.width;
            for (int i=0;i<rows*sectors;i++)
            {
                float angle = i*2.399963f + 1.4f*(1-progress);
                Vector2 origin = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*.64f;
                int first=mesh.currentVertCount;
                for (int j=0;j<4;j++)
                {
                    float theta = 2*Mathf.PI*(i%sectors+(j==1 || j==2 ? 1 : 0))/sectors;
                    float radius = (i/sectors+(j>=2 ? 1 : 0))*.5f/rows;
                    Vector2 uv = new Vector2(Mathf.Cos(theta),Mathf.Sin(theta))*radius;
                    Vector2 pos = Vector2.Lerp(origin,uv,progress)*diameter;
                    mesh.AddVert(pos,new Color(1,1,1,progress),uv+Vector2.one*.5f);
                }
                mesh.AddTriangle(first,first+1,first+2);
                mesh.AddTriangle(first,first+2,first+3);
            }
        }
    }
}
