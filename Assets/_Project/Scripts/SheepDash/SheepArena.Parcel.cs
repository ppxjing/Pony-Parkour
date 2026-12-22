using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private sealed class Parcel
        {
            public Transform Root;
            public readonly Transform[] Flaps = new Transform[4];
            public float NextPull, Trigger = float.PositiveInfinity, LastPull = -10;
            public float GroundAge => Age - Launch - FlightTime;
            public float SinceTrigger => Age - Trigger;
            public Vector3 Floor;
            public Quaternion Facing;
            public float Age, Launch;
            public Vector3 Origin, Bend;
            public LineRenderer Ribbon;
            public Transform Impact, Spark, Wave;
            public bool ReturnToGate;
            public Transform ExitGate;
            public int Packed;
            public float ScoreTime;
            public int Points;
            public bool Landed, Open;
            public readonly List<ParcelFlight> Flights = new();
        }

        private sealed class ParcelFlight
        {
            public Sheep Animal;
            public Vector3 From, To;
            public float Start, ArcOffset;
            public LineRenderer Trail;
            public bool Settled, Supplemental;
        }

        private readonly List<Parcel> parcels = new();
        internal Transform LatestParcel => parcels.Count == 0 ? null : parcels[^1].Root;

        internal bool ParcelProjection(Transform box, out Vector2 center, out float radius)
        {
            center = default;
            radius = 0;
            if (!view || !box || !box.gameObject.activeInHierarchy) return false;
            Vector3 point = box.TransformPoint(Vector3.up * (.36f * WorldGiftScale));
            Vector3 projected = view.WorldToViewportPoint(point);
            if (projected.z <= view.nearClipPlane)
            {
                center = new Vector2(projected.x > .5f ? 0 : 1, .5f);
                return true;
            }
            center = projected;
            radius = view.WorldToViewportPoint(point + view.transform.right * (.67f * box.lossyScale.x * WorldGiftScale)).x - center.x;
            return true;
        }
        private const int ParcelCapacity = 175;
        private const float DropDelay = .38f;
        private const float CollectionTime = 3f;
        private const float DispatchDelay = CollectionTime + 1f;
        private const float DispatchTime = 2.65f;
        private const float PullInterval = CollectionTime / (ParcelCapacity + 10);
        private const float ParcelLaunchInterval = 1.5f / ParcelCapacity;
        internal const int ParcelCapacityInScene = 3;
        private int pendingParcelGroups;

        internal void QueueParcelGroup() => pendingParcelGroups++;

        private readonly Collider[] parcelObstacles = new Collider[24];

        private bool ParcelFits(Vector3 floor, Quaternion facing)
        {
            // Check the walls and the space swept by the flaps separately.
            bool Clear(float height, float halfHeight, float width)
            {
                int count = Physics.OverlapBoxNonAlloc(floor + Vector3.up*height,
                    new Vector3(width,halfHeight,width),parcelObstacles,facing,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                if (count == parcelObstacles.Length) return false;
                for (int i=0;i<count;i++)
                    if (!parcelObstacles[i].GetComponentInParent<NavMeshAgent>()) return false;
                return true;
            }
            return Clear(1.45f,1.32f,1.96f) && Clear(3.42f,.87f,3.05f);
        }

        private void DropParcelGroup()
        {
            Vector3 feet = GroundBelowPlayer(player.FootPosition);
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            Vector3 forward = ViewForward();
            Vector3 right = Vector3.Cross(Vector3.up,forward);
            var facing = Quaternion.LookRotation(-forward)*Quaternion.Euler(0,16,0);
            float scale = WorldGiftScale;
            float margin = 2.8f * scale;
            for (int attempt = 0; attempt < 160; attempt++)
            {
                Vector3 probe;
                if (attempt < 9)
                {
                    // Leave room on both sides even when the next gift arrives later.
                    int lane = (attempt % 3) switch { 1 => -1, 2 => 1, _ => 0 };
                    float depth = (attempt / 3) switch { 1 => 4.8f, 2 => 8f, _ => 6f };
                    if (scale > 1f && attempt < 6)
                    {
                        float flank = attempt % 2 == 0 ? 1f : -1f;
                        var entry = forward * (4f - 3f * (attempt / 2)) + right * (flank * 7.2f);
                        probe = feet + GiftFlankOffset(feet, entry, right * flank, margin + .6f);
                    }
                    else probe = feet + forward * depth + right * (lane * 7.2f);
                }
                else
                {
                    // Search nearby gaps first, then a wider ring for crowded rooms.
                    float angle = attempt < 40 ? Random.Range(-57f,57f) : attempt * 137.508f;
                    float radius = attempt < 120 ? Random.Range(4.8f,11f) : Random.Range(11f,15f);
                    probe = feet + Quaternion.Euler(0,angle,0)*forward*radius;
                }
                probe = feet + GiftOffset(feet, probe - feet, margin + .6f);
                if (!NavMesh.SamplePosition(probe,out var hit,1.6f,filter)) continue;
                Vector3 floor = hit.position;
                if (Mathf.Abs(floor.y-feet.y)>1.25f || (floor-feet).sqrMagnitude < 18f ||
                    !ClearOfFlock(floor, margin)) continue;
                bool occupied = false;
                foreach (var other in parcels)
                    if ((other.Floor - floor).sqrMagnitude < 6.4f * 6.4f * scale * scale) { occupied = true; break; }
                if (occupied) continue;
                float lateral = Vector3.Dot(right,floor-feet);
                if (Vector3.Dot(forward,floor-feet)<0 && Mathf.Abs(lateral)<3.4f) continue;
                if (!ParcelFits(floor,facing)) continue;
                Vector3 origin = BeginDelivery(feet);
                var box = new Parcel { Floor = floor, Root = GiftRoot("Parcel Trap") };
                box.Facing = facing;
                box.Origin = origin;
                box.Bend = right * Mathf.Sign(lateral) * 1.6f;
                box.Launch = DropDelay;
                box.Root.SetPositionAndRotation(origin, box.Facing);
                box.Ribbon = DeliveryLine(box.Root, 20, .115f);
                box.Root.gameObject.SetActive(false);
                box.Root.localScale = Vector3.one * CartonSize;
                BuildTrapCarton(box);
                parcels.Add(box);
                // Parcels spawn in the arena's LateUpdate, after the HUD visibility check.
                RefreshMonumentVisibility();
                nextParcelAttempt = parcelClock + 1.5f;
                pendingParcelGroups--;
                GiftStarted?.Invoke(ToyGiftQueue.ParcelSlot, 1);
#if UNITY_EDITOR
                LabApplied[ToyGiftQueue.ParcelSlot] += 1;
#endif
                GiftCue(ToyGiftQueue.ParcelSlot);
                if (Round.Side == Polarity.Chase) StartParcelShield();
                return;
            }
        }

        private float nextParcelAttempt;
        private Mesh cartonShell, cartonFlap;
        private Material cartonInk;

        private void BuildTrapCarton(Parcel box)
        {
            if (!cartonShell)
            {
                cartonInk = new Material(Resources.Load<Shader>("ToyDash/ParcelKraft"));
                cartonShell = CartonMesh(false);
                cartonFlap = CartonMesh(true);
            }
            Transform Piece(string label, Mesh mesh)
            {
                var piece = new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
                piece.transform.SetParent(box.Root,false);
                piece.GetComponent<MeshFilter>().sharedMesh = mesh;
                piece.GetComponent<MeshRenderer>().sharedMaterial = cartonInk;
                return piece.transform;
            }
            Piece("Express carton",cartonShell);
            for(int i=0;i<4;i++)
            {
                var hinge = box.Flaps[i] = Piece("Fold",cartonFlap);
                hinge.localRotation = Quaternion.Euler(0,i*90,0);
                hinge.localPosition = hinge.localRotation * new Vector3(0,i%2==0?.714f:.689f,.49f);
            }
        }

        private static Mesh CartonMesh(bool flap)
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var corners = cube.vertices;
            var indices = cube.triangles;
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            var colors = new List<Color>();
            var rotation = Quaternion.identity;
            void Panel(Vector3 offset, Vector3 scale, Color color)
            {
                int start = vertices.Count;
                foreach(var v in corners)
                {
                    vertices.Add(rotation*(offset+Vector3.Scale(v,scale)));
                    colors.Add(color);
                }
                foreach(int index in indices) faces.Add(start+index);
            }
            var tape = new Color(.02f,.64f,.82f);
            var paper = new Color(1,.94f,.81f);
            var ink = new Color(.23f,.105f,.065f);
            if(flap)
            {
                Panel(Vector3.back*.244f,new Vector3(.977f,.018f,.486f),new Color(.96f,.7f,.44f));
                Panel(Vector3.back*.244f,new Vector3(.134f,.022f,.489f),tape);
                Panel(new Vector3(0,.011f,-.452f),new Vector3(.979f,.004f,.072f),tape);
            }
            else
            {
                Panel(Vector3.up*.035f,new Vector3(.99f,.07f,.99f),new Color(.36f,.18f,.07f));
                for(int i=0;i<4;i++)
                {
                    rotation=Quaternion.Euler(0,i*90,0);
                    Panel(new Vector3(0,.35f,.48f),new Vector3(.96f,.7f,.04f),new Color(.87f,.575f,.31f));
                    Panel(new Vector3(0,.35f,.502f),new Vector3(.135f,.7f,.008f),tape);
                    Panel(new Vector3(0,.665f,.503f),new Vector3(.96f,.014f,.008f),new Color(.97f,.73f,.47f));
                    Panel(new Vector3(-.306f,.46f,.505f),new Vector3(.25f,.17f,.01f),paper);
                    for(int j=0;j<7;j++)
                        Panel(new Vector3(-.399f+j*.031f,.475f,.513f),new Vector3(j%3==0?.022f:.01f,.081f,.007f),ink);
                    Panel(new Vector3(-.306f,.405f,.514f),new Vector3(.21f,.011f,.007f),ink);
                    // Wool, ears and face form a sheep seal on every side.
                    Panel(new Vector3(0,.37f,.515f),new Vector3(.29f,.21f,.02f),paper);
                    Panel(new Vector3(0,.38f,.53f),new Vector3(.35f,.056f,.02f),ink);
                    Panel(new Vector3(0,.34f,.54f),new Vector3(.18f,.16f,.02f),ink);
                    Panel(new Vector3(0,.43f,.55f),new Vector3(.205f,.074f,.015f),paper);
                    for(int eye=-1;eye<=1;eye+=2)
                        Panel(new Vector3(.044f*eye,.35f,.56f),new Vector3(.025f,.035f,.015f),paper);
                    // Paired upright shipping marks on the opposite corner.
                    for(int j=0;j<2;j++)
                    {
                        float x=.275f+j*.078f;
                        Panel(new Vector3(x,.164f,.506f),new Vector3(.021f,.09f,.006f),ink);
                        for(int k=0;k<3;k++)
                            Panel(new Vector3(x,.212f+.013f*k,.506f),new Vector3(.058f-.018f*k,.014f,.006f),ink);
                    }
                    Panel(new Vector3(.314f,.1f,.506f),new Vector3(.155f,.014f,.006f),ink);
                }
            }
            var mesh=new Mesh { name=flap?"Express fold":"Express shell" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(faces,0);
            mesh.SetColors(colors);
            mesh.RecalculateNormals();
            return mesh;
        }

        private float parcelClock;
        private void TickParcels()
        {
            parcelClock += Time.deltaTime;
            TickDelivery();
            TickParcelShield();
            if (!HoldFieldStarts && !PremiumActive && pendingParcelGroups > 0 && parcels.Count < ParcelCapacityInScene && parcelClock >= nextParcelAttempt)
            {
                nextParcelAttempt = parcelClock + .5f;
                DropParcelGroup();
            }
            float focus = 0;
            for (int i = parcels.Count-1; i >= 0; i--)
            {
                var box = parcels[i];
                box.Age += Time.deltaTime;
                float intro = Mathf.SmoothStep(0,1,(box.Age-.64f)/.95f);

                float overview = Round.Side == Polarity.Chase ? 1f :
                    Mathf.SmoothStep(1,.52f,(box.GroundAge-3.4f)/1.15f);
                float outro = box.Open ? Mathf.SmoothStep(1,0,(box.SinceTrigger-1.12f)/.85f) : 1f;
                float weight = intro * overview * outro;
                bool strongest = weight > focus;
                focus = Mathf.Max(focus, weight);
                if (orbit && strongest) orbit.ParcelOffset = Vector3.ClampMagnitude(
                    Vector3.ProjectOnPlane(box.Floor-player.FootPosition,Vector3.up)*.42f,3.1f) + Vector3.up*.9f;
                float drop = Mathf.Clamp01((box.Age - box.Launch) / FlightTime);
                AnimateDelivery(box, drop);
                if (!box.Landed && drop >= 1)
                {
                    box.Landed = true;
                    LandingBurst(box);
                }
                if (!box.Landed) continue;
                if (box.Open && box.SinceTrigger >= DispatchTime && (box.ReturnToGate || box.Flights.Count == 0))
                {
                    if (box.ReturnToGate) ReturnParcelFlock(box);
                    LiveMetrics.Current?.Done(ToyGiftQueue.ParcelSlot);
                    RemoveParcel(box);
                    parcels.RemoveAt(i);
                    continue;
                }
                // Keep packing on slow frames until every slot has an actual sheep.
                int budget = 12;
                while (!box.Open && budget-- > 0 && box.GroundAge >= box.NextPull &&
                    box.Flights.Count < ParcelCapacity) PullIntoParcel(box);
                TickParcelFlights(box);
                // Show the packed sheep briefly before the automatic payout or return.
                if (!box.Open && box.GroundAge >= DispatchDelay && box.Packed == ParcelCapacity &&
                    box.Age >= box.LastPull + PullSeconds + .72f)
                    DispatchParcel(box, Round.Side == Polarity.Chase);
                AnimateFolds(box);
            }
            if (orbit) orbit.ParcelFocus = focus;
        }

        private GUIStyle parcelScoreStyle, parcelCountStyle;

        private void DrawParcelCount(Parcel box)
        {
            if (!box.Landed || (box.Open && !box.ReturnToGate) || box.SinceTrigger > 1.65f) return;
            var pos = view.WorldToScreenPoint(box.Root.position + Vector3.up*(box.Open ? 1.5f * GiftModelScale : CartonSize));
            if (pos.z <= 0 || pos.x < 0 || pos.x > Screen.width || pos.y < 0) return;
            string label = box.Open ? $"{GameLanguage.T("SENT AWAY")}   × {box.Packed}" :
                box.GroundAge < CollectionTime || box.Packed < ParcelCapacity ? $"{GameLanguage.T("PACKING")}   × {box.Packed}" :
                Round.Side == Polarity.Chase ? $"{GameLanguage.T("WOLVES")}   × {box.Packed}" : $"{GameLanguage.T("SHEEP")}   × {box.Packed}";
            parcelCountStyle ??= new GUIStyle(GUI.skin.label) {
                alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold, padding=new RectOffset()
            };
            float h = Mathf.Clamp(Screen.height*.05f,26,56);
            parcelCountStyle.fontSize = Mathf.RoundToInt(h*.58f);
            parcelCountStyle.normal.textColor = Color.white;
            float w = parcelCountStyle.CalcSize(new GUIContent(label)).x+h;
            var rect = new Rect(Mathf.Clamp(pos.x-w/2,0,Screen.width-w),Mathf.Max(6,Screen.height-pos.y-h),w,h);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill,true,0,ParcelTint,0,h/2);
            rect = new Rect(rect.x+2,rect.y+2,w-4,h-4);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill,true,0,new Color(.06f,.1f,.18f,.96f),0,h/2);
            GUI.Label(rect,label,parcelCountStyle);
        }

        private void DrawParcelScores()
        {
            foreach(var box in parcels)
            {
                if(box.Points==0 || box.Age-box.ScoreTime>1.05f) continue;
                float t=(box.Age-box.ScoreTime)/1.05f;
                var pos=view.WorldToScreenPoint(player.FootPosition+Vector3.up*(1.75f+1.3f*t));
                if(pos.z<=0) continue;
                parcelScoreStyle ??= new GUIStyle(GUI.skin.label) {
                    alignment=TextAnchor.MiddleCenter, fontStyle=FontStyle.Bold, padding=new RectOffset()
                };
                float size=Mathf.Clamp(Screen.height*.042f,23,56)*(1+.25f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t*4)));
                parcelScoreStyle.fontSize=Mathf.RoundToInt(size);
                float alpha=Mathf.SmoothStep(1,0,(t-.65f)/.35f);
                var rect=new Rect(pos.x-size*1.5f,Screen.height-pos.y-size,3*size,2*size);
                string label="+"+box.Points;
                parcelScoreStyle.normal.textColor=new Color(.025f,.13f,.22f,alpha);
                for(int j=0;j<4;j++)
                {
                    var shadow=rect;
                    shadow.position+=new Vector2(j%2==0?-2:2,j<2?-2:2);
                    GUI.Label(shadow,label,parcelScoreStyle);
                }
                parcelScoreStyle.normal.textColor=new Color(.57f,1,1,alpha);
                GUI.Label(rect,label,parcelScoreStyle);
            }
        }

        private void DrawParcelHint()
        {
            if (!view || usingClaw || vacuumRoot ||
                Round.Status != RoundStatus.Playing || Event.current.type != EventType.Repaint) return;
            foreach (var box in parcels) DrawParcelCount(box);
            DrawParcelScores();
        }

        private void ReleaseParcelSheep(Sheep s)
        {
            var flights = s.Trap.Flights;
            int index = flights.FindIndex(f => f.Animal == s);
            if (flights[index].Trail) Destroy(flights[index].Trail.gameObject);
            bool supplemental = flights[index].Supplemental;
            flights.RemoveAt(index);
            if (supplemental)
            {
                s.Trap = null;
                Destroy(s.Agent.gameObject);
                return;
            }
            s.Trap = null;
            if (s.Visual)
            {
                s.Visual.localPosition = Vector3.zero;
                s.Visual.localRotation = Quaternion.identity;
                s.Visual.localScale = Vector3.one*s.VisualSize;
                s.Visual.gameObject.SetActive(true);
            }
            s.NextPathUpdate = 0;
            if(s.Agent) s.PreviousPosition = s.Agent.transform.position;
            if (s.Agent && s.Agent.isOnNavMesh) s.Agent.isStopped = false;
        }

        private void RemoveParcel(Parcel box)
        {
            while (box.Flights.Count > 0) ReleaseParcelSheep(box.Flights[0].Animal);
            if(box.ExitGate) Destroy(box.ExitGate.gameObject);
            if(box.Spark) Destroy(box.Spark.gameObject);
            if(box.Wave) Destroy(box.Wave.gameObject);
            Destroy(box.Root.gameObject);
        }

        private bool ParcelFreezesFlock => parcels.Count > 0 && Round.Side == Polarity.Chase;

        private bool SheepMovementHeld(Sheep sheep) => disco || sheep.Trap != null ||
            sheep.JumpDuration > 0 || (sheep == king && phase != Ram.Follow);

        private void SetParcelFrozen(Sheep sheep, bool frozen)
        {
            if (!frozen && !sheep.ParcelFrozen) return;
            // Stopped agents can still slide during crowd avoidance.
            if (sheep.Agent && frozen != sheep.ParcelFrozen)
            {
                if (frozen)
                {
                    sheep.ParcelUpdatePosition = sheep.Agent.updatePosition;
                    sheep.ParcelUpdateRotation = sheep.Agent.updateRotation;
                }
                sheep.Agent.updatePosition = !frozen && sheep.ParcelUpdatePosition;
                sheep.Agent.updateRotation = !frozen && sheep.ParcelUpdateRotation;
            }
            if (sheep.Animator)
            {
                if (!sheep.ParcelFrozen) sheep.BeforeFreezeSpeed = sheep.Animator.speed;
                sheep.Animator.speed = frozen ? 0f : sheep.BeforeFreezeSpeed;
            }
            sheep.ParcelFrozen = frozen;
            if (!sheep.Agent) return;
            if (sheep.Agent.isOnNavMesh)
                sheep.Agent.isStopped = frozen || Round.Status != RoundStatus.Playing || SheepMovementHeld(sheep);
            if (frozen) return;
            sheep.NextPathUpdate = 0;
            sheep.PreviousPosition = sheep.Agent.transform.position;
        }

        private void ClearParcels(bool keepWaiting = false)
        {
            LiveMetrics.Current?.Done(ToyGiftQueue.ParcelSlot, parcels.Count, interrupted: true);
            foreach (var box in parcels) RemoveParcel(box);
            parcels.Clear();
            foreach (var sheep in flock) SetParcelFrozen(sheep,false);
            EndDelivery();
            if (orbit) orbit.ParcelFocus = 0;
            if(parcelShield) Destroy(parcelShield.gameObject);
            parcelShield = null;
            shieldSeconds = nextParcelChime = parcelClock = 0;
            nextParcelAttempt = 0;
            if (!keepWaiting) pendingParcelGroups = 0;
        }
    }
}
