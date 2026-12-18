using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Preserve the wool density of the five-height ball (480 * 6² / 5²).
        public const int ShellLimit = 691;
        const float MaxRadiusInHeights = 3f;
        const float CameraMaxRadiusInHeights = 2.5f;
        const float StartDiameter = 1.05f;

        public static float FlockDiameter(int count)
        {
            if (count <= 0) return 0;
            float fraction = Mathf.InverseLerp(1, SheepRound.MaxSheep, count);
            return Mathf.Lerp(StartDiameter, 2 * MaxRadiusInHeights, Mathf.Sqrt(fraction));
        }
        readonly Vector3[] surface = new Vector3[ShellLimit];
        readonly Transform[] wool = new Transform[ShellLimit];
        readonly List<(Sheep animal,float left)> departures = new();
        Adventure.Player.ShepherdAnimator shepherdPose;
        Mesh shellMesh;
        Transform ball;
        float radius, unitSize;
        int visibleWool, lastCount;

        void ResetRollingFlock()
        {
            foreach (var d in departures)
                if (d.animal.Agent) Destroy(d.animal.Agent.gameObject);
            departures.Clear();
            foreach(var b in burst) if (b.Part) b.Part.gameObject.SetActive(false);
            if (ball) ball.gameObject.SetActive(false);
            radius = 0;
            lastCount = 0;
            player.FlockPivotDistance = 0;
            if (orbit) { orbit.DistanceOverride = 4.5f; orbit.FlockFocus = Vector3.zero; }
        }

        // Bake once. Every visible sheep shares this pose and material, with no agent or animator.
        void BuildShell()
        {
            var source = Instantiate(sheepModel, transform);
            var renderer = source.GetComponentInChildren<Renderer>();
            shellMesh = new Mesh { name = "Wool shell pose" };
            if (renderer is SkinnedMeshRenderer skin) skin.BakeMesh(shellMesh);
            else
            {
                Destroy(shellMesh);
                shellMesh = Instantiate(renderer.GetComponent<MeshFilter>().sharedMesh);
            }
            var verts = shellMesh.vertices;
            var bounds = shellMesh.bounds;
            float width = Mathf.Max(.001f, Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z));
            for (int i=0;i<verts.Length;i++)
                verts[i] = renderer.transform.rotation * (verts[i]-bounds.center) / width;
            shellMesh.vertices = verts;
            shellMesh.RecalculateBounds();
            shellMesh.RecalculateNormals();
            source.SetActive(false);
            Destroy(source);
            ball = new GameObject("Rolling flock").transform;
            ball.SetParent(transform,false);
            float maximum = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y) * MaxRadiusInHeights;
            unitSize = maximum * Mathf.Sqrt(4*Mathf.PI/ShellLimit) * 1.65f;
            // Greedy farthest-first ordering keeps earlier occupants in their original slots.
            var points = new Vector3[ShellLimit];
            var distances = new float[ShellLimit];
            for (int i=0;i<ShellLimit;i++)
            {
                float y = 1-(2f*i+1)/ShellLimit, r = Mathf.Sqrt(1-y*y);
                points[i] = new Vector3(r*Mathf.Cos(i*2.399963f),y,r*Mathf.Sin(i*2.399963f));
            }
            for (int i=0;i<ShellLimit;i++)
            {
                int best=i;
                float separation=-1;
                for (int j=i;j<ShellLimit;j++)
                {
                    float gap = i==0 ? 4f : Mathf.Min(distances[j],(points[i-1]-points[j]).sqrMagnitude);
                    distances[j]=gap;
                    if (gap>separation) { best=j; separation=gap; }
                }
                (points[i],points[best])=(points[best],points[i]);
                (distances[i],distances[best])=(distances[best],distances[i]);
                surface[i] = points[i];

            }
        }

        Transform ShellPart(Transform parent)
        {
            var go = new GameObject("Wool",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = shellMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = wildModelMaterial;
            go.transform.localScale = Vector3.one * unitSize;
            return go.transform;
        }

        void UpdateRollingFlock()
        {
            if (Round.Status == RoundStatus.Paused) return;
            if (!shepherdPose) shepherdPose = player.GetComponentInChildren<Adventure.Player.ShepherdAnimator>();
            if (shepherdPose) shepherdPose.PushingFlock = Round.Status == RoundStatus.Playing && Round.SheepCount > 0 && !MiniGame;
            if (Round.Status != RoundStatus.Playing)
            {
                if (ball && (ball.gameObject.activeSelf || lastCount!=0 || departures.Count>0)) ResetRollingFlock();
                return;
            }
            var feet = player.FootPosition;
            int count = Round.SheepCount;
            float height = SelectedPlayerCharacter.ShepherdHeight * Mathf.Abs(player.transform.lossyScale.y);
            float maxRadius = MaxRadiusInHeights * height;
            float target = height * .5f * FlockDiameter(count);
            if (!ball && sheepModel && wildModelMaterial) BuildShell();
            if (!ball) return;
            float dt = Time.deltaTime;
            float oldRadius = radius;
            if (lastCount != count) FlockBurst(count > lastCount, Mathf.Min(12,Mathf.Abs(count-lastCount)),feet);
            if (count <= 0) radius = 0;
            else radius = lastCount <= 0 ? target : Mathf.MoveTowards(radius,target,dt*height*2);
            // Map the actual growth back to the old five-height camera curve.
            float initial = height * StartDiameter * .5f;
            float cameraRadius = count <= 0 ? 0 : Mathf.Lerp(initial,height * CameraMaxRadiusInHeights,
                Mathf.InverseLerp(initial,maxRadius,radius));
            if (orbit && !MiniGame && !RocketViewActive)
                orbit.DistanceOverride = Mathf.Lerp(orbit.DistanceOverride,4.5f + cameraRadius*1.55f,1-Mathf.Exp(-2*dt));
            ball.gameObject.SetActive(count>0);
            player.FlockPivotDistance = 0;
            Vector3 framing = Vector3.zero;
            if (count>0)
            {
                var forward = Vector3.ProjectOnPlane(player.RocketVisuals.forward,Vector3.up).normalized;
                var center = feet + Vector3.up * radius;
                float offset = radius + playerCapsule.bounds.extents.x;
                if (Physics.SphereCast(center,radius*.85f,forward,out var hit,offset,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(player.transform)) offset = hit.distance;
                if (!MiniGame && !RocketViewActive)
                {
                    player.FlockPivotDistance = offset;
                    float cameraOffset = Mathf.Min(offset, cameraRadius + playerCapsule.bounds.extents.x);
                    framing = forward * (cameraOffset*.75f) + Vector3.up*(cameraRadius*.65f);
                }
                Vector3 previous = ball.position;
                ball.position = center + forward*offset;
                Vector3 step = Vector3.ProjectOnPlane(ball.position-previous,Vector3.up);
                if (lastCount>0 && step.sqrMagnitude<4)
                    ball.Rotate(Vector3.Cross(Vector3.up,step),Mathf.Min(220*dt,step.magnitude/radius*Mathf.Rad2Deg),Space.World);
                int wanted = Mathf.Clamp(Mathf.RoundToInt(ShellLimit*radius*radius/(maxRadius*maxRadius)),1,ShellLimit);
                while (visibleWool>wanted) wool[--visibleWool].gameObject.SetActive(false);
                while (visibleWool<wanted)
                {
                    int index=visibleWool++;
                    if (!wool[index])
                    {
                        var part=wool[index]=ShellPart(ball);
                        part.localRotation=Quaternion.FromToRotation(Vector3.up,surface[index])
                            * Quaternion.Euler(0,index*137.5f,0) * Quaternion.Euler(index%3==0 ? 55 : -52,0,0);
                    }
                    else wool[index].gameObject.SetActive(true);
                }
                if (oldRadius != radius)
                    for (int i=0;i<wanted;i++)
                        wool[i].localPosition = surface[i] * (radius-unitSize*.34f);
            }
            TickBurst(dt);
            if (orbit) orbit.FlockFocus = Vector3.Lerp(orbit.FlockFocus,framing,1-Mathf.Exp(-7*dt));
            lastCount = count;
        }

        struct LooseWool
        {
            internal Transform Part;
            internal Vector3 Origin, Travel;
            internal float Age;
            internal bool Joining;
        }
        readonly LooseWool[] burst = new LooseWool[24];
        int nextPart;

        void FlockBurst(bool joining,int amount,Vector3 feet)
        {
            if (lastCount<=0 && Round.SheepCount<=0) return;
            for (int i=0;i<amount;i++)
            {
                ref var bit = ref burst[nextPart++ % burst.Length];
                if (!bit.Part) bit.Part=ShellPart(transform);
                bit.Part.gameObject.SetActive(true);
                bit.Age=0;
                bit.Joining=joining;
                var dir=Quaternion.Euler(0,137.5f*nextPart,0)*Vector3.forward;
                bit.Origin=joining ? feet+dir*(radius+.5f) : ball.position+dir*radius*.7f;
                bit.Travel=dir*.68f+Vector3.up*.18f;
            }
        }

        void TickBurst(float dt)
        {
            for (int i=0;i<burst.Length;i++)
            {
                ref var bit=ref burst[i];
                if (!bit.Part || !bit.Part.gameObject.activeSelf) continue;
                bit.Age+=dt;
                float t=Mathf.Clamp01(bit.Age/.36f);
                if (t>=1) { bit.Part.gameObject.SetActive(false); continue; }
                bit.Part.position = Vector3.Lerp(bit.Origin,bit.Joining?ball.position:bit.Origin+bit.Travel,t)
                    + Vector3.up*(.52f*Mathf.Sin(t*Mathf.PI));
                bit.Part.localScale=Vector3.one*unitSize*(1-t*t);
            }
        }

        bool TouchesBall(Vector3 position,bool collect)
        {
            if (!ball || !ball.gameObject.activeSelf || Round.SheepCount<=0) return false;
            float reach = collect ? radius : playerCapsule.bounds.extents.x;
            var delta = position - ball.position;
            return delta.y >= -radius-.08f && delta.y <= radius &&
                Vector3.ProjectOnPlane(delta,Vector3.up).sqrMagnitude <= (reach+.12f)*(reach+.12f)
                && !Physics.Linecast(ball.position,position+Vector3.up*.16f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        void SendWolfAway(Sheep s,Vector3 feet)
        {
            s.NameTag = null;
            if (s.Model) s.Model.forceRenderingOff=true;
            if (s.Wolf) s.Wolf.enabled=true;
            if (shellMesh)
            {
                var lamb=ShellPart(s.Visual);
                lamb.localPosition=new Vector3(0,.46f,.64f);
                lamb.localScale=Vector3.one*.23f;
                lamb.localRotation=Quaternion.Euler(0,90,0);
            }
            var agent=s.Agent;
            Vector3 away=Vector3.ProjectOnPlane(agent.transform.position-feet,Vector3.up).normalized;
            if (away.sqrMagnitude<.1f) away=-player.RocketVisuals.forward;
            s.Visual.rotation=Quaternion.LookRotation(away);
            if (agent.isOnNavMesh)
            {
                agent.isStopped=false;
                agent.speed=SheepRunSpeed;
                if (NavMesh.SamplePosition(agent.transform.position+away*5,out var spot,3,agent.areaMask))
                    agent.SetDestination(spot.position);
            }
            departures.Add((s,1.5f));
        }

        void TickDepartures()
        {
            for (int i=departures.Count-1;i>=0;i--)
            {
                var d=departures[i];
                d.left-=Time.deltaTime;
                if (d.left>0 && Round.Side==Polarity.Chase) { departures[i]=d; continue; }
                if (d.animal.Agent) Destroy(d.animal.Agent.gameObject);
                departures.RemoveAt(i);
            }
        }
    }
}
