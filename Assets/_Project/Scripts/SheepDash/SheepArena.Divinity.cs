using System.Collections.Generic;
using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        DivineFigure figure;

        // Model space uses the film's 640 x 360 composition as the rest projection.
        // Depth and rotation are applied before the camera projection.
        sealed class DivineFigure
        {
            const float Focus = 1100;
            const int Sides = 24;
            readonly Mesh mesh = new Mesh { name = "Celestial figure" };
            readonly Material material;
            readonly List<Vector3> vertices = new(17000);
            readonly List<Vector3> coordinates = new(17000);
            readonly List<int> triangles = new(100000);
            readonly GameObject root;
            readonly Vector4[] path = new Vector4[16];
            readonly float[] heights = new float[16];
            int count;
            float centerOffset;
            readonly List<Vector3> skullRest = new(11000);
            readonly List<Vector3> eyelidTravel = new(11000);
            readonly List<Vector3> skullUV = new(11000);
            readonly List<int> skullIndices = new(64000);
            public bool Visible { set => root.SetActive(value); }

            public DivineFigure(Material sky, Texture face)
            {
                mesh.MarkDynamic();
                BuildSkull();
                root = new GameObject("Celestial figure", typeof(MeshFilter), typeof(MeshRenderer));
                root.GetComponent<MeshFilter>().sharedMesh = mesh;
                material = new Material(sky) { mainTexture = face, renderQueue = 2450 };
                material.SetFloat("_Body",1);
                material.SetFloat("_Depth",1);
                var renderer = root.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

#if UNITY_EDITOR
            public bool HasPose(float time)
            {
                var stage=material.GetVector("_Stage");
                return root.activeInHierarchy && material.shader.isSupported &&
                    mesh.vertexCount>=skullRest.Count && (mesh.vertexCount>skullRest.Count)==(time>3.18f)
                    && (time<2.94f ? stage.w==0 : stage.w>.95f);
            }
#endif

            public void Release()
            {
                root.SetActive(false);
                DisposeCourierObject(root);
                DisposeCourierObject(mesh);
                DisposeCourierObject(material);
            }

            static Vector3 Project(float x,float y,float z)
            {
                float scale = 1 + z / Focus;
                return new Vector3((x-320)*scale,(110-y)*scale,z);
            }

            void Quad(int a,int stride)
            {
                triangles.Add(a); triangles.Add(a+1); triangles.Add(a+stride);
                triangles.Add(a+stride); triangles.Add(a+1); triangles.Add(a+stride+1);
            }

            // Horizontal sections of the skull, cheeks and tapering jaw.
            static readonly Vector3[] Skull = {
                new(320,-15,1),new(319,-8,39),new(318,7,58),new(318,29,71),
                new(318,53,75),new(319,79,73),new(321,99,70),new(323,116,63),
                new(324,136,53),new(327,157,35),new(330,174,16),new(330,179,1)
            };

            static float Bell(float x,float y) => Mathf.Exp(-x*x-y*y);

            void BuildSkull()
            {
                const int across=96;
                for(int j=0;j<=110;j++)
                {
                    float u=j*.1f;
                    int k=Mathf.Min(10,(int)u);
                    var section=Vector3.Lerp(Skull[k],Skull[k+1],u-k);
                    float y=section.y;
                    for(int i=0;i<=across;i++)
                    {
                        float theta=i*(2*Mathf.PI/across);
                        float front=Mathf.Cos(theta);
                        float x=section.x+section.z*Mathf.Sin(theta);
                        float mid=320+(y-70)*.092f;
                        float dx=Mathf.Abs(x-mid);
                        float lid=y-(115-.19f*(x-320)-.011f*(dx-28)*(dx-28));
                        float depth=(1-front)*section.z;
                        if(front>0)
                        {
                            depth+=9*Bell((dx-34)/20,lid/12)
                                -17*Bell((x-mid)/9,(y-135)/19)
                                -7*Bell((x-mid)/20,(y-155)/8)
                                -6*Bell((dx-39)/19,(y-129)/11);

                        }
                        var pos=Project(x,y,depth);
                        int a=skullRest.Count;
                        skullRest.Add(pos);
                        float fold = front>0 ? Bell((dx-34)/18,(lid+4)/6) : 0;
                        eyelidTravel.Add(new Vector3(0,3,-2)*fold);
                        skullUV.Add(new Vector3(x/640,1-y/360,1));
                        if(j<110 && i<across) Quad(a,across+1);
                    }
                }
                skullIndices.AddRange(triangles);
            }

            void Head(float t,float eyes,float reach)
            {
                var rotation=Quaternion.Euler(Mathf.Lerp(-9,3,eyes)-6*reach,
                    -3+5*reach,1.6f*Mathf.Sin(t*1.8f));
                var pivot=new Vector3(0,28,0);
                var offset=pivot+Vector3.up*(Mathf.Lerp(-7,1,eyes)-4*reach);
                for(int j=0;j<skullRest.Count;j++)
                    vertices.Add(offset+rotation*(skullRest[j]+eyelidTravel[j]*eyes-pivot));
                coordinates.AddRange(skullUV);
                triangles.AddRange(skullIndices);
            }

            void Joint(Vector3 p,float radius,float height)
            {
                path[count]=new Vector4(p.x,p.y,p.z,radius);
                heights[count++]=height;
            }

            // Sweep elliptical sections through wrist, palm and individual phalanges.
            void Sweep(float kind)
            {
                int steps=(count-1)*5;
                for(int j=0;j<=steps;j++)
                {
                    int k=Mathf.Min(j/5,count-2);
                    float t=j*.2f-k;
                    Vector4 a=path[Mathf.Max(0,k-1)], b=path[k], c=path[k+1], d=path[Mathf.Min(k+2,count-1)];
                    var q=2*a-5*b+4*c-d;
                    var r=3*(b-c)+d-a;
                    var center=b+.5f*t*(c-a+t*(q+t*r));
                    Vector3 tangent=(c-a+t*(2*q+3*t*r));
                    var side=Vector3.Cross(tangent,Vector3.up).normalized;
                    var top=Vector3.Cross(side,tangent).normalized;
                    float h=Mathf.Lerp(heights[k],heights[k+1],t);
                    for(int i=0;i<=Sides;i++)
                    {
                        float angle=i*(2*Mathf.PI/Sides);
                        int index=vertices.Count;
                        vertices.Add((Vector3)center+side*(center.w*Mathf.Cos(angle))+top*(h*Mathf.Sin(angle)));
                        coordinates.Add(new Vector3(i/(float)Sides,j/(float)steps,kind));
                        if(j<steps && i<Sides) Quad(index,Sides+1);
                    }
                }
                count=0;
            }

            static readonly Vector3[] Tips = {
                new(228,228,-683), new(263,265,-734), new(324,284,-763), new(393,292,-780)
            };

            void Hand(float t,float reach)
            {
                float slide=1-reach;
                float lift=16*Mathf.Sin(reach*Mathf.PI);
                Vector3 At(float x,float y,float z) =>
                    Project(x+slide*265,y-slide*17-lift,z+slide*240)
                    +Vector3.up*(centerOffset*(z+slide*240)/Focus);
                Joint(At(780,123,-155),56,49);
                Joint(At(660,153,-237),47,42);
                Joint(At(589,170,-295),38,34);
                Joint(At(525,192,-376),25,22);
                Joint(At(475,205,-428),21,17);
                Joint(At(439,216,-479),29,17);
                Joint(At(398,223,-532),38,16);
                Joint(At(379,225,-555),31,11);
                Joint(At(370,226,-560),0,0);
                Sweep(2);

                // Thumb opposes the fingers beneath the far edge of the palm.
                Joint(At(448,219,-466),11,10);
                Joint(At(409,236,-477),10,9);
                Joint(At(367,252+slide*10,-494),10,10);
                Joint(At(336,264+slide*20,-532),8,8);
                Joint(At(307,273+slide*26,-562),6,6);
                Joint(At(300,274+slide*26,-567),0,0);
                Sweep(3);

                for(int i=0;i<4;i++)
                {
                    var tip=Tips[i];
                    float bend=1-CreatorEase((t-3.88f-.085f*i)/1.16f);
                    var start=At(358+19*i,212+6*i,-510-25*i);
                    var end=At(tip.x+37*bend,tip.y+42*bend,tip.z+67*bend);
                    float size=i==3? .71f : .86f;
                    var arch=Vector3.up*(3+11*bend);
                    Joint(start+new Vector3(19,-2,22),10*size,9*size);
                    Joint(start,9*size,8*size);
                    Joint(Vector3.Lerp(start,end,.28f)+arch*.76f,7*size,6.2f*size);
                    Joint(Vector3.Lerp(start,end,.46f)+arch,7.6f*size,7*size);
                    Joint(Vector3.Lerp(start,end,.67f)+arch*.74f,5.8f*size,5.7f*size);
                    Joint(Vector3.Lerp(start,end,.77f)+arch*.57f,6*size,5.9f*size);
                    Joint(Vector3.Lerp(start,end,.93f)+arch*.15f,5*size,4.8f*size);
                    Joint(Vector3.Lerp(start,end,.979f),3.2f*size,3.1f*size);
                    Joint(end,0,0);
                    Sweep(3);
                }
            }

            public void Pose(Camera camera, Vector4 stage)
            {
                float t=stage.z;
                Visible=t>1.76f && t<5.53f;
                if(!root.activeSelf) return;
                float eyes=CreatorEase((t-2.94f)/.42f);
                float reach=CreatorEase((t-3.28f)/1.98f);
                stage.w=eyes;
                material.SetVector("_Stage",stage);
                float distance=Mathf.Min(27,camera.farClipPlane*.65f);
                float height=2*distance*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
                var cam=camera.transform;
                root.transform.SetPositionAndRotation(cam.position+cam.forward*distance+cam.up*(height*.105f),cam.rotation);
                root.transform.localScale=new Vector3(height*stage.y/640,height*stage.y/640,distance/Focus);
                vertices.Clear(); coordinates.Clear(); triangles.Clear();
                Head(t,eyes,reach);
                if(t>3.18f)
                {
                    centerOffset=.105f*640/stage.y;
                    Hand(t,reach);
                    // Move the arm through the orbit without changing its apparent size.
                    float proximity=Mathf.Lerp(1,.42f,reach);
                    var origin=new Vector3(0,-centerOffset,-Focus);
                    for(int j=skullRest.Count;j<vertices.Count;j++)
                        vertices[j]=Vector3.Lerp(origin,vertices[j],proximity);
                }
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,coordinates);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
            }
        }
    }
}
