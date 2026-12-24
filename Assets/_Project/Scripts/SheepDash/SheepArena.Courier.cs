using System.Collections.Generic;
using UnityEngine;
using static ToyDash.ToyGiftQueue;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        sealed class Courier
        {
            public Transform Body, Lamb, Left, Right, LeftArm, RightArm;
            public Vector3 Release;
            public readonly Transform[] Gloves=new Transform[2];
            public readonly Transform[] Forearms=new Transform[2];
            public bool Released;
            public float Start, Side;
            public string Url, Sender;
            public Texture Face;
        }

        readonly LinkedList<(string url, string sender)> courierQueue = new();
        readonly List<Courier> couriers = new();
        GameObject[] courierModels;
        float nextCourier, courierClock, lastCourierTick;
        float courierSide;

        static Transform CourierPart(Transform parent, Vector3 pos, Vector3 size, Color tint)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.GetComponent<Collider>().enabled = false;
            part.transform.SetParent(parent,false);
            part.transform.localPosition = pos;
            part.transform.localScale = size;
            var paint = new MaterialPropertyBlock();
            paint.SetColor("_Color",tint);
            paint.SetColor("_BaseColor",tint);
            var renderer = part.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.SetPropertyBlock(paint);
            return part.transform;
        }

        void BuildCourierBody(Courier c, bool articulated = false)
        {
            var ink = new Color(.15f,.09f,.17f);
            var skin = new Color(1,.74f,.51f);
            courierModels ??= Resources.LoadAll<GameObject>("ToyDash/Couriers");
            if (!articulated && courierModels.Length > 0)
                Instantiate(courierModels[Random.Range(0,courierModels.Length)],c.Body,false);
            else
            {
                var coat = Color.HSVToRGB(Random.value,.76f,.94f);
                var trim = new Color(1,.68f,.14f);
                CourierPart(c.Body,new(0,.66f,0),new(.49f,.14f,.46f),trim);
                CourierPart(c.Body,new(0,.44f,-.19f),new(.23f,.27f,.06f),Color.white);
                CourierPart(c.Body,new(0,.36f,-.23f),new(.25f,.13f,.05f),trim);
                CourierPart(c.Body,new(0,1f,-.19f),new(.69f,.08f,.41f),coat);
                CourierPart(c.Body,new(0,.8f,-.273f),new(.071f,.042f,.02f),ink);
                CourierPart(c.Body,new(0,.43f,0),new(.49f,.52f,.4f),coat);
                CourierPart(c.Body,new(0,.84f,0),new(.62f,.59f,.55f),skin);
                CourierPart(c.Body,new(0,1.04f,0),new(.69f,.32f,.62f),coat);
                CourierPart(c.Body,new(0,1.22f,0),Vector3.one*.17f,Color.white);
                foreach(int i in new[]{-1,1})
                {
                    CourierPart(c.Body,new(i*.12f,.84f,-.25f),new(.055f,.09f,.05f),ink);
                    CourierPart(c.Body,new(i*.19f,.81f,-.2f),new(.082f,.042f,.04f),new Color(1,.38f,.27f));
                    var arm=CourierPart(c.Body,Vector3.zero,Vector3.one,coat);
                    int j=i<0?0:1;
                    c.Forearms[j]=CourierPart(c.Body,Vector3.zero,Vector3.one,skin);
                    c.Gloves[j]=CourierPart(c.Body,Vector3.zero,new(.19f,.19f,.19f),trim);
                    if(i<0) c.LeftArm=arm; else c.RightArm=arm;
                    var foot = CourierPart(c.Body,new(i*.13f,.14f,0),new(.18f,.3f,.22f),ink);
                    if(i<0) c.Left=foot; else c.Right=foot;
                }
            }
        }

        Courier NewCourier((string url, string sender) gift)
        {
            courierSide = courierSide == 0 ? (Random.value < .5f ? -1 : 1) : -courierSide;
            var c = new Courier { Start = courierClock, Side = courierSide, Url = gift.url, Sender = gift.sender,
                Body = new GameObject("Sheep Courier").transform, Lamb = new GameObject("Parcel Lamb").transform };
            c.Body.SetParent(transform,false);
            c.Lamb.SetParent(transform,false);
            BuildCourierBody(c);
            var sheep=ShellPart(c.Lamb);
            sheep.localScale=Vector3.one*.84f;
            sheep.localRotation=Quaternion.Euler(0,c.Side*74,0);
            sheep.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            couriers.Add(c);
            RequestViewerPhoto(c.Url, texture =>
            {
                if (!couriers.Contains(c)) return;
                if (c.Face) Destroy(c.Face);
                c.Face = Instantiate(texture);
            });
            if (!c.Face) c.Face = ViewerInitial(c.Sender);
            return c;
        }

        // Stationary badges stay visible even during the off-screen run-in and the throw.
        static Rect CourierPortrait(float side,float w,float h,float size) =>
            new Rect((.5f+side*.40f)*w-size/2,.33f*h-size/2,size,size);

        void DrawCourierFaces()
        {
            if(!view || couriers.Count==0 || Event.current.type!=EventType.Repaint) return;
            if(!defaultViewerPortrait) defaultViewerPortrait=Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            float size=Mathf.Clamp(Screen.height*.082f,40,128);
            foreach(var c in couriers)
            {
                var rect=CourierPortrait(c.Side,Screen.width,Screen.height,size);
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,Color.white,0,size/2);
                GUI.DrawTexture(new Rect(rect.x+2,rect.y+2,size-4,size-4),c.Face?c.Face:defaultViewerPortrait,
                    ScaleMode.ScaleAndCrop,true,0,Color.white,0,size/2);
            }
        }

        static void DisposeCourierObject(UnityEngine.Object obj)
        {
            if(Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

#if UNITY_EDITOR
        public void LabCheckCouriers(Camera camera, string folder)
        {
            view=camera;
            feedbackAudio=new GiftAudioMix(gameObject);
            Round.TryStart(0);
            int before=Round.SheepCount;
            sheepModel=animatedSheepModel=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ToyDashSheep/kindSheep.fbx");
            wildModelMaterial=UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/ToyDashSheep/Sheep_Normal.mat");
            BuildShell();
            radius=baseRadius=.82f;
            LayoutFlockShell(62,0);
            courierSide=-1;
            QueueActionGift(StarSlot);
            QueueActionGift(StarSlot);
            var previous=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(960,540,24);
            var frame=new Texture2D(960,540,TextureFormat.RGB24,false);
            var light=new GameObject("Courier light").AddComponent<Light>();
            light.type=LightType.Directional;
            light.transform.rotation=Quaternion.Euler(35,-30,0);
            try
            {
                view.targetTexture=rt;
                flockCenter=view.ViewportToWorldPoint(new(.5f,.38f,4f));
                Vector3 release=default;
                bool capture=System.Environment.GetEnvironmentVariable("TOYDASH_COURIER_FRAMES")=="1";
                if(capture) System.IO.Directory.CreateDirectory(folder+"Courier/");
                for(int tick=0;tick<=180;tick++)
                {
                    actionTime=tick/60f;
                    palmSquash.SetPositionAndRotation(flockCenter-Vector3.up*radius,Quaternion.identity);
                    palmSquash.localScale=Vector3.one;
                    ball.position=flockCenter;
                    TickCouriers();
                    ApplyCourierSlam();
                    if(tick==54) release=couriers[0].Release;
                    int expected=tick<74 ? 0 : tick<125 ? 1 : 2;
                    if(Round.SheepCount!=before+expected || actionDone[StarSlot]!=expected)
                        throw new System.Exception("Courier count mismatch at "+tick);
                    if(tick>54 && tick<74 && couriers[0].Release!=release) throw new System.Exception("Release drift");
                    if(tick==77 && palmSquash.localScale.y>.68f || tick==85 && palmSquash.localScale.y<1.1f ||
                        tick==114 && palmSquash.localScale!=Vector3.one)
                        throw new System.Exception("Slam response mismatch at "+tick);
                    if(tick==54 && release.y<view.WorldToViewportPoint(ball.position+Vector3.up*radius).y+.09f)
                        throw new System.Exception("Courier released too low");
                    string shot=tick switch { 23=>"carry",45=>"lift",56=>"release",67=>"throw",72=>"landing",
                        74=>"contact",77=>"impact",81=>"scatter",85=>"rebound",94=>"wool",104=>"fade",_=>null };
                    if(tick==180 && slamFlash.gameObject.activeSelf)
                        throw new System.Exception("Courier particles still active");
                    bool saveFrame=capture && tick%2==0;
                    if(shot==null && !saveFrame) continue;
                    view.Render();
                    if(slamInk && UnityEditor.ShaderUtil.ShaderHasError(slamInk.shader))
                        throw new System.Exception("Courier impact shader did not compile");
                    RenderTexture.active=rt;
                    frame.ReadPixels(new Rect(0,0,960,540),0,0);
                    frame.Apply();
                    var png=frame.EncodeToPNG();
                    if(shot!=null) System.IO.File.WriteAllBytes(folder+shot+".png",png);
                    if(saveFrame) System.IO.File.WriteAllBytes(folder+"Courier/"+tick.ToString("D3")+".png",png);
                }
                CheckDiceRuns(folder,frame,rt);
                // The empty-flock dice probe leaves particles with a disposed material.
                feedbackBurst.Clear();
                ball.gameObject.SetActive(true);
                radius=baseRadius;
                palmSquash.localScale=Vector3.one;
                palmSquash.rotation=Quaternion.identity;
                ball.position=flockCenter;
                int burstStart=Round.SheepCount;
                float burstTime=lastCourierTick=actionTime;
                for(int i=0;i<100;i++) QueueActionGift(StarSlot,sender:i%2==0?"Amy":"Bo");
                for(int tick=1;tick<=60*50 && actionDone[StarSlot]<102;tick++)
                {
                    actionTime=burstTime+tick/60f;
                    TickCouriers();
                    if(couriers.Count>2 || (couriers.Count==2 && couriers[0].Side==couriers[1].Side))
                        throw new System.Exception("Courier overlap");
                    if(actionDone[StarSlot]>2 && tick<49) throw new System.Exception("Courier too fast");
                    if(tick==41)
                    {
                        view.Render();
                        RenderTexture.active=rt;
                        // Camera.Render excludes IMGUI. Preview the same textures and badge bounds.
                        GL.PushMatrix();
                        try
                        {
                            GL.LoadPixelMatrix(0,960,540,0);
                            if(couriers.Count!=2) throw new System.Exception("Missing courier");
                            foreach(var c in couriers)
                            {
                                if(!c.Face) throw new System.Exception("Missing courier badge");
                                Graphics.DrawTexture(CourierPortrait(c.Side,960,540,540*.082f),c.Face);
                            }
                        }
                        finally { GL.PopMatrix(); }
                        frame.ReadPixels(new Rect(0,0,960,540),0,0);
                        frame.Apply();
                        System.IO.File.WriteAllBytes(folder+"courier-burst.png",frame.EncodeToPNG());
                    }
                }
                if(Round.SheepCount!=burstStart+100 || actionDone[StarSlot]!=102 ||
                    actionWaiting[StarSlot]!=0 || courierQueue.Count!=0 || couriers.Count!=0)
                    throw new System.Exception("Courier backlog lost or delayed sheep");
                Debug.Log("Courier burst 100 delivered in "+(actionTime-burstTime)+" seconds");
            }
            finally
            {
                view.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                DisposeSlamFlash();
                if(shellMesh) DestroyImmediate(shellMesh);
                if(shellMaterial) DestroyImmediate(shellMaterial);
                wildModelMaterial=null;
                DestroyImmediate(frame);
                DestroyImmediate(light.gameObject);
            }
        }
#endif

        void RemoveCourier(Courier c)
        {
            if(c.Face) DisposeCourierObject(c.Face);
            if(c.Body) DisposeCourierObject(c.Body.gameObject);
            if(c.Lamb) DisposeCourierObject(c.Lamb.gameObject);
            couriers.Remove(c);
        }

        void ClearCouriers(bool reset)
        {
            nextCourier=courierClock=0;
            lastCourierTick=actionTime;
            slamTime=float.NegativeInfinity;
            if(slamFlash) slamFlash.gameObject.SetActive(false);
            if(reset) courierQueue.Clear();
            while(couriers.Count>0)
            {
                var c=couriers[^1];
                if(!reset) { courierQueue.AddFirst((c.Url,c.Sender)); actionWaiting[StarSlot]++; }
                RemoveCourier(c);
            }
        }

        static void Limb(Transform limb, Vector3 from, Vector3 to, float width)
        {
            limb.localPosition=(from+to)*.5f;
            limb.localRotation=Quaternion.FromToRotation(Vector3.up,to-from);
            limb.localScale=new(width,(to-from).magnitude+.075f,width);
        }

        static void AimCourierArm(Courier c, int index, Vector3 hold)
        {
            float side=index==0?-1:1;
            Vector3 shoulder=new(side*.21f,.57f,0);
            Vector3 hand=hold+new Vector3(side*.26f,-.13f,.04f);
            Vector3 elbow=(shoulder+hand)*.5f+new Vector3(side*.14f,-.075f,.055f);
            Limb(index==0?c.LeftArm:c.RightArm,shoulder,elbow,.18f);
            Limb(c.Forearms[index],elbow,hand,.135f);
            c.Gloves[index].localPosition=hand;
        }

        float slamTime=float.NegativeInfinity;
        Vector3 slamDirection;
        Transform slamFlash;
        Mesh slamParticles;
        Material slamInk;
        static readonly int SlamAge=Shader.PropertyToID("_Age");

        // Batch all layers in one mesh. UV2 identifies each particle in the shader.
        void BuildSlamFlash()
        {
            int[] counts={2,14,23,1,7,27};
            int total=0;
            foreach(int count in counts) total+=count;
            var vertices=new Vector3[total*4];
            var uv=new Vector2[vertices.Length];
            var ids=new Vector2[vertices.Length];
            var indices=new int[total*6];
            int n=0;
            for(int layer=0;layer<counts.Length;layer++)
            for(int j=0;j<counts[layer];j++,n++)
            {
                int v=n*4, k=n*6;
                for(int a=0;a<4;a++)
                {
                    uv[v+a]=new Vector2(a&1,a>>1);
                    vertices[v+a]=uv[v+a];
                    ids[v+a]=new Vector2(layer,j);
                }
                indices[k]=v; indices[k+1]=v+1; indices[k+2]=v+2;
                indices[k+3]=v+2; indices[k+4]=v+1; indices[k+5]=v+3;
            }
            slamParticles=new Mesh { name="Courier wool and sparks", vertices=vertices,
                uv=uv, uv2=ids, triangles=indices, bounds=new Bounds(Vector3.zero,Vector3.one*6) };
            slamInk=new Material(Resources.Load<Shader>("ToyDash/CourierImpact"));
            slamFlash=new GameObject("Wool impact",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            slamFlash.SetParent(transform,false);
            slamFlash.GetComponent<MeshFilter>().sharedMesh=slamParticles;
            var renderer=slamFlash.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=slamInk;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        void DisposeSlamFlash()
        {
            if(slamFlash) DisposeCourierObject(slamFlash.gameObject);
            if(slamInk) DisposeCourierObject(slamInk);
            if(slamParticles) DisposeCourierObject(slamParticles);
        }

        void SlamFlock(float side, Vector3 contact)
        {
            slamTime=actionTime;
            slamDirection=Vector3.ProjectOnPlane(-view.transform.right*side,Vector3.up).normalized;
            feedbackAudio.PlayOneShot(hitSound,.85f,2,.63f);
            if(!slamFlash) BuildSlamFlash();
            slamFlash.gameObject.SetActive(true);
            slamFlash.SetPositionAndRotation(contact,view.transform.rotation);
            slamFlash.localScale=Vector3.one*Mathf.Max(unitSize*1.08f,radius*.94f);
            slamInk.SetFloat(SlamAge,0);
        }

        void AnimateSlamFlash()
        {
            if(!slamFlash || !slamFlash.gameObject.activeSelf) return;
            float age=actionTime-slamTime;
            if(age>=.83f || !view) { slamFlash.gameObject.SetActive(false); return; }
            slamFlash.rotation=view.transform.rotation;
            slamInk.SetFloat(SlamAge,age);
        }

        // The squash pivot is at ground level. Leave the physics probe and roll angle alone.
        void ApplyCourierSlam()
        {
            float age=actionTime-slamTime;
            if(age<0 || age>=.55f) return;
            float pulse=age<.055f ? Mathf.SmoothStep(.52f,1,age/.055f)
                : Mathf.Cos((age-.055f)*24)*Mathf.Exp(-7*(age-.055f))*Mathf.SmoothStep(1,0,(age-.39f)/.16f);
            float height=1-.39f*pulse;
            float width=1/Mathf.Sqrt(height);
            palmSquash.localScale=Vector3.Scale(palmSquash.localScale,new Vector3(width,height,width));
            palmSquash.rotation=Quaternion.AngleAxis(12*pulse,Vector3.Cross(Vector3.up,slamDirection))*palmSquash.rotation;
            // Follow the compression only. Debris keeps its launch point as the ball springs back.
            if(age<.066f && slamFlash && slamFlash.gameObject.activeSelf)
                slamFlash.position=ball.position+Vector3.up*(radius*height*.94f)-view.transform.forward*(radius*.52f);
        }

        void TickCouriers()
        {
            AnimateSlamFlash();
            if(!view) return;
            if(!ball && sheepModel && wildModelMaterial) BuildShell();
            if(!shellMesh) return;
            // A shared animation clock preserves release/impact order as the backlog changes.
            // Alternate left/right at least .65 animation seconds apart (flight ends at 1.23).
            float dt=Mathf.Max(0,actionTime-lastCourierTick);
            lastCourierTick=actionTime;
            int waiting=courierQueue.Count;
            float speed=waiting>=24 ? 3.5f : waiting>=10 ? 2.5f : waiting>=3 ? 1.6f : 1f;
            // Keep 0.65 seconds of each 1.23-second delivery at normal duration.
            // Even at 3.5x the two alternating lanes show each sender for at least 0.81s.
            courierClock+=dt*(speed==1f ? 1f : 1.23f/(.65f+.58f/speed));
            if(!HoldFieldStarts && waiting>0 && courierClock>=nextCourier)
            {
                NewCourier(courierQueue.First.Value);
                courierQueue.RemoveFirst();
                actionWaiting[StarSlot]--;
                nextCourier=courierClock+(waiting>=3 ? .65f : .85f);
            }
            for(int i=couriers.Count-1;i>=0;i--)
            {
                var c=couriers[i];
                float t=courierClock-c.Start;
                float run=Mathf.SmoothStep(0,1,t/.45f)-Mathf.SmoothStep(0,1,(t-1.06f)/.31f);
                float crouch=Mathf.SmoothStep(0,1,(t-.32f)/.16f)-Mathf.SmoothStep(0,1,(t-.48f)/.13f);
                float lift=Mathf.SmoothStep(0,1,(t-.44f)/.24f);
                float swing=Mathf.SmoothStep(0,1,(t-.82f)/.18f);
                float recover=Mathf.SmoothStep(0,1,(t-1.02f)/.24f);
                float airborne=Mathf.Clamp01((t-.48f)/.72f);
                float jump=4*airborne*(1-airborne);
                float step=Mathf.Sin(t*24)*(1-lift+recover);
                float lean=(16*crouch-29*lift+84*swing-55*recover)*c.Side;
                float depth=view.nearClipPlane+.75f;
                var rotation=view.transform.rotation;
                float scale=Vector3.Distance(view.ViewportToWorldPoint(new(0,.175f,depth)),view.ViewportToWorldPoint(new(0,0,depth)));
                float x=.5f+c.Side*(Mathf.Lerp(.74f,.32f,run)-.077f*jump);
                float y=.255f+.016f*Mathf.Abs(step)+.25f*jump-.035f*crouch;
                c.Body.position=view.ViewportToWorldPoint(new(x,y,depth));
                c.Body.rotation=rotation*Quaternion.Euler(0,0,step*6+lean)*Quaternion.Euler(0,c.Side*(44+28*lift),0);
                c.Body.localScale=Vector3.Scale(Vector3.one*scale,new Vector3(1,1-.22f*crouch,1));
                if(c.Left)
                {
                    c.Left.localRotation=Quaternion.Euler(step*50+50*jump,0,-18*jump);
                    c.Right.localRotation=Quaternion.Euler(-step*50-36*jump,0,18*jump);
                }
                Vector3 hold=Vector3.Lerp(new(0,.54f,-.53f),new(0,1.7f,-.08f),lift);
                hold=Vector3.Lerp(hold,new(0,.98f,-1.04f),swing);
                hold.z-=.44f*Mathf.Sin(Mathf.PI*lift);
                hold=Vector3.Lerp(hold,new(0,.4f,-.3f),recover);
                if(c.LeftArm)
                {
                    AimCourierArm(c,0,hold);
                    AimCourierArm(c,1,hold);
                }
                const float releaseAt=.90f, impactAt=1.23f;
                float flight=Mathf.Clamp01((t-releaseAt)/(impactAt-releaseAt));
                if(!c.Released)
                {
                    c.Release=view.WorldToViewportPoint(c.Body.TransformPoint(hold));
                    c.Released=t>=releaseAt;
                }
                var normal=(Vector3.up+view.transform.right*(.28f*c.Side)-view.transform.forward*.28f).normalized;
                var contact=radius>0 ? ball.position+normal*radius*.9f : playerCapsule.bounds.center;
                var target=view.WorldToViewportPoint(contact);
                target.z=Mathf.Max(depth,target.z);
                float progress=flight*(.68f+.32f*flight);
                var pos=Vector3.Lerp(c.Release,target,progress);
                pos.y=Mathf.Lerp(c.Release.y,target.y,flight*(.24f+.76f*flight));
                c.Lamb.position=view.ViewportToWorldPoint(pos);
                c.Lamb.rotation=rotation*Quaternion.Euler(0,0,c.Side*(-18*lift+28*swing+48*flight));
                float perspective=view.orthographic ? 1 : pos.z/depth;
                float size=Mathf.Lerp(scale*perspective,unitSize,progress*progress);
                c.Lamb.localScale=Vector3.one*size;
                if(flight<1) continue;
                SlamFlock(c.Side,contact);
                int before=Round.SheepCount;
                LiveMetrics.Current?.Started(StarSlot);
                Round.ApplyGiftDelta(StarSlot, 1);
                actionDone[StarSlot]++;
                GiftStarted?.Invoke(StarSlot,1);
                GiftCue(StarSlot);
                LiveMetrics.Current?.Done(StarSlot,points:Round.SheepCount-before);
                RemoveCourier(c);
            }
        }
    }
}
