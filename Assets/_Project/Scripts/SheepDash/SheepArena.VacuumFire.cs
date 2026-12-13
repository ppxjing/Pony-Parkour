using UnityEngine;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        Material flameMaterial, emberMaterial;
        Mesh flameWall;
        Transform fireCurtain;
        AudioSource rally;
        AudioClip crash, crowdCheer;
        bool vacuumAudioPaused, touching;
        int dents;
        float frictionBudget;
        readonly System.Random sparkRandom = new System.Random();
        float SparkRange(float low,float high) => Mathf.Lerp(low,high,(float)sparkRandom.NextDouble());
        Vector3 lastHostTrack, lastViewerTrack;

        void StartInferno()
        {
            blastInk = new Material(Resources.Load<Shader>("ToyDash/VacuumFinalBlast"));
            vacuumBoom = Resources.Load<AudioClip>("ToyDash/VacuumBoom");
            dents = 0;
            frictionBudget = 0;
            touching = vacuumAudioPaused = false;
            lastHostTrack = lastViewerTrack = Vector3.zero;
            flameMaterial = new Material(Resources.Load<Shader>("ToyDash/VacuumInferno"));
            emberMaterial = new Material(Resources.Load<Shader>("ToyDash/VacuumSparks"));
            sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = emberMaterial;
            var wall = new GameObject("Fire curtain",typeof(MeshFilter),typeof(MeshRenderer));
            fireCurtain = wall.transform;
            fireCurtain.SetParent(vacuumRoot,false);
            const int segments = 128;
            var vertices = new Vector3[(segments+1)*2];
            var uv = new Vector2[vertices.Length];
            var indices = new int[segments*6];
            for (int i=0;i<=segments;i++)
            {
                float u = (float)i/segments;
                var outward = Quaternion.Euler(0,360*u,0)*Vector3.forward;
                int k = i*2;
                vertices[k] = outward*arenaRadius*1.055f;
                float height = Mathf.Lerp(1.08f,1.42f,Mathf.SmoothStep(0,1,(outward.z+.85f)*.73f));
                vertices[k+1] = vertices[k]+(outward*.46f+Vector3.up*height)*discSize;
                uv[k] = new Vector2(u,0);
                uv[k+1] = new Vector2(u,1);
                if (i == segments) break;
                int t = i*6;
                indices[t] = k;
                indices[t+1] = indices[t+3] = k+1;
                indices[t+2] = indices[t+4] = k+2;
                indices[t+5] = k+3;
            }
            flameWall = new Mesh { name="Duel fire", vertices=vertices, uv=uv, triangles=indices };
            wall.GetComponent<MeshFilter>().sharedMesh = flameWall;
            wall.GetComponent<MeshRenderer>().sharedMaterial = flameMaterial;
            rally = vacuumRoot.gameObject.AddComponent<AudioSource>();
            crowdCheer = Resources.Load<AudioClip>("ToyDash/VacuumCheer");
            crash = Resources.Load<AudioClip>("ToyDash/VacuumCrash");
            rally.clip = Resources.Load<AudioClip>("ToyDash/VacuumRally");
            rally.loop = true;
            rally.priority = 36;
            rally.volume = .52f * feedbackAudio.Music;
            vacuumAudioPaused = false;
            rally.Play();
        }

        void PauseVacuumAudio(bool paused)
        {
            if (!rally || paused == vacuumAudioPaused) return;
            vacuumAudioPaused = paused;
            if (paused) rally.Pause();
            else rally.UnPause();
        }

        void StopInferno()
        {
            if (rally) rally.Stop();
            if (blastInk) Destroy(blastInk);
            if (flameWall) Destroy(flameWall);
            if (flameMaterial) Destroy(flameMaterial);
            if (emberMaterial) Destroy(emberMaterial);
        }

        void UpdateInferno(float unfold,float dt)
        {
            PauseVacuumAudio(false);
            rally.volume = .52f*feedbackAudio.Music*Mathf.Clamp01(vacuumResultTime*3);
            flameMaterial.SetFloat("_Age",duelAge);
            flameMaterial.SetFloat("_Pulse",hitPulse);
            flameMaterial.SetFloat("_Fade",unfold*Mathf.Clamp01(vacuumResultTime*4));
            var wall = fireCurtain;
            wall.localScale = new Vector3(unfold,unfold*(1+hitPulse*.68f),unfold);
            DrawGrind(hostDisc,ref lastHostTrack);
            DrawGrind(viewerDisc,ref lastViewerTrack);
            if (touching && !loser && hitPulse < .25f)
            {
                frictionBudget += dt*(44+8*dents);
                int count = Mathf.Min(12,(int)frictionBudget);
                frictionBudget -= (int)frictionBudget;
                sparks.transform.position = (hostDisc.position+viewerDisc.position)*.5f+Vector3.up*discSize*.24f;
                sparks.Emit(count);
            }
        }

        void DrawGrind(Transform car,ref Vector3 last)
        {
            Vector3 delta = car.position-last;
            if (last == Vector3.zero) { last = car.position; return; }
            bool boost = car == hostDisc && dashLeft > 0;
            int count = Mathf.Min(32,Mathf.FloorToInt(delta.magnitude/discSize*(boost ? 72 : 36)));
            if (count == 0) return;
            for (int i=0;i<count;i++)
            {
                float side = i%2 == 0 ? 1 : -1;
                var offset = car.right*(side*.31f)-car.forward*.31f+Vector3.up*.07f;
                var velocity = -delta.normalized*SparkRange(.5f,2.8f)+Vector3.up*SparkRange(.25f,1.7f)+car.right*side*SparkRange(.2f,1.4f);
                var ember = new ParticleSystem.EmitParams
                {
                    position = Vector3.Lerp(last,car.position,(i+1f)/count)+offset*discSize,
                    velocity = velocity*discSize,
                    startLifetime = SparkRange(.14f,.35f),
                    startSize = SparkRange(.024f,.062f)*discSize,
                    startColor = boost ? new Color(.15f,.9f,1) : new Color(1,.35f,.025f)
                };
                sparks.Emit(ember,1);
            }
            last = car.position;
        }

        void ScarDisc(Transform car,Vector3 direction)
        {
            // Branching fractures run from the contact-side rim into the painted lid.
            var heading = Quaternion.LookRotation(car.InverseTransformDirection(direction))*Quaternion.Euler(0,(dents-1)*47,0);
            var crack = new GameObject("Fracture").AddComponent<LineRenderer>();
            crack.transform.SetParent(car,false);
            crack.useWorldSpace = false;
            crack.sharedMaterial = vacuumLineMaterial;
            crack.startColor = crack.endColor = new Color(.065f,.029f,.025f);
            crack.startWidth = discSize*.047f;
            crack.endWidth = discSize*.009f;
            crack.positionCount = 7;
            for (int i=0;i<7;i++)
            {
                float zig = (i%2==0 ? 1 : -1)*.033f;
                var point = new Vector3(zig,car == viewerDisc ? .365f : .311f,.48f-i*(.044f+.004f*dents));
                crack.SetPosition(i,heading*point*discSize);
            }
            if (dents < 2) return;
            var chip = VacuumPart(car,PrimitiveType.Cube,new Vector3(.14f,.065f,.12f)*discSize,
                heading*new Vector3(.07f,car == viewerDisc ? .35f : .284f,.36f)*discSize,new Color(.08f,.06f,.05f));
            chip.localRotation = heading*Quaternion.Euler(-16,25,0);
            if (dents >= 3)
            {
                var core = VacuumPart(chip,PrimitiveType.Cube,new Vector3(.72f,.18f,.4f),Vector3.up*.54f,new Color(1,.23f,.02f));
                core.GetComponent<Renderer>().sharedMaterial = vacuumLineMaterial;
            }
        }
    }
}
