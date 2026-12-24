using UnityEngine;
using UnityEngine.Rendering;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        const int QuakeWaves = 10;
        internal const float QuakeDuration = 10f;
        const float QuakeInterval = QuakeDuration/QuakeWaves, QuakeWarning = .35f;
        internal Vector4 VolcanoLight { get; private set; }
        const float QuakeTail = .68f;
        const int MinVolcanoLoss=350, MaxVolcanoLoss=450;
        static int QuakeDamage(int total,int wave) => ToyGiftQueue.Share(total,wave,QuakeWaves);

        // Alternate surfaces so the previous lava can cool while the next ground locks.
        sealed class QuakeField
        {
            internal readonly Fault[] Faults;
            internal int HitsResolved;
            internal readonly int TotalLoss=Random.Range(MinVolcanoLoss,MaxVolcanoLoss+1);
            internal readonly LavaJets Jets;
            readonly Transform parent;
            readonly LavaJets[] history = new LavaJets[QuakeWaves-1];
            int count;

            internal QuakeField(Transform root)
            {
                parent=root;
                Jets = new LavaJets(root);
                Faults = new[] { new Fault(root), new Fault(root) };
            }

            internal void Erupt(SheepArena arena,Fault zone,int wave)
            {
                // The previous lock is still available until the next warning.
                // Stationary repeats share a column instead of accumulating overdraw.
                if(wave>0 && !Jets.Matches(zone))
                {
                    var previous=Faults[(wave-1)%2];
                    // Returning to an old location promotes it to the main jet.
                    int slot=0;
                    while(slot<count && !history[slot].Matches(zone)) slot++;
                    if(slot==count) history[count++]=new LavaJets(parent,true);
                    history[slot].Erupt(arena,previous,wave-1);
                }
                Jets.Erupt(arena,zone,wave);
            }

            internal bool Touches(Vector3 position,float size)
            {
                if(HitsResolved==0) return false;
                if(Jets.Touches(position,size)) return true;
                for(int i=0;i<count;i++)
                    if(history[i].Touches(position,size)) return true;
                return false;
            }

            internal void Draw(float age,Vector3 feet)
            {
                Jets.Draw(age,feet);
                for(int i=0;i<count;i++) history[i].Draw(age,feet);
            }

            internal void Dispose()
            {
                Jets.Dispose();
                for(int i=0;i<count;i++) history[i].Dispose();
            }
        }

        // Vent zero is a continuous column rooted on the exact warning circle.
        // The remaining vents are distant scenery with no contact checks.
        sealed class LavaJets
        {
            // Negative IDs form the molten dome, core and six twisting streams.
            const int Interior=8, Sides=10, Rings=14;
            readonly int Count, LipSides, ColumnRings;
            int ColumnSize => LipSides*ColumnRings;
            internal float Radius { get; private set; }
            internal Vector3 Center => root.position;
            readonly Mesh mesh=new Mesh { name="Lava fountains" };
            readonly Material ink=new Material(Resources.Load<Shader>("ToyDash/LavaJets"));
            readonly Vector3[] anchors;
            readonly Transform root;
            float start;

            internal bool Matches(Fault zone) => (Center-zone.Center).sqrMagnitude<.01f && Mathf.Abs(Radius-zone.Radius)<.01f;

            internal bool Touches(Vector3 position,float size)
            {
                Vector3 d=position-Center;
                float reach=Radius+size;
                return Mathf.Abs(d.y)<=1.6f+size && d.x*d.x+d.z*d.z<=reach*reach;
            }

            internal LavaJets(Transform parent,bool old=false)
            {
                Count=Interior+(old ? 1 : 21);
                LipSides=old ? 40 : 96;
                ColumnRings=old ? 16 : 30;
                anchors=new Vector3[ColumnSize+(Count-1)*Sides*Rings];
                root=new GameObject("Volcano vents").transform;
                root.SetParent(parent,false);
                root.gameObject.SetActive(false);
                root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=root.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=ink;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                var uv=new Vector3[anchors.Length];
                var indices=new int[(anchors.Length-LipSides-(Count-1)*Sides)*6];
                int index=0, offset=0;
                for(int jet=0;jet<Count;jet++)
                {
                    int sides=jet==0 ? LipSides : Sides;
                    int rings=jet==0 ? ColumnRings : Rings;
                    for(int row=0;row<rings;row++)
                    for(int side=0;side<sides;side++)
                    {
                        int a=offset+row*sides+side;
                        uv[a]=new Vector3(side*2*Mathf.PI/sides,(float)row/(rings-1),jet<=Interior ? -jet : jet-Interior);
                        if(row==rings-1) continue;
                        int b=a-side+(side+1)%sides;
                        indices[index++]=a; indices[index++]=a+sides; indices[index++]=b;
                        indices[index++]=b; indices[index++]=a+sides; indices[index++]=b+sides;
                    }
                    offset+=sides*rings;
                }
                mesh.vertices=anchors;
                mesh.SetUVs(0,uv);
                mesh.triangles=indices;
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
            }

            internal void Erupt(SheepArena arena,Fault zone,int wave)
            {
                start=QuakeWarning+wave*QuakeInterval;
                Vector3 center=root.position=zone.Center;
                Radius=zone.Radius;
                ink.SetFloat("_Radius",Radius);
                ink.SetFloat("_Wave",wave);
                for(int side=0;side<LipSides;side++)
                {
                    float angle=side*2*Mathf.PI/LipSides;
                    var rim=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Radius;
                    rim.y=zone.Height(rim);
                    for(int row=0;row<ColumnRings;row++) anchors[row*LipSides+side]=rim;
                }
                for(int j=1;j<Count-Interior;j++)
                {
                    float angle=j*2.39996f+wave*.79f;
                    float r=12+23*Mathf.Repeat(j*.38f,1);
                    var anchor=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*r;
                    if(arena.TryGroundBelow(center+anchor+Vector3.up*3,out var ground))
                        anchor.y=Mathf.Clamp(ground.y-center.y,-3,2);
                    System.Array.Fill(anchors,anchor,ColumnSize+(Interior+j-1)*Rings*Sides,Rings*Sides);
                }
                mesh.vertices=anchors;
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
                root.gameObject.SetActive(true);
            }

            internal void Draw(float age,Vector3 feet)
            {
                ink.SetFloat("_Elapsed",age-start);
                ink.SetVector("_Subject",feet+Vector3.up*.8f);
            }

            internal void Dispose()
            {
                if(Application.isPlaying) { Destroy(mesh); Destroy(ink); }
                else { DestroyImmediate(mesh); DestroyImmediate(ink); }
            }
        }


        sealed class Fault
        {
            const int N = 14;
            readonly Vector3[] vertices = new Vector3[(N+1)*(N+1)];
            readonly Mesh surface = new Mesh { name = "Fault surface" };
            readonly Material ground = new Material(Resources.Load<Shader>("ToyDash/Quake"));
            readonly Material debris = new Material(Resources.Load<Shader>("ToyDash/QuakeDust"));
            readonly Mesh rim = new Mesh { name = "Split rock shelves" };
            readonly Mesh plumes = new Mesh { name = "Fault ejecta" };
            readonly Transform root;
            internal Vector3 Center;
            internal float Radius;
            internal int Wave = -1;

            internal Fault(Transform parent)
            {
                root = new GameObject("Fracture").transform;
                root.SetParent(parent,false);
                Attach(surface,ground);
                Attach(plumes,debris);
                Attach(rim,debris);
                var triangles = new int[N*N*6];
                for (int i=0; i<N*N; i++)
                {
                    int a=i+i/N, b=a+N+1, j=i*6;
                    triangles[j]=a; triangles[j+1]=b; triangles[j+2]=a+1;
                    triangles[j+3]=a+1; triangles[j+4]=b; triangles[j+5]=b+1;
                }
                surface.vertices=vertices;
                surface.triangles=triangles;
                root.gameObject.SetActive(false);
            }

            void Attach(Mesh mesh, Material material)
            {
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }

            const int Count=128;
            readonly Vector3[] anchors=new Vector3[Count*4];
            internal void Lock(SheepArena arena, Vector3 feet, int wave, float remaining)
            {
                Wave=wave;
                // Predict once. Steering after the warning must still beat the locked vent.
                var velocity=Vector3.ProjectOnPlane(arena.player.PlanarVelocity,Vector3.up);
                var lead=Vector3.ClampMagnitude(velocity,arena.player.ArenaRunSpeed)*(.92f*remaining);
                Center=arena.TryGroundBelow(feet+lead,out var ahead) ? ahead : arena.GroundBelowPlayer(feet);
                // Freeze the footprint through impact even if the flock changes meanwhile.
                Radius=.85f+(arena.HasContactBall ? 1.04f*arena.radius : 0f);
                root.position=Center;
                for (int i=0; i<vertices.Length; i++)
                {
                    var v=new Vector3(i%(N+1)-N*.5f,0,i/(N+1)-N*.5f)*(2.16f*Radius/N);
                    if (arena.TryGroundBelow(Center+v+Vector3.up*1.5f,out var groundPoint))
                        v.y=Mathf.Clamp(groundPoint.y-Center.y,-1.6f,1.6f);
                    vertices[i]=v+Vector3.up*.035f;
                }
                surface.vertices=vertices;
                surface.RecalculateBounds();
                ground.SetFloat("_Radius",Radius);
                ground.SetFloat("_Seed",wave*13.73f);
                debris.SetFloat("_Radius",Radius);
                BuildRim();
                if (plumes.vertexCount==0) BuildQuads(plumes,anchors);
                for(int i=0;i<Count;i++)
                {
                    float a=i*2.39996f+wave;
                    float r=Radius*(.22f+.74f*Mathf.Repeat(.371f*i,1f));
                    Vector3 v=new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                    v.y=Height(v);
                    for(int k=0;k<4;k++) anchors[i*4+k]=v;
                }
                plumes.vertices=anchors;
                plumes.bounds=new Bounds(Vector3.zero,Vector3.one*(Radius*4+6));
                root.gameObject.SetActive(true);
            }

            internal float Height(Vector3 v)
            {
                float scale=N/(2.16f*Radius);
                int x=Mathf.Clamp(Mathf.RoundToInt(v.x*scale)+N/2,0,N);
                int z=Mathf.Clamp(Mathf.RoundToInt(v.z*scale)+N/2,0,N);
                return vertices[z*(N+1)+x].y;
            }

            // Each wedge has a broken inner edge and pivots about its outer lip.
            const int Shelves=34;
            readonly Vector3[] rocks=new Vector3[Shelves*8];
            readonly Vector3[] rockData=new Vector3[Shelves*8];
            static readonly int[] faces={0,1,3,0,3,2, 2,3,7,2,7,6, 0,2,6,0,6,4, 1,3,7,1,7,5, 0,1,5,0,5,4};
            bool rimInitialized;
            void BuildRim()
            {
                for(int i=0;i<Shelves;i++)
                {
                    float seed=Mathf.Repeat(i*.618034f+Wave*.217f,1f);
                    for(int j=0;j<8;j++)
                    {
                        bool inner=(j&2)!=0;
                        float a=(i+((j&1)==0?.025f:.975f))*2*Mathf.PI/Shelves;
                        float r=inner ? .72f+.18f*Mathf.Repeat(seed*7+j%2*.38f,1f) : .97f+seed*.054f;
                        Vector3 v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*Radius*r;
                        v.y=Height(v)-(j>=4?.48f:0);
                        rocks[i*8+j]=v;
                        rockData[i*8+j]=new Vector3(inner?1:0,j>=4?0:1,-1-seed);
                    }
                }
                rim.vertices=rocks;
                rim.SetUVs(0,rockData);
                if(rimInitialized)
                {
                    rim.RecalculateBounds();
                    return;
                }
                var indices=new int[Shelves*faces.Length];
                for(int i=0;i<indices.Length;i++) indices[i]=i/faces.Length*8+faces[i%faces.Length];
                rim.triangles=indices;
                rimInitialized=true;
            }

            internal static void BuildQuads(Mesh plumes,Vector3[] anchors)
            {
                int count=anchors.Length/4;
                var uv=new Vector3[count*4];
                var indices=new int[count*6];
                for(int i=0;i<count;i++)
                {
                    int a=i*4,j=i*6;
                    for(int k=0;k<4;k++) uv[a+k]=new Vector3((k&1)*2-1,(k&2)-1,i);
                    indices[j]=a; indices[j+1]=a+2; indices[j+2]=a+1;
                    indices[j+3]=a+1; indices[j+4]=a+2; indices[j+5]=a+3;
                }
                plumes.vertices=anchors;
                plumes.SetUVs(0,uv);
                plumes.triangles=indices;
            }

            internal void Draw(float age)
            {
                if(Wave<0) return;
                float elapsed=age-Wave*QuakeInterval-QuakeWarning;
                if(elapsed>=QuakeTail) { root.gameObject.SetActive(false); return; }
                // Keep the full fracture animation within the shorter warning.
                float phase=elapsed<0 ? elapsed*(.63f/QuakeWarning) : elapsed;
                ground.SetFloat("_Elapsed",phase);
                // Keep the warning visible over the preceding eruption.
                int queue=elapsed<0 ? 2989 : 2988;
                if(ground.renderQueue!=queue) ground.renderQueue=queue;
                debris.SetFloat("_Elapsed",phase);
            }

            internal void Dispose()
            {
                foreach(var item in new Object[]{surface,ground,plumes,rim,debris})
                    if(Application.isPlaying) Destroy(item); else DestroyImmediate(item);
            }
        }

        // Owned by the arena, so the last ignition outlives the gift and its vents.
        sealed class Scorch
        {
            readonly Transform flames, body;
            readonly Mesh mesh=new Mesh { name="Lava fire and embers" };
            readonly Material fire=new Material(Resources.Load<Shader>("ToyDash/LavaBurn"));
            readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
            readonly MeshRenderer woolRenderer, bodyRenderer;
            float woolAge=4, bodyAge=4, clock;
            const float Lifetime=3.1f;

            internal Scorch(Transform parent)
            {
                Fault.BuildQuads(mesh,new Vector3[4*232]);
                mesh.bounds=new Bounds(Vector3.zero,Vector3.one*10);
                woolRenderer=Emitter(parent,"Burning flock");
                bodyRenderer=Emitter(parent,"Burning shepherd");
                flames=woolRenderer.transform;
                body=bodyRenderer.transform;
            }

            MeshRenderer Emitter(Transform parent,string name)
            {
                var go=new GameObject(name);
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=fire;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                go.SetActive(false);
                return renderer;
            }

            internal void Ignite(bool flock,bool shepherd)
            {
                if(flock) woolAge=0;
                if(shepherd) bodyAge=0;
            }

            internal void Tick(SheepArena arena)
            {
                if(woolAge>=Lifetime && bodyAge>=Lifetime) return;
                clock+=Time.deltaTime;
                woolAge+=Time.deltaTime;
                bodyAge+=Time.deltaTime;
                fire.SetFloat("_Elapsed",clock);
                if(!arena.HasContactBall) woolAge=Lifetime;
                float heat=1-Mathf.SmoothStep(0,1,(woolAge-1.25f)/1.35f);
                if(arena.shellMaterial)
                    arena.shellMaterial.SetVector("_Scorch",new Vector4(heat,clock,1f/Mathf.Max(.3f,arena.radius),0));
                if(arena.ball) flames.position=arena.ball.position;
                flames.localScale=Vector3.one*Mathf.Max(.31f,arena.radius);
                body.position=arena.player.FootPosition+Vector3.up*.42f;
                body.localScale=new Vector3(.43f,.5f,.43f);
                Draw(woolRenderer,woolAge,0);
                Draw(bodyRenderer,bodyAge,1);
            }

            void Draw(MeshRenderer renderer,float age,float human)
            {
                if(renderer.gameObject.activeSelf!=(age<Lifetime)) renderer.gameObject.SetActive(age<Lifetime);
                if(age>=Lifetime) return;
                props.SetFloat("_Body",human);
                props.SetFloat("_Heat",1-Mathf.SmoothStep(0,1,(age-1.25f)/1.35f));
                props.SetFloat("_Smoke",1-Mathf.SmoothStep(0,1,(age-2f)/1.1f));
                renderer.SetPropertyBlock(props);
            }

            internal void Clear(SheepArena arena)
            {
                woolAge=bodyAge=Lifetime;
                flames.gameObject.SetActive(false);
                body.gameObject.SetActive(false);
                if(arena.shellMaterial) arena.shellMaterial.SetVector("_Scorch",Vector4.zero);
            }

            internal void Dispose()
            {
                if(Application.isPlaying) { Destroy(mesh); Destroy(fire); }
                else { DestroyImmediate(mesh); DestroyImmediate(fire); }
            }
        }

        Scorch scorch;
        QuakeField burningField;
        float lavaFloor, impactAge=1f;
        Transform landingDust;
        Mesh landingMesh;
        Material landingMaterial;

        void TickLavaFeedback()
        {
            if(!player || Round.Status!=RoundStatus.Playing)
            {
                if(Round.Status!=RoundStatus.Paused && landingDust) landingDust.gameObject.SetActive(false);
                return;
            }
            if(burningField!=null && ProtectionSeconds<=0 && player.CanReceiveRacerImpact)
            {
                bool wool=HasContactBall && burningField.Touches(ball.position,radius);
                bool shepherd=burningField.Touches(player.FootPosition,0);
                if(wool || shepherd) (scorch ??= new Scorch(transform)).Ignite(wool,shepherd);
            }
            scorch?.Tick(this);
            if(player.LavaLandingFrame==Time.frameCount)
            {
                if(orbit) orbit.ShakeForLavaLanding();
                if(!landingDust)
                {
                    landingDust=new GameObject("Lava landing dust").transform;
                    landingDust.SetParent(transform,false);
                    landingMesh=new Mesh { name="Impact cloud" };
                    Fault.BuildQuads(landingMesh,new Vector3[4*72]);
                    landingMesh.bounds=new Bounds(Vector3.zero,Vector3.one*28);
                    landingDust.gameObject.AddComponent<MeshFilter>().sharedMesh=landingMesh;
                    landingMaterial=new Material(Resources.Load<Shader>("ToyDash/QuakeDust")) { renderQueue=3004 };
                    landingMaterial.SetFloat("_Landing",1);
                    var renderer=landingDust.gameObject.AddComponent<MeshRenderer>();
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                    renderer.sharedMaterial=landingMaterial;
                }
                impactAge=0;
                Vector3 feet=player.FootPosition;
                landingDust.position=HasContactBall ? new Vector3(ball.position.x,feet.y,ball.position.z) : feet;
                landingMaterial.SetFloat("_Radius",HasContactBall ? Mathf.Max(.65f,radius) : .65f);
                landingDust.gameObject.SetActive(true);
            }
            else if(impactAge<.6f) impactAge+=Time.deltaTime;
            if(!landingDust || !landingDust.gameObject.activeSelf) return;
            if(impactAge>=.55f) landingDust.gameObject.SetActive(false);
            else landingMaterial.SetFloat("_Elapsed",impactAge);
        }

        void EndQuake(QuakeField field)
        {
            VolcanoLight=Vector4.zero;
            if(burningField==field) burningField=null;
            field.Dispose();
            feedbackAudio?.EndQuake();
            foreach(var fault in field.Faults) fault.Dispose();
        }

        void TickQuake(GiftEffect gift, Vector3 feet)
        {
            var field=gift.Quake;
            float age=gift.Age;
            int wave=field.HitsResolved;
            float elapsed=age-wave*QuakeInterval-QuakeWarning;
            float tail=Mathf.Clamp01((QuakeDuration-age)/.5f);
            float heat=Mathf.SmoothStep(0,1,age/.32f)*tail;
            VolcanoLight=new Vector4(heat,age,feet.y,Mathf.Clamp01((age-QuakeWarning)*5));
            var active=field.Faults[wave%2];
            if(wave<QuakeWaves && age>=wave*QuakeInterval)
            {
                if(active.Wave!=wave)
                {
                    active.Lock(this,feet,wave,Mathf.Max(0,-elapsed));
                    feedbackAudio?.StartRumble();
                }
                if(elapsed>=0)
                {
                    field.HitsResolved++;
                    field.Erupt(this,active,wave);
                    if(orbit) orbit.ShakeForEruption();
                    feedbackAudio?.QuakePulse(wave);
                    // One shared damage budget per beat, even across overlapping vents.
                    bool shellHit=HasContactBall && field.Touches(ball.position,radius);
                    if((shellHit || field.Touches(feet,0)) && ProtectionSeconds<=0 && player.CanReceiveRacerImpact)
                    {
                        // Launch even when settlement removes the last sheep.
                        lavaFloor=feet.y;
                        Vector3 radial=Vector3.ProjectOnPlane(feet-active.Center,Vector3.up);
                        Vector3 lateral=Vector3.Cross(Vector3.up,view ? ViewForward() : Vector3.forward);
                        Vector3 kick=(radial.normalized*.62f+lateral*((wave&1)==0 ? 1f : -1f)).normalized;
                        player.LaunchFromLava(3.45f+Mathf.Min(2.5f,HasContactBall ? radius*.94f : 0f),kick);
                        if(Application.isPlaying) (scorch ??= new Scorch(transform)).Ignite(HasContactBall,true);
                        if(HasContactBall)
                        {
                            lavaSpinAxis=Vector3.Cross(Vector3.up,kick).normalized;
                            lavaSpin=0;
                            woolVelocity=-12f;
                            flockJumping=true;
                        }
                        bool hadFlock=HasContactBall;
                        int before=Round.SheepCount;
                        Round.ApplyGiftDelta(gift.Slot,-QuakeDamage(field.TotalLoss,wave),gift.MetricTag);
                        LastDamage=before-Round.SheepCount;
                        if(LastDamage>0 && view)
                        {
                            Vector3 center=shellHit ? ball.position : feet;
                            FlyGiftSheep(view.WorldToScreenPoint(center),true,LastDamage,
                                center+Vector3.up*(shellHit ? radius*.65f : 1f),iconLimit:2);
                        }
                        if(LastDamage>0 && hadFlock) StartLavaLoss(LastDamage);
                    }
                }
            }
            foreach(var fault in field.Faults) fault.Draw(age);
            field.Draw(age,feet);
            burningField=field;
        }
    }
}
