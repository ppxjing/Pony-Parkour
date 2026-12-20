using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    // Local +Z faces the operator. Each moving group has a unit scale pivot.
    internal sealed class ClawCabinet : MonoBehaviour
    {
        [SerializeField] List<Object> resources = new();
        [SerializeField] Transform[] sparks = new Transform[22];
        Transform celebration;
        [SerializeField] Transform[] jaws = new Transform[3];
        [SerializeField] Transform[] sleeves = new Transform[4];
        Material shell, trim, navy, cream, lamp, rubber, orange;
        bool goldFinish;
        Transform lever, button, rope, swivel, head, dial;
        Renderer ring;
        Material ink, badge;
        float flash;
        bool wasFull;
        Light pool;
        public Transform Grip => head;
        public bool Ready => ring && ink && badge && celebration && sparks[0] && jaws[0];

        T Own<T>(T asset) where T : Object
        {
            resources.Add(asset);
            return asset;
        }

        void OnDestroy()
        {
            foreach (var item in resources) if (item) Release(item);
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }

        Material Paint(Color color, float metal = 0, float gloss = .54f)
        {
            var material = Own(new Material(Shader.Find("Standard")));
            material.color = color;
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Glossiness", gloss);
            return material;
        }

        Transform Pivot(Transform parent, string label, Vector3 offset)
        {
            var part = new GameObject(label).transform;
            part.SetParent(parent, false);
            part.localPosition = offset;
            return part;
        }

        Transform Part(Transform parent, PrimitiveType shape, Material paint, Vector3 at, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(shape);
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Release(collider);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = paint;
            return part.transform;
        }

        // Sample each face near its bevels and project the corners onto a rounded box.
        void Case(Transform parent, Material paint, Vector3 at, Vector3 size, float radius)
        {
            var block = Pivot(parent, "Enamel", at);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            var core = size * .5f - Vector3.one * radius;
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var u = n.y == 0 ? Vector3.up : Vector3.right;
                var v = Vector3.Cross(n, u);
                float Edge(int i, Vector3 axis)
                {
                    float extent = Mathf.Abs(Vector3.Dot(size, axis)) * .5f;
                    float inset = Mathf.Min(i, 5-i) * radius * .5f;
                    return (i < 3 ? -1 : 1) * (extent - inset);
                }
                for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++)
                {
                    var p = Vector3.Scale(n, size) * .5f + u * Edge(x,u) + v * Edge(y,v);
                    var center = Vector3.Max(-core, Vector3.Min(p, core));
                    var normal = (p-center).normalized;
                    int k = vertices.Count;
                    vertices.Add(center + normal * radius);
                    normals.Add(normal);
                    if (x > 0 && y > 0) triangles.AddRange(new[] { k-7,k-6,k,k-7,k,k-1 });
                }
            }
            var mesh = Own(new Mesh { name = "Rolled edge" });
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            block.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            block.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }

        Transform Ball(Transform parent, Material paint, Vector3 at, Vector3 size) =>
            Part(parent, PrimitiveType.Sphere, paint, at, size);

        Transform Drum(Transform parent, Material paint, Vector3 at, float width, float height) =>
            Part(parent, PrimitiveType.Cylinder, paint, at, new(width, height*.5f, width));

        Material Pop(Color color)
        {
            var material=Own(new Material(Resources.Load<Shader>("ToyDash/ClawPop")));
            material.color=color;
            return material;
        }

        void Finish(bool golden)
        {
            goldFinish=golden;
            shell.color=golden ? new Color(1,.82f,.13f) : new Color(1,.67f,.08f);
            trim.color=golden ? new Color(1,.97f,.56f) : new Color(1,.88f,.14f);
            orange.color=golden ? new Color(1,.58f,.015f) : new Color(1,.38f,.08f);
        }

        // Rounded diamond ears, a dark visor and a pair of slanted LED eyes.
        void CatMask(Transform face)
        {
            foreach(int side in new[]{-1,1})
            {
                var ear=Pivot(face,"Ear",new(side*.47f,.29f,-.02f));
                ear.localRotation=Quaternion.Euler(0,0,side*30);
                Case(ear,navy,Vector3.zero,new(.44f,.46f,.19f),.075f);
                Case(ear,shell,new(0,0,.095f),new(.28f,.31f,.05f),.024f);
            }
            Case(face,shell,Vector3.zero,new(1.38f,.78f,.36f),.17f);
            Case(face,rubber,new(0,0,.15f),new(1.22f,.59f,.18f),.089f);
            foreach(int side in new[]{-1,1})
            {
                var eye=Pivot(face,"Glare",new(side*.305f,.058f,.25f));
                eye.localRotation=Quaternion.Euler(0,0,side*23);
                Case(eye,trim,Vector3.zero,new(.325f,.138f,.048f),.023f);
            }
            Ball(face,shell,new(0,-.055f,.25f),new(.16f,.085f,.05f));
        }

        public void Build()
        {
            shell=Pop(Color.white);
            trim=Pop(Color.white);
            orange=Pop(Color.white);
            Finish(false);
            cream=Pop(new(1,.96f,.83f));
            navy=Pop(new(.21f,.14f,.41f));
            rubber=Pop(new(.16f,.10f,.25f));
            lamp=Paint(new(1,.7f,.22f));
            lamp.EnableKeyword("_EMISSION");
            var deck = Pivot(transform, "Prize counter", new Vector3(0,-.33f,-.4f) * SheepArena.GiftModelScale);
            deck.localScale = Vector3.one * SheepArena.GiftModelScale;
            Case(deck, navy, new(0,.08f,0), new(2.65f,.16f,1.42f),.07f);
            Case(deck, shell, new(0,.46f,0), new(2.58f,.82f,1.38f),.16f);
            Case(deck, trim, new(0,.82f,0), new(2.61f,.15f,1.4f),.07f);
            Case(deck, orange, new(0,.9f,0), new(2.45f,.12f,1.25f),.055f);
            Case(deck, trim, new(0,.44f,.69f), new(1.04f,.34f,.08f),.038f);
            Case(deck, rubber, new(0,.44f,.74f), new(.86f,.17f,.04f),.019f);
            Case(deck, shell, new(0,1.17f,-.56f), new(2.46f,.75f,.37f),.16f);
            Case(deck, trim, new(0,1.24f,-.37f), new(2.25f,.45f,.09f),.04f);
            Case(deck, navy, new(0,1.24f,-.32f), new(2.12f,.36f,.055f),.025f);
            for (int i=-5; i<=5; i++)
                Ball(deck, lamp, new(i*.183f,1.24f,-.28f), Vector3.one*.081f);
            Drum(deck, trim, new(.65f,.98f,.15f),.46f,.08f);
            lever = Pivot(deck, "Joystick", new(.65f,1,.15f));
            Drum(lever, trim, Vector3.up*.2f,.09f,.4f);
            Ball(lever, shell, Vector3.up*.43f,Vector3.one*.32f);
            for (int i=0; i<2; i++)
            {
                var p = new Vector3(-.39f-.43f*i,.98f,.15f);
                Drum(deck, trim, p,.38f,.09f);
                button = Drum(deck, i==0 ? shell : trim, p+Vector3.up*.08f,.3f,.09f);
            }
            dial=Pivot(deck,"Cat marquee",new(0,1.87f,-.52f));
            dial.localRotation=Quaternion.Euler(-38,0,0);
            CatMask(dial);
            for(int i=-1;i<=1;i++)
            {
                var stripe=Pivot(deck,"Slash",new(i*.157f,.962f,.16f));
                stripe.localRotation=Quaternion.Euler(0,-22,0);
                Case(stripe,i==0 ? cream : trim,Vector3.zero,new(.077f,.022f,.41f),.01f);
            }
            BuildArm(deck);
        }


        void BuildArm(Transform deck)
        {
            var mast = new Vector3(1.02f,0,-.78f);
            Drum(deck,navy,mast+Vector3.up*1.85f,.32f,3.7f);
            for (int i=0;i<4;i++)
                Drum(deck,trim,mast+Vector3.up*(1.5f+.68f*i),.39f,.12f);
            swivel = Pivot(deck,"Turntable",mast+Vector3.up*3.7f);
            Ball(swivel,shell,Vector3.zero,Vector3.one*.57f);
            for (int i=0;i<4;i++)
            {
                sleeves[i] = Pivot(swivel,"Telescoping sleeve",Vector3.zero);
                float width = .42f-.055f*i;
                Drum(sleeves[i],i%2==0 ? navy : orange,Vector3.forward*.5f,width,1).localRotation=Quaternion.Euler(90,0,0);
                Drum(sleeves[i],trim,Vector3.forward*.96f,width+.055f,.08f).localRotation=Quaternion.Euler(90,0,0);
            }
            rope = Drum(transform,rubber,Vector3.zero,.05f,1);
            head = Pivot(transform,"Grabber",Vector3.zero);
            Drum(head,trim,Vector3.up*.15f,.37f,.33f);
            Ball(head,shell,Vector3.zero,new(.69f,.42f,.69f));
            Drum(head,trim,Vector3.zero,.7f,.09f);
            var mask=Pivot(head,"Claw cat",new(0,.1f,.23f));
            mask.localScale=Vector3.one*.54f;
            mask.localRotation=Quaternion.Euler(-34,0,0);
            CatMask(mask);
            for (int i=0;i<3;i++)
            {
                var hinge = Pivot(head,"Hinge",Vector3.zero);
                hinge.localRotation=Quaternion.Euler(0,180+i*120,0);
                var jaw = jaws[i] = Pivot(hinge,"Finger",Vector3.forward*.24f);
                Case(jaw,shell,new(0,-.23f,.17f),new(.15f,.62f,.16f),.05f);
                jaw.GetChild(0).localRotation=Quaternion.Euler(-35,0,0);
                Ball(jaw,orange,new(0,-.46f,.33f),Vector3.one*.205f);
                Case(jaw,trim,new(0,-.68f,.24f),new(.13f,.52f,.135f),.04f);
                jaw.GetChild(2).localRotation=Quaternion.Euler(24,0,0);
                Ball(jaw,rubber,new(0,-.91f,.14f),Vector3.one*.17f);
            }
            ink=Own(new Material(Resources.Load<Shader>("ToyDash/ClawInk")));
            badge=Own(new Material(ink));
            badge.SetFloat("_Badge",1);
            ring=Part(transform,PrimitiveType.Quad,ink,Vector3.zero,Vector3.one).GetComponent<Renderer>();
            ring.transform.rotation=Quaternion.Euler(90,0,0);
            var ribbon=Own(new Material(Shader.Find("Sprites/Default")));
            for(int i=0;i<trails.Length;i++)
            {
                var line=trails[i]=Pivot(transform,"Suction",Vector3.zero).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial=ribbon;
                line.positionCount=28;
                line.enabled=false;
            }
            pool=Pivot(transform,"Follow spot",Vector3.zero).gameObject.AddComponent<Light>();
            pool.type=LightType.Point;
            pool.color=new(1,.76f,.37f);
            pool.renderMode=LightRenderMode.ForcePixel;
            pool.intensity=4;
            celebration=Pivot(transform,"Starburst",Vector3.zero);
            var star=Own(new Mesh {name="Five point glint"});
            var points=new Vector3[11];
            var faces=new int[30];
            for(int i=0;i<10;i++)
            {
                points[i]=Quaternion.Euler(0,0,36*i)*Vector3.up*(i%2==0 ? 1 : .46f);
                faces[3*i]=10;
                faces[3*i+1]=(i+1)%10;
                faces[3*i+2]=i;
            }
            star.vertices=points;
            star.triangles=faces;
            star.RecalculateNormals();
            for(int i=0;i<sparks.Length;i++)
            {
                var spark=sparks[i]=Pivot(celebration,"Star",Vector3.zero);
                spark.gameObject.AddComponent<MeshFilter>().sharedMesh=star;
                spark.gameObject.AddComponent<MeshRenderer>().sharedMaterial=lamp;
            }
            celebration.gameObject.SetActive(false);
        }

        public void Celebrate(float progress, Quaternion cameraRotation, bool golden)
        {
            bool visible=progress>0 && progress<1;
            if(visible!=celebration.gameObject.activeSelf) celebration.gameObject.SetActive(visible);
            if(!visible) return;
            celebration.SetPositionAndRotation(head.position-Vector3.up*(golden ? 1.1f : .5f),cameraRotation);
            float size=golden ? 1 : .55f;
            for(int i=0;i<sparks.Length;i++)
            {
                float angle=i*137.5f;
                var spark=sparks[i];
                float radius=size*(1.1f+progress*(1.1f+i%5*.32f));
                spark.localPosition=Quaternion.Euler(0,0,angle)*Vector3.up*radius;
                spark.localRotation=Quaternion.Euler(0,0,angle+progress*160);
                spark.localScale=Vector3.one*(size*(.085f+.047f*(i%3))*Mathf.Sin(progress*Mathf.PI));
            }
        }

        [SerializeField] List<Renderer> marks=new();
        [SerializeField] LineRenderer[] trails=new LineRenderer[3];
        int marked;

        public void ClearHighlights()
        {
            while(marked>0) marks[--marked].enabled=false;
        }

        public void Highlight(Renderer model,Quaternion facing)
        {
            if(!model) return;
            if(marked==marks.Count)
                marks.Add(Part(transform,PrimitiveType.Quad,badge,Vector3.zero,Vector3.one*.42f).GetComponent<Renderer>());
            var mark=marks[marked++];
            mark.enabled=true;
            var bounds=model.bounds;
            var above=facing*Vector3.up*(.23f+.035f*Mathf.Sin(Time.time*7));
            mark.transform.SetPositionAndRotation(bounds.center+Vector3.up*bounds.extents.y+above,facing);
        }
        public void Vortex(Vector3 at,float radius,float progress,bool golden)
        {
            for(int i=0;i<trails.Length;i++)
            {
                var line=trails[i];
                line.enabled=progress>0 && progress<1;
                if(!line.enabled) continue;
                var color=golden ? new Color(1,.72f,.08f) : i==1 ? trim.color : orange.color;
                line.startColor=new Color(color.r,color.g,color.b,0);
                line.endColor=Color.Lerp(color,Color.white,.6f);
                line.widthMultiplier=radius*.046f*Mathf.Sin(progress*Mathf.PI);
                for(int j=0;j<line.positionCount;j++)
                {
                    float t=j/(float)(line.positionCount-1);
                    var offset=Quaternion.Euler(0,i*120+progress*220+t*150,0)*Vector3.right;
                    line.SetPosition(j,Vector3.Lerp(at+Vector3.up*.16f,head.position,t*t)
                        +offset*(radius*(1-t)*(1-progress*.75f)));
                }
            }
        }
        public void Pose(Vector3 at, float drop, float squeeze, bool active, bool golden, float fill, Vector3 input,float radius,float cycle)
        {
            if(goldFinish!=golden) Finish(golden);
            lamp.SetColor("_EmissionColor", new Color(1,.46f,.06f)*(active ? 2 : .6f+.3f*Mathf.Sin(Time.time*3)));
            lever.localRotation=Quaternion.Euler(input.z*19,0,-input.x*19);
            button.localPosition=new(-.82f,1.06f-drop*.07f,.15f);
            float scale=(golden ? 2.15f : 1) * SheepArena.GiftModelScale;
            var tip=new Vector3(at.x,swivel.position.y,at.z);
            swivel.rotation=Quaternion.LookRotation(tip-swivel.position);
            float length=Vector3.Distance(tip,swivel.position)/(4 * SheepArena.GiftModelScale);
            for(int i=0;i<4;i++)
            {
                sleeves[i].localPosition=Vector3.forward*(i*length);
                sleeves[i].localScale=new(1,1,length);
            }
            head.localScale=Vector3.one*scale;
            float hover=tip.y-1.3f;
            if(active) hover=Mathf.Min(hover,at.y+scale+2.2f);
            var raised=new Vector3(at.x,hover+.1f*Mathf.Sin(Time.time*3),at.z);
            head.position=Vector3.Lerp(raised,at+Vector3.up*scale,drop);
            rope.position=(tip+head.position)*.5f;
            rope.localScale=new(.065f * SheepArena.GiftModelScale,(tip.y-head.position.y)*.5f,.065f * SheepArena.GiftModelScale);
            for(int i=0;i<3;i++) jaws[i].localRotation=Quaternion.Euler(Mathf.Lerp(-36,13,squeeze),0,0);
            pool.enabled=ring.enabled=active;
            if(!active) { ClearHighlights(); Vortex(at,0,0,false); return; }
            pool.transform.position=at+Vector3.up*2.3f;
            pool.range=golden ? 7 : 4;
            pool.intensity=4*(1-Mathf.SmoothStep(0,1,cycle/.38f));
            if(fill>=1 && !wasFull) flash=1;
            wasFull=fill>=1;
            flash=Mathf.Max(0,flash-Time.deltaTime*5);
            ink.SetFloat("_Flash",flash);
            ink.SetFloat("_Count",fill);
            ink.SetFloat("_Gold",golden ? 1 : 0);
            badge.SetFloat("_Gold",golden ? 1 : 0);
            ring.enabled=cycle<.31f;
            ring.transform.position=at+Vector3.up*.1f;
            ring.transform.localScale=Vector3.one*(2.64f*radius*Mathf.SmoothStep(1,.01f,cycle/.31f));
        }
    }
}
