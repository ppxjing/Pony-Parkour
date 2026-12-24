using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static ToyDash.RumblingConfig;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        sealed class Marcher
        {
            public Transform body, hips, leftFoot, rightFoot;
            public AnimationClip walk;
            public float x, delay, exit, phase;
            public CapsuleCollider contact;
            public Transform leftToe, rightToe;
            public bool tracked, touching;
            public readonly Vector3[] previous = new Vector3[8];
            public Transform plantedFoot;
            public Vector3 rest;
        }
        readonly List<Marcher> marchers = new();
        internal float MarchOverview => orbit ? orbit.MarchWide : 0;
        Transform marchFrame;
        Mesh marchHorizon;
        Transform marchHead;
#if UNITY_EDITOR
        public int LabMarchBallOnlyHits { get; private set; }
        public bool LabMarchActive => marchFrame;
        public bool LabVisibleWolf => flock.Exists(s => s.Wolf && s.Wolf.enabled && s.Wolf.gameObject.activeInHierarchy)
            || namedSheep.Exists(s => s.Visual.gameObject.activeInHierarchy || (s.Plate && s.Plate.gameObject.activeInHierarchy));
#endif
        float marchAdvance, nextRecoil;
        Vector3 previousBallCenter, previousPlayerCenter, priorMarchFeet;
        bool hadMarchBall;
        ParticleSystem marchFire;

        // The playable meadow occupies only the centre of the Terrain. Continue the
        // elevation at its rim under the ranks waiting outside the map.
        float MarchFloor(Vector3 p)
        {
            if (!meadow) return ChargeFloor(p);
            var origin = meadow.GetPosition();
            var extent = meadow.terrainData.size;
            p.x = Mathf.Clamp(p.x,origin.x,origin.x+extent.x-.01f);
            p.z = Mathf.Clamp(p.z,origin.z,origin.z+extent.z-.01f);
            return ChargeFloor(p);
        }

        void BuildMarchHorizon()
        {
            const int n=201;
            var points=new Vector3[n*n];
            var colors=new Color32[n*n];
            var triangles=new int[(n-1)*(n-1)*6];
            int index=0;
            for (int j=0;j<n;j++)
            for (int i=0;i<n;i++)
            {
                int k=j*n+i;
                float X(int c)
                {
                    float u=(c-100)*.01f;
                    return u*(250+700*u*u);
                }
                var p=new Vector3(X(i),0,X(j));
                var world=marchFrame.TransformPoint(p);
                var offset=world-roomBounds.center;
                float edge=Mathf.Max(Mathf.Abs(offset.x)-roomBounds.extents.x,Mathf.Abs(offset.z)-roomBounds.extents.z);
                float outer=Mathf.SmoothStep(0,1,(p.magnitude-500)/180);
                p.y=MarchFloor(world)-marchFrame.position.y+.55f+outer*55*Mathf.PerlinNoise(i*.08f,j*.08f);
                points[k]=p;
                colors[k]=new Color32(255,255,255,(byte)(255*Mathf.SmoothStep(0,1,(edge-4)/14)));
                if(i==n-1 || j==n-1) continue;
                triangles[index++]=k; triangles[index++]=k+n; triangles[index++]=k+1;
                triangles[index++]=k+1; triangles[index++]=k+n; triangles[index++]=k+n+1;
            }
            marchHorizon=new Mesh { name="March terrain extension", vertices=points, colors32=colors, triangles=triangles };
            var horizon=new GameObject("March landscape",typeof(MeshFilter),typeof(MeshRenderer));
            horizon.transform.SetParent(trailRoot,false);
            horizon.GetComponent<MeshFilter>().sharedMesh=marchHorizon;
            var renderer=horizon.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial=mudPaint;
        }
        bool marchRuins;
        float marchDepth, marchDuration, marchWidth, marchWall, marchFarClip;
        int marchBeat, marchHits, pendingRows, hitRows;
        bool burntField;
        float previousMarchZ, nextMarchPulse;
        internal int MarchLoss { get; private set; }
        internal float MarchLossAge => marchFrame ? FootClock-lastMarchLoss : float.PositiveInfinity;
        float lastMarchLoss;
        readonly HashSet<Sheep> marchProtected = new();
        internal bool MarchAllows(int slot) => marchFrame && (slot is 7 or 8 or
            ToyGiftQueue.DaySlot or ToyGiftQueue.NightSlot or ToyGiftQueue.PalmSlot or
            ToyGiftQueue.BananaSlot or ToyGiftQueue.GainSpin or ToyGiftQueue.LossSpin);

        void BeginMarch(GiftEffect gift)
        {
            if (trailRoot) RestoreTrail();
            if (toySeated) LeaveToyStation();
            Round.EnterPhase(Polarity.Chase);
            gift.Root = marchFrame = GiftRoot("Earthshaker");
            ResetKing();
            SetGiftWolvesVisible(false);
            var facing = -ViewForward();
            var heading = Mathf.Abs(facing.x)>Mathf.Abs(facing.z)
                ? Vector3.right*Mathf.Sign(facing.x) : Vector3.forward*Mathf.Sign(facing.z);
            var terrain = Terrain.activeTerrain;
            var bounds = roomBounds;
            if (terrain && terrain.terrainData)
            {
                var size = terrain.terrainData.size;
                bounds = new Bounds(terrain.GetPosition()+size*.5f,size);
            }
            var center = bounds.center;
#if UNITY_EDITOR
            Debug.Log($"Earthshaker terrain {bounds} heading={heading}");
#endif
            center.y = roomFloorY ?? gift.Origin.y;
            marchFrame.SetPositionAndRotation(center,Quaternion.LookRotation(heading));
            marchFrame.localScale = Vector3.one;
            float Span(Vector3 axis) => Mathf.Abs(axis.x)*bounds.size.x + Mathf.Abs(axis.z)*bounds.size.z;
            marchDepth = Mathf.Max(20,Span(heading)*.5f);
            marchWidth = Mathf.Max(40,Span(marchFrame.right));
            chargeSpacing = marchWidth / (ChargeSize * ChargeScale);
            MeasureCharge();
            marchRuins = true;
            chargeFrom = chargeTo = ChargeStart;
            PrepareTrail();
            BuildMarchHorizon();
            BeginMarchWaves();
            marchDuration = (marchDepth + chargeEnd + (Rows-1)*RowGap + (Columns-1)*ExitSpacing)/Speed;
            marchWall = marchFrame.InverseTransformPoint(roomBounds.center).z -
                Mathf.Abs(heading.x)*roomBounds.extents.x - Mathf.Abs(heading.z)*roomBounds.extents.z;
            marchAdvance = Mathf.Max(0,marchDepth+marchWall)*ApproachTrim;
            marchDuration -= marchAdvance/Speed;
            nextRecoil = 0;
            hadMarchBall = false;
            priorMarchFeet = player.FootPosition;
            marchFire = CreateEmberTrail(trailRoot);
            marchFarClip = view.farClipPlane;
            view.farClipPlane = Mathf.Max(marchFarClip, marchWidth*1.6f);
            var prefab = Resources.Load<GameObject>(Model);
            for (int row=0; row<Rows; row++)
            for (int col=0; col<Columns; col++)
            {
                var body = Instantiate(prefab,marchFrame).transform;
                var anim = body.GetComponent<Animation>();
                anim.enabled = false;
                var hips = body.Find("Armature/Hips");
                float scale = Height / SourceHeight;
                body.localScale = Vector3.one*scale;
                body.localRotation = Quaternion.identity;
                var skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.localBounds = new Bounds(Vector3.up,Vector3.one*6);
                var block = new MaterialPropertyBlock();
                block.SetColor("_Color",new Color(.54f,.62f,.68f));
                skin.SetPropertyBlock(block);
                if (row==0 && col==Columns/2)
                    foreach (var bone in hips.GetComponentsInChildren<Transform>())
                        if (bone.name=="Head") { marchHead=bone; break; }
                var contact = body.gameObject.AddComponent<CapsuleCollider>();
                contact.isTrigger = true;
                contact.radius = ContactRadius/scale;
                contact.height = Height*.62f/scale;
                contact.center = Vector3.up*contact.height*.5f;
                float phase = (Mathf.Repeat((row*Columns+col)*.618034f,1)*2-1)*StepJitter;
                marchers.Add(new Marcher {
                    contact=contact, phase=phase,
                    body=body, hips=hips, rest=hips.localPosition, walk=anim.clip,
                    x=((col+.25f+.5f*(row%2))/Columns-.5f)*marchWidth,
                    delay=row*RowGap, exit=chargeEnd+((col*7+row*5)%Columns)*ExitSpacing,
                    leftToe=hips.Find("LeftUpLeg/LeftLeg/LeftFoot/LeftToeBase"),
                    rightToe=hips.Find("RightUpLeg/RightLeg/RightFoot/RightToeBase"),
                    leftFoot=hips.Find("LeftUpLeg/LeftLeg/LeftFoot"), rightFoot=hips.Find("RightUpLeg/RightLeg/RightFoot")
                });
            }
            FootSender = gift.Name;
            FootAvatar = gift.Avatar;
            FootCombo = 0;
            marchBeat = pendingRows = 0;
            // Interrupted marches may resume next round. Never charge a rank twice.
            if (gift.MarchBudget==0) gift.MarchBudget=Random.Range(MinLoss,MaxLoss+1);
            marchHits=Mathf.Clamp(gift.PaidStomps,0,Hits);
            MarchLoss=0;
            nextMarchPulse=0;
            hitRows=(1<<marchHits)-1;
            previousMarchZ = marchFrame.InverseTransformPoint(player.FootPosition).z + marchDepth - marchAdvance;
            burntField = false;
            marchProtected.Clear();
#if UNITY_EDITOR
            LabFootContacts = LabFootScoreDelta = LabMarchBallOnlyHits = 0;
#endif
        }

        void TickMarch(GiftEffect gift, Vector3 feet)
        {
            float time = FootClock = Mathf.Min(marchDuration,gift.Age);
            float blend = Mathf.SmoothStep(0,1,Mathf.Min(time,marchDuration-time)/.6f);
            if (feedbackAudio != null) feedbackAudio.FootHush = blend;
            float distance = Speed*time;
            float front = distance-marchDepth+marchAdvance;
            int step = Mathf.FloorToInt(time/StepSeconds);
            bool impact = step>marchBeat;
            var playerBounds = playerCapsule.bounds;
            bool hasBall = HasContactBall && radius>0;
            // RollingFlock is posed later in LateUpdate. Include this frame's motor travel.
            Vector3 center = hasBall ? ball.position+(feet-priorMarchFeet) : feet;
            float deepest = 0;
            Vector3 separation = Vector3.zero;
            float relative = marchFrame.InverseTransformPoint(feet).z-front;
            for (int foot=0; foot<Hits; foot++)
            {
                int bit = 1<<foot;
                if ((hitRows & bit)!=0) continue;
                // Adjacent lanes share the shock front. Sweep between frames to catch fast crossings.
                // Leading and trailing footfalls are half a stride apart.
                float offset=(foot-.5f)*Speed*StepSeconds;
                float gap = relative+offset;
                if (Mathf.Abs(gap)<Speed*StepSeconds*.5f || gap*(previousMarchZ+offset)<=0)
                    pendingRows |= bit;
            }
            previousMarchZ=relative;
            chargeFrom = chargeTo;
            chargeTo = Mathf.Min(front,chargeEnd);
            if (chargeTo>chargeFrom)
            {
                Trample();
                if (chargeTo>=marchWall) SweepWildlife();
                if (chargeTo>=2*marchFrame.InverseTransformPoint(roomBounds.center).z-marchWall)
                    burntField=true;
            }
            float nearest = float.PositiveInfinity;
            sprayClock -= Time.deltaTime;
            bool smoke = sprayClock<=0;
            if (smoke) sprayClock=.11f;
            foreach (var giant in marchers)
            {
                var body = giant.body;
                float z = front-giant.delay;
                if (!body.gameObject.activeSelf) continue;
                if (z>=giant.exit || time>=marchDuration)
                {
                    body.gameObject.SetActive(false);
                    continue;
                }
                var point = marchFrame.TransformPoint(giant.x,0,z);
                point.y = MarchFloor(point);
                float cycles = (time+giant.phase)/(2*StepSeconds);
                giant.walk.SampleAnimation(body.gameObject,Mathf.Repeat(cycles,1)*giant.walk.length);
                var hips = giant.hips.localPosition;
                // Cancel horizontal clip travel so the wave has a single authoritative trajectory.
                giant.hips.localPosition = new Vector3(hips.x,giant.rest.y,hips.z);
                body.position = point;
                body.position += Vector3.up * (point.y + body.localScale.x*.21f -
                    Mathf.Min(giant.leftFoot.position.y, giant.rightFoot.position.y));
                // The lower foot supports the rig. Emit once on actual weight transfer.
                var planted = giant.leftFoot.position.y<giant.rightFoot.position.y ? giant.leftFoot : giant.rightFoot;
                bool landed = giant.plantedFoot && planted!=giant.plantedFoot;
                giant.plantedFoot=planted;
                if (z < -marchDepth) continue;
                float range = (feet-point).sqrMagnitude;
                if (impact) nearest = Mathf.Min(nearest,Mathf.Sqrt(range));
                if (landed && (range<waveRangeSq || (front<marchWall && z>=front-RowGap*2)))
                {
                    var toe = planted==giant.leftFoot ? giant.leftToe : giant.rightToe;
                    var landing = toe ? (planted.position+toe.position)*.5f : planted.position;
                    landing.y = MarchFloor(landing);
                    StartMarchWave(landing,time,range<DustRange*DustRange);
                }
                if (range > DustRange*DustRange) { giant.touching=giant.tracked=false; continue; }
                ResolveMarchContact(giant,playerBounds,hasBall,center,time,ref deepest,ref separation);
                if (smoke) MarchDust(point,false);
            }
            TickMarchWaves(time,feet,hasBall,center);
            // Triggers alone do not separate overlapping meshes. Sweep the motor out
            // of the deepest overlap, respecting the arena walls even during cooldown.
            if (deepest>0 && playerCapsule.enabled)
            {
                playerCapsule.Move(separation);
                center+=player.FootPosition-feet;
            }
            priorMarchFeet=player.FootPosition;
            previousPlayerCenter=playerCapsule.bounds.center;
            previousBallCenter=center;
            hadMarchBall=hasBall;
            MarchCamera(front);
            if (smoke) MarchWake(feet,relative);
            FootPulse = Mathf.MoveTowards(FootPulse,0,Time.deltaTime*4);
            if (impact)
            {
                marchBeat=step;
                FootPulse = Mathf.Lerp(1,.45f,Mathf.InverseLerp(8,165,nearest));
                if (orbit) orbit.ShakeForOwnerFoot(FootPulse*.65f);
                if (feedbackAudio!=null) feedbackAudio.PlayOneShot(feedbackAudio.Stomp,.16f+.34f*FootPulse,2,.72f);
            }
            FootDusk = new Vector4(Round.Side==Polarity.Chase ? blend : 0,FootPulse*.32f,.55f,time);
            if (impact && pendingRows!=0)
            {
                int bit=pendingRows & -pendingRows;
                pendingRows &= ~bit;
                hitRows |= bit;
                // Direct contacts and pressure waves launch independently of the score.
                if (gift.MarchPulses==marchHits*PulsesPerHit) nextMarchPulse=time;
                gift.PaidStomps = FootCombo = ++marchHits;
                OwnerFootImpact?.Invoke(marchHits,Vector3.zero,
                    ToyGiftQueue.OwnerPrice*marchHits/Hits-ToyGiftQueue.OwnerPrice*(marchHits-1)/Hits,gift.Name,gift.Avatar);
#if UNITY_EDITOR
                LabFootContacts++;
                Debug.Log($"March hit {marchHits} at {time}, budget={gift.MarchBudget}");
#endif
            }
            // Integer differences distribute the exact rolled total even across dropped frames.
            while (gift.MarchPulses < marchHits*PulsesPerHit && (time>=nextMarchPulse || time>=marchDuration))
            {
                int n=++gift.MarchPulses;
                const int total=Hits*PulsesPerHit;
                int amount=gift.MarchBudget*n/total-gift.MarchBudget*(n-1)/total;
                nextMarchPulse+=PulseSeconds;
                int before=Round.SheepCount;
                Round.PenalizeGiftHit(amount);
                int lost=Mathf.Max(0,before-Round.SheepCount);
                if (lost==0) continue;
                animatedLoss+=lost;
                MarchLoss=lost;
                lastMarchLoss=time;
                SpawnFlockDrops(Mathf.Min(lost,n%PulsesPerHit==1 ? 20 : 5),march:true);
#if UNITY_EDITOR
                LabFootScoreDelta-=lost;
#endif
            }
            if (time<marchDuration) return;
            gift.Applied = true;
            spectacleDone[19]++;
            GiantGiftLanded?.Invoke(19,gift.Name,gift.Avatar);
        }

        static Vector3 NearestMarchPoint(Vector3 a, Vector3 b)
        {
            var line=b-a;
            return a+line*Mathf.Clamp01(-Vector3.Dot(a,line)/Mathf.Max(.00001f,line.sqrMagnitude));
        }

        // Sweep in relative space so a fast foot and a moving ball cannot swap sides
        // between samples. Interpolate both segment endpoints for swinging limbs.
        static bool MarchSweep(Vector3 a,Vector3 b,Vector3 oldA,Vector3 oldB,float reach,out Vector3 offset)
        {
            offset=NearestMarchPoint(a,b);
            if (offset.sqrMagnitude<=reach*reach) return true;
            int slices=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a-oldA).magnitude,(b-oldB).magnitude)/reach),1,24);
            for (int i=1;i<slices;i++)
            {
                float u=(float)i/slices;
                if (NearestMarchPoint(Vector3.Lerp(oldA,a,u),Vector3.Lerp(oldB,b,u)).sqrMagnitude<=reach*reach)
                    return true;
            }
            return false;
        }

        void ResolveMarchContact(Marcher g,Bounds playerBox,bool hasBall,Vector3 center,float time,
            ref float deepest,ref Vector3 separation)
        {
            var old=g.previous;
            var hero=playerBox.center;
            bool ballHit=false,heroHit=false;
            Vector3 away=Vector3.zero;
            float depth=0;
            void Segment(int i,int j,Vector3 a,Vector3 b,float thickness)
            {
                void Test(Vector3 target,Vector3 last,float reach,bool tracked,ref bool hit)
                {
                    if (!MarchSweep(a-target,b-target,tracked?old[i]-last:a-target,
                        tracked?old[j]-last:b-target,reach,out var offset)) return;
                    hit=true;
                    float overlap=reach-offset.magnitude;
                    if (overlap<=depth) return;
                    depth=overlap;
                    away=-Vector3.ProjectOnPlane(offset,Vector3.up).normalized;
                }
                if (hasBall) Test(center,previousBallCenter,thickness+radius+.22f,g.tracked && hadMarchBall,ref ballHit);
                Test(hero,previousPlayerCenter,thickness+playerBox.extents.y,g.tracked,ref heroHit);
                old[i]=a;
            }
            var basePoint=g.body.TransformPoint(g.contact.center);
            var half=Vector3.up*((g.contact.height*.5f-g.contact.radius)*g.body.lossyScale.y);
            Segment(0,1,basePoint-half,basePoint+half,ContactRadius);
            old[1]=basePoint+half;
            void Leg(int k,Transform ankle,Transform toe)
            {
                var tip=toe ? toe.position : ankle.position+marchFrame.forward*3;
                Segment(k,k+1,ankle.parent.position,ankle.position,FootRadius);
                Segment(k+1,k+2,ankle.position,tip,FootRadius);
                old[k+2]=tip;
            }
            Leg(2,g.leftFoot,g.leftToe);
            Leg(5,g.rightFoot,g.rightToe);
            g.tracked=true;
            bool entry=!g.touching && (heroHit || ballHit);
            g.touching=heroHit || ballHit;
            if (!g.touching) return;

            var side=marchFrame.right;
            var forward=marchFrame.forward;
            float lateral=Vector3.Dot(away,side);
            if (Mathf.Abs(lateral)<.2f) lateral=Vector3.Dot(hero-g.body.position,side);
            float room=Vector3.Dot(roomBounds.center-hero,side);
            if (Mathf.Abs(room)>marchWall*(-.65f)) lateral=room;
            var direction=(forward+side*Mathf.Sign(lateral)*.85f).normalized;
            if (depth>deepest)
            {
                deepest=depth;
                separation=(away.sqrMagnitude>.5f ? away : direction)*Mathf.Min(depth+.03f,1.5f);
            }
            if (entry) LaunchFromMarch(direction,time,ballHit,heroHit,false);
        }

        void LaunchFromMarch(Vector3 direction,float time,bool ballHit,bool heroHit,bool wave)
        {
            if (time<nextRecoil || !player.isActiveAndEnabled || !playerCapsule.enabled) return;
            float altitude=Mathf.Max(0,player.FootPosition.y-MarchFloor(player.FootPosition));
            float lift=LaunchRiseSpeed*Mathf.Sqrt(Mathf.Clamp01(1-altitude/PeakHeight));
            var kick=direction*LaunchSpeed+Vector3.up*lift;
            player.ReceiveOwnerFoot(kick);
            // Eject visible shell sheep immediately, without another debit to the flock.
            if (HasContactBall && shellMesh)
                SpawnFlockDrops(Mathf.Min(24,Round.FlockCount),kick,march:true);
            nextRecoil=time+RecoilCooldown;
            feedbackAudio?.MarchImpact();
            if (orbit) orbit.ShakeForOwnerFoot(1.05f);
#if UNITY_EDITOR
            if (ballHit && !heroHit) LabMarchBallOnlyHits++;
            if (wave) LabMarchWaveHits++;
            Debug.Log($"March launch at {time}, wave={wave}, ball={ballHit}, player={heroHit}, lift={lift}, altitude={altitude}");
#endif
        }

        void MarchCamera(float front)
        {
            if (!orbit) return;
            float remaining=(marchWall-front)/Speed;
            orbit.MarchWide=remaining>ReturnLead ? 1 : 0;
            if (orbit.MarchWide==0) return;
            float progress=Mathf.InverseLerp(-marchDepth+marchAdvance,marchWall,front);
            var right=marchFrame.right;
            var forward=marchFrame.forward;
            var focus=marchFrame.TransformPoint(0,0,front);
            focus.y=MarchFloor(focus)+Height*.45f;
            var eye=focus-right*149+forward*78+Vector3.up*105;
            if (marchHead && progress>=SideCut)
            {
                focus=marchHead.position+Vector3.up*1.6f;
                if (progress<FaceCut)
                {
                    eye=focus-right*19+forward*12-Vector3.up*8;
                    focus+=right*10-Vector3.up*3;
                }
                else
                {
                    focus-=Vector3.up*.85f;
                    eye=focus+forward*6.5f+right*1.6f-Vector3.up*1.1f;
                }
            }
            orbit.MarchEye=eye;
            orbit.MarchLook=Quaternion.LookRotation(focus-eye);
        }

        void MarchWake(Vector3 feet,float relative)
        {
            if (relative>35) return;
            var local=marchFrame.InverseTransformPoint(feet);
            // Stable ground cells keep the fires anchored as the camera moves.
            int x=Mathf.RoundToInt(local.x/8), z=Mathf.RoundToInt(local.z/8);
            for(int i=x-5;i<=x+5;i++)
            for(int j=z-5;j<=z+5;j++)
            {
                float seed=Mathf.PerlinNoise(i+100.3f,j+100.7f);
                float depth=j*8+seed*6;
                if (seed<.55f || depth>chargeTo-2) continue;
                var p=marchFrame.TransformPoint(i*8+seed*5,0,depth);
                p.y=MarchFloor(p)+1.05f;
                marchFire.Emit(new ParticleSystem.EmitParams {
                    position=p+marchFrame.right*Mathf.Sin(FootClock*7+i)*.52f,
                    velocity=Vector3.up*2, startLifetime=.64f, startSize=seed*5.8f
                },1);
            }
            if (!chargeDust || relative<-(Rows-1)*RowGap-25) return;
            for(int i=0;i<5;i++)
            {
                float a=FootClock*3.7f+i*1.257f;
                var drift=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var p=feet+drift*(9+3*i);
                p.y=MarchFloor(p)+.8f;
                chargeDust.Emit(new ParticleSystem.EmitParams {
                    position=p,velocity=drift*1.2f+Vector3.up*1.6f,
                    startSize=10,startLifetime=3.3f,startColor=new Color(.75f,.55f,.39f,.39f)
                },1);
            }
        }

        void MarchDust(Vector3 p,bool impact)
        {
            if (!chargeDust) return;
            chargeDust.Emit(new ParticleSystem.EmitParams {
                position=p+Vector3.up*.4f, velocity=Vector3.up*(impact?5:2),
                startLifetime=impact?2.6f:2.2f, startSize=impact?15:9,
                startColor=new Color(.44f,.30f,.23f,impact?.55f:.29f)
            },1);
            if (!impact) return;
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                chargeDust.Emit(new ParticleSystem.EmitParams {
                    position=p+radial*1.3f,velocity=radial*9+Vector3.up,
                    startSize=4.2f,startLifetime=1.15f,startColor=new Color(.8f,.53f,.32f,.46f)
                },1);
                chargeDirt.Emit(new ParticleSystem.EmitParams {
                    position=p,velocity=radial*5+Vector3.up*(6+i%5),
                    startSize=.34f,startLifetime=.8f,startColor=new Color(1,.38f,.08f)
                },1);
            }
        }

        bool MarchScorched(Vector3 p)
        {
            if (!marchRuins || !trailRoot || (!marchFrame && restoreAfter<=Regrowth)) return false;
            return trailRoot.InverseTransformPoint(p).z <= chargeTo;
        }

        void SweepWildlife()
        {
            int whites=0;
            foreach (var animal in flock)
            {
                if (animal.Follows || animal.FromCreator || animal.Boosted || animal.NameTag || animal==king) continue;
                whites++;
            }
            for (int i=flock.Count-1;i>=0;i--)
            {
                var sheep=flock[i];
                if (!sheep.Agent || sheep.Follows || sheep.Trap!=null || sheep.SkyMoving ||
                    sheep.FromCreator || sheep.BubbleBouncing || marchProtected.Contains(sheep)) continue;
                var p=sheep.Agent.transform.position;
                if (!MarchScorched(p)) continue;
                if (sheep.Boosted || sheep.NameTag)
                {
                    marchProtected.Add(sheep);
                    if (sheep.Agent.isOnNavMesh && NavMesh.SamplePosition(p+marchFrame.forward*4,out var hit,2,
                        new NavMeshQueryFilter {agentTypeID=sheep.Agent.agentTypeID,areaMask=sheep.Agent.areaMask}))
                        sheep.Agent.Warp(hit.position);
                    continue;
                }
                if (whites<=WhiteSurvivors) continue;
                whites--;
                if (chargeDirt) chargeDirt.Emit(new ParticleSystem.EmitParams {
                    position=p,velocity=Vector3.up*8+marchFrame.forward*4,startSize=.7f,startLifetime=.7f,
                    startColor=Color.white
                },3);
                RemoveGiftSheep(sheep);
            }
        }

        void EndMarch(GiftEffect gift)
        {
            EndMarchWaves();
            if (gift.Root) { gift.Root.gameObject.SetActive(false); Destroy(gift.Root.gameObject); }
            if (marchHorizon) Destroy(marchHorizon);
            marchHead=null;
            if (marchFire) marchFire.Stop();
            marchFrame=null;
            SetGiftWolvesVisible(true);
            nextAttackSelection=0;
            marchers.Clear();
            marchProtected.Clear();
            feedbackAudio?.EndMarchMusic();
            burntField=false;
            if (view) view.farClipPlane=marchFarClip;
            if (orbit) orbit.MarchWide=0;
            ReleaseOwnerFoot();
            restoreAfter=Regrowth;
        }
    }
}
