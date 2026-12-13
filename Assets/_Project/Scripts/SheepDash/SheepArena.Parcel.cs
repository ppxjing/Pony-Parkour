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
            public bool Eject;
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
            public bool Settled;
        }

        private readonly List<Parcel> parcels = new();
        private const float ParcelLifetime = 20f;
        private const int ParcelsPerGroup = 10;
        private readonly Queue<float> parcelGroupTimers = new();
        private int pendingParcelGroups;
        private Parcel closestParcel;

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
            return Clear(.65f,.53f,.79f) && Clear(1.46f,.42f,1.25f);
        }

        private void DropParcelGroup()
        {
            Vector3 feet = player.FootPosition;
            var filter = new NavMeshQueryFilter { agentTypeID = sheepPrefab.agentTypeID, areaMask = sheepPrefab.areaMask };
            float rotation = Random.Range(0f, 360f);
            Vector3 origin = BeginDelivery(feet);
            Vector3 forward = ViewForward();
            Vector3 right = Vector3.Cross(Vector3.up,forward);
            int placed = 0;
            for (int attempt = 0; placed < ParcelsPerGroup && attempt < 320; attempt++)
            {
                float angle = rotation + attempt * 137.508f;
                // Fill gaps around large props only after trying the near ring.
                float radius = attempt < 120 ? Random.Range(4.2f,10f) : Random.Range(3.5f,14f);
                float separation = attempt < 120 ? 4f : 3.45f;
                Vector3 probe = feet + Quaternion.Euler(0, angle, 0) * Vector3.forward * radius;
                if (!NavMesh.SamplePosition(probe, out var hit, 2f, filter)) continue;
                Vector3 floor = hit.position;
                if (Vector3.ProjectOnPlane(floor-feet, Vector3.up).sqrMagnitude < 12f ||
                    parcels.Exists(other => Vector3.ProjectOnPlane(other.Floor-floor, Vector3.up).sqrMagnitude < separation*separation)) continue;
                float lateral = Vector3.Dot(right, floor-feet);
                if (Vector3.Dot(forward,floor-feet) < 0 && Mathf.Abs(lateral) < 2.2f) continue;
                var facing = Quaternion.Euler(0f, Random.Range(0f,360f), 0f);
                if (Mathf.Abs(floor.y-feet.y)>1.25f || !ParcelFits(floor,facing)) continue;
                placed++;
                var box = new Parcel { Floor = floor, Root = GiftRoot("Parcel Trap") };
                box.Facing = facing;
                box.Origin = origin;
                box.Bend = right * Mathf.Sign(lateral) * 1.6f;
                box.Launch = .38f + (placed - 1) * .088f;
                box.Root.SetPositionAndRotation(origin, box.Facing);
                box.Ribbon = DeliveryLine(box.Root, 20, .115f);
                box.Root.gameObject.SetActive(false);
                box.Root.localScale = Vector3.one * CartonSize;
                BuildTrapCarton(box);
                parcels.Add(box);
            }
        }

        // Shared geometry keeps a full ten-carton drop to 50 moving renderers.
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
            var tape = new Color(1f,.43f,.045f);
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
                    Panel(new Vector3(-.25f,.445f,.505f),new Vector3(.285f,.17f,.01f),paper);
                    for(int j=0;j<7;j++)
                        Panel(new Vector3(-.347f+j*.031f,.46f,.513f),new Vector3(j%3==0?.022f:.01f,.081f,.007f),ink);
                    Panel(new Vector3(-.25f,.39f,.514f),new Vector3(.21f,.011f,.007f),ink);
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
            while (parcelGroupTimers.Count > 0 && parcelGroupTimers.Peek() <= parcelClock) parcelGroupTimers.Dequeue();
            while (pendingParcelGroups > 0 && parcelGroupTimers.Count < 2)
            {
                parcelGroupTimers.Enqueue(parcelClock + ParcelLifetime + LastArrival);
                pendingParcelGroups--;
                GiftCue(ToyGiftQueue.ParcelSlot);
                DropParcelGroup();
            }
            closestParcel = null;
            float nearest = 3f * 3f;
            float focus = 0;
            for (int i = parcels.Count-1; i >= 0; i--)
            {
                var box = parcels[i];
                box.Age += Time.deltaTime;
                float intro = Mathf.SmoothStep(0,1,(box.Age-.64f)/.95f);
                // Show the delivery wide, then leave room for a close-up at each stop.
                float overview = Mathf.SmoothStep(1,.52f,(box.GroundAge-1.6f)/1.15f);
                float outro = box.Open ? Mathf.SmoothStep(1,0,(box.SinceTrigger-1.12f)/.85f) :
                    Mathf.SmoothStep(1,0,(box.GroundAge-ParcelLifetime+1.2f)/1.15f);
                focus = Mathf.Max(focus,intro*overview*outro);
                float drop = Mathf.Clamp01((box.Age - box.Launch) / FlightTime);
                AnimateDelivery(box, drop);
                if (!box.Landed && drop >= 1)
                {
                    box.Landed = true;
                    LandingBurst(box);
                }
                if (!box.Landed) continue;
                if (box.Open ? box.SinceTrigger >= 2.65f : box.GroundAge >= ParcelLifetime)
                {
                    RemoveParcel(box);
                    parcels.RemoveAt(i);
                    continue;
                }
                if (box.GroundAge < 3 && box.GroundAge >= box.NextPull && box.Flights.Count < 3 &&
                    !box.Open) PullIntoParcel(box);
                TickParcelFlights(box);
                AnimateFolds(box);
                if (usingClaw || box.Open || box.Flights.Count == 0 ||
                    box.Age < box.LastPull + PullSeconds || box.GroundAge >= ParcelLifetime-.32f) continue;
                float distance = (player.FootPosition-box.Floor).sqrMagnitude;
                if (distance < nearest) { closestParcel = box; nearest = distance; }
            }
            if (orbit) orbit.ParcelFocus = focus;
        }

        private GUIStyle parcelKeyStyle, parcelScoreStyle;

        private void DrawParcelScores()
        {
            foreach(var box in parcels)
            {
                if(box.Points==0 || box.Age-box.ScoreTime>1.05f) continue;
                float t=(box.Age-box.ScoreTime)/1.05f;
                var pos=view.WorldToScreenPoint(box.Floor+Vector3.up*(1.75f+1.3f*t));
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
            DrawParcelScores();
            if (closestParcel == null) return;
            var pos = view.WorldToScreenPoint(closestParcel.Floor + Vector3.up * 1.75f);
            if (pos.z <= 0) return;
            float size = Mathf.Clamp(Screen.height * .064f, 36f, 76f);
            float x = Mathf.Clamp(pos.x, size * .6f, Screen.width - size * .6f);
            float y = Mathf.Clamp(Screen.height - pos.y - size * 1.25f, 6f, Screen.height - size * 1.4f);
            var key = new Rect(x - size * .5f, y, size, size);
            var ink = new Color32(80, 36, 14, 255);
            var gold = new Color32(255, 176, 36, 255);
            void Fill(Rect rect, Color tint, float radius)
            {
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, tint, 0, radius);
            }
            var matrix = GUI.matrix;
            var tip = new Vector2(x, y + size);
            GUIUtility.RotateAroundPivot(45f, tip);
            Fill(new Rect(x-size*.18f,tip.y-size*.18f,size*.36f,size*.36f), gold, 2);
            GUI.matrix = matrix;
            Fill(key, ink, size*.23f);
            Fill(new Rect(key.x+2,y+2,size-4,size-4), gold, size*.2f);
            var face = new Rect(key.x+4,y+4,size-8,size-11);
            Fill(face, new Color32(255,248,219,255), size*.16f);
            parcelKeyStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, padding = new RectOffset()
            };
            parcelKeyStyle.fontSize = Mathf.RoundToInt(size * .65f);
            parcelKeyStyle.normal.textColor = ink;
            GUI.Label(face, "E", parcelKeyStyle);
        }

        private void ReleaseParcelSheep(Sheep s)
        {
            var flights = s.Trap.Flights;
            int index = flights.FindIndex(f => f.Animal == s);
            if (flights[index].Trail) Destroy(flights[index].Trail.gameObject);
            flights.RemoveAt(index);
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
            if(box.Spark) Destroy(box.Spark.gameObject);
            if(box.Wave) Destroy(box.Wave.gameObject);
            Destroy(box.Root.gameObject);
        }

        private void ClearParcels()
        {
            foreach (var box in parcels) RemoveParcel(box);
            parcels.Clear();
            EndDelivery();
            if (orbit) orbit.ParcelFocus = 0;
            if(parcelShield) Destroy(parcelShield.gameObject);
            parcelShield = null;
            shieldSeconds = nextParcelChime = parcelClock = 0;
            parcelGroupTimers.Clear();
            pendingParcelGroups = 0;
            closestParcel = null;
        }
    }
}
