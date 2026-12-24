using System.Collections.Generic;
using UnityEngine;

namespace Adventure.Player
{
    public sealed partial class ThirdPersonOrbitCamera
    {
        float roomFloor, roomCeiling;
        float groundLift, supportHeight;
        sealed class RoomMesh
        {
            public MeshRenderer mesh;
            public Collider shape;
            public float fade, hold;

            public float Step(bool blocked, float dt)
            {
                // Ignore brief misses when the silhouette grazes an edge.
                if (blocked) hold = .075f;
                else hold = Mathf.Max(0f, hold - dt);
                if (blocked || hold == 0f)
                    fade = Mathf.MoveTowards(fade, blocked ? 1f : 0f, dt / (blocked ? .12f : .22f));
                return Mathf.SmoothStep(0f, 1f, fade);
            }
        }
        readonly List<RoomMesh> roomMeshes = new();
        readonly Dictionary<Material, Material> cutaways = new();
        readonly List<Material> slots = new();
        readonly List<(MeshRenderer mesh, Material[] original, Material[] replacement, MaterialPropertyBlock saved)> swaps = new();
        MaterialPropertyBlock roomProperties;
        static readonly int Fade = Shader.PropertyToID("_CutawayFade");
        int fadeFrame = -1;
        int activeSwaps;
        Shader roomShader;
        static readonly int Shepherd = Shader.PropertyToID("_Shepherd");
        static readonly int Flock = Shader.PropertyToID("_Flock");
        internal Vector4 VisibleFlock { get; set; }

        bool OrdinaryFollow => !inputBlocked && !RocketView && !WaterAim &&
            ShoulderBlend == 0 && StageBlend == 0 && !FieldView && FootFocus == 0 && FootWide == 0 &&
            FootFinal == 0 && SpringFocus == 0 && PillowFocus == 0 && MagnetFocus == 0 &&
            coveredGift == 0 && giftCorrection == Vector2.zero && !FootPortrait;

        bool RoomView => roomShader && OrdinaryFollow && HasGiftSubject();

        bool woodland;

        internal void ConfigureRoomSightline(Transform floor, Transform grove = null)
        {
            RestoreRoomMaterials();
            roomMeshes.Clear();
            woodland = grove != null;
            groundLift = 0f;
            roomShader = Resources.Load<Shader>("ToyDash/FlockSightline");
            if (!roomShader || !roomShader.isSupported) { roomShader = null; return; }

            // The arena generates its backing and four edge walls from these same tiles.
            Physics.SyncTransforms();
            var tiles = floor.GetComponentsInChildren<Collider>();
            if (tiles.Length == 0) { roomShader = null; return; }
            roomFloor = tiles[0].bounds.max.y;
            supportHeight = roomFloor;
            roomCeiling = roomFloor + 24f;
            if (woodland)
            {
                foreach (var mesh in grove.GetComponentsInChildren<MeshRenderer>(true))
                    roomMeshes.Add(new RoomMesh { mesh = mesh });
                return;
            }
            foreach (var root in floor.gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "ArenaBounds_AirWalls")
                {
                    foreach (var wall in root.GetComponentsInChildren<BoxCollider>())
                        if (wall.name == "AirWall_Ceiling") roomCeiling = wall.bounds.min.y;
                    continue;
                }
                if (root.transform != floor.parent && root.name != "Bedroom_Objects_Grp" &&
                    root.name != "SheepArena_Layout" && root.name != "Gameplay" &&
                    !root.name.StartsWith("PF_Turntable_") && !root.name.StartsWith("PF_FloorPanel_")) continue;
                foreach (var mesh in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (!mesh.transform.IsChildOf(floor))
                        roomMeshes.Add(new RoomMesh { mesh = mesh, shape = mesh.GetComponent<Collider>() });
            }

            if (roomMeshes.Count == 0) roomShader = null;
        }

        // Side walls constrain gameplay only. Keep the view on its orbit through the wall.
        void FitRoomOrbit(ref Quaternion pose, ref Vector3 back, bool snap)
        {
            float length = Mathf.Max(.001f, currentDistance);
            float margin = probeRadius + collisionPadding;
            float top = roomCeiling - margin;
            // Keep the lens above the tabletop so the cutaway doesn't erase the
            // surface underfoot. Hold the takeoff plane while rising over it.
            float feet = giftSubject.bounds.min.y + giftSubject.skinWidth;
            if (snap) supportHeight = roomFloor;
            supportHeight = giftSubject.isGrounded ? feet : Mathf.Min(supportHeight, feet);
            float bottom = Mathf.Min(top, Mathf.Max(roomFloor, supportHeight) + margin);
            pivot.y = Mathf.Clamp(pivot.y, bottom, top);
            float pitchNow = Mathf.DeltaAngle(0f, pose.eulerAngles.x);
            // When swimming up, move the lens closer before flattening the swim direction.
            if (OceanView && back.y < -.01f)
            {
                float room = (pivot.y - bottom) / -back.y;
                float keepBack = Mathf.Max(2f, VisibleFlock.w * 2.15f);
                currentDistance = length = Mathf.Min(length, Mathf.Max(keepBack, room));
            }
            float floorPitch = Mathf.Asin(Mathf.Clamp((bottom - pivot.y) / length, -1f, 0f)) * Mathf.Rad2Deg;
            float ceilingPitch = Mathf.Asin(Mathf.Clamp01((top - pivot.y) / length)) * Mathf.Rad2Deg;
            float lift = Mathf.Max(0f, floorPitch - pitchNow);
            groundLift = snap || OceanView ? lift : Mathf.Max(lift, groundLift - 55f * Time.deltaTime);
            if (groundLift <= 0 && pitchNow <= ceilingPitch) return;
            pose = Quaternion.Euler(Mathf.Min(pitchNow + groundLift, ceilingPitch), pose.eulerAngles.y, 0);
            back = pose * Vector3.back;
        }
        static bool BlocksView(MeshRenderer mesh, Collider shape, Vector3 eye, Vector3 point)
        {
            // Cast from the subject too: the camera can be inside a box or behind a one-sided mesh.
            if (shape && shape.enabled && !shape.isTrigger)
            {
                Vector3 path = point - eye;
                float length = path.magnitude;
                return shape.Raycast(new Ray(eye, path), out _, length) ||
                       shape.Raycast(new Ray(point, -path), out _, length);
            }
            // Decorative meshes may only have a separate physics proxy. Test the mesh's
            // oriented bounds so empty space above a tilted board stays clear.
            var local = mesh.worldToLocalMatrix;
            Vector3 origin = local.MultiplyPoint3x4(eye);
            Vector3 segment = local.MultiplyPoint3x4(point) - origin;
            var box = mesh.localBounds;
            return box.Contains(origin) ||
                   (box.IntersectRay(new Ray(origin, segment), out float entry) && entry <= segment.magnitude);
        }

        static bool BlocksSubject(MeshRenderer mesh, Collider shape, Vector3 eye, Vector3 center,
            Vector3 vertical, Vector3 side, float padding)
        {
            var box = mesh.bounds;
            box.Expand(padding * 2f);
            Vector3 path = center - eye;
            if (!box.IntersectRay(new Ray(eye, path), out float entry) || entry > path.magnitude) return false;
            return BlocksView(mesh, shape, eye, center) ||
                   BlocksView(mesh, shape, eye, center + vertical) ||
                   BlocksView(mesh, shape, eye, center - vertical) ||
                   BlocksView(mesh, shape, eye, center + side) ||
                   BlocksView(mesh, shape, eye, center - side);
        }

        void BeginRoomCutaway()
        {
            RestoreRoomMaterials();
            if (!(woodland ? roomShader && HasGiftSubject() : RoomView))
            {
                if (fadeFrame >= 0)
                    foreach (var item in roomMeshes) item.fade = item.hold = 0f;
                fadeFrame = -1;
                return;
            }
            // A second render in the same frame must not advance the transition again.
            float dt = !Application.isPlaying ? 1f : fadeFrame == Time.frameCount ? 0f : Mathf.Min(.05f, Time.unscaledDeltaTime);
            fadeFrame = Time.frameCount;
            UpdateRoomCutaway(dt);
        }

        void UpdateRoomCutaway(float dt)
        {
            var bounds = giftSubject.bounds;
            var center = bounds.center;
            float height = bounds.size.y;
            var subject = new Vector4(center.x, center.y, center.z, height);
            Vector3 eye = transform.position;
            Vector3 vertical = Vector3.up * (height * .42f);
            Vector3 side = transform.right * bounds.extents.x;
            Vector4 flock = VisibleFlock;
            Vector3 ballUp = transform.up * (.8f * flock.w);
            Vector3 ballSide = transform.right * (.8f * flock.w);
            foreach (var item in roomMeshes)
            {
                var mesh = item.mesh;
                if (!mesh || mesh.forceRenderingOff || !mesh.enabled || !mesh.gameObject.activeInHierarchy)
                {
                    item.fade = item.hold = 0;
                    continue;
                }
                // Sample above the soles and inside the flock, avoiding ground contact.
                bool blocked = BlocksSubject(mesh, item.shape, eye, center, vertical, side, height * .5f) ||
                    (flock.w > 0 && BlocksSubject(mesh, item.shape, eye, flock, ballUp, ballSide, flock.w));
                if (!blocked && item.fade == 0f) continue;
                float opacity = item.Step(blocked, dt);
                if (opacity <= 0f) continue;
                if (woodland)
                {
                    // Preserve the leaf alpha mask, wind and lighting on the original shader.
                    if (activeSwaps == swaps.Count) swaps.Add(default);
                    var tree = swaps[activeSwaps];
                    tree.mesh = mesh;
                    tree.original = null;
                    tree.saved ??= new MaterialPropertyBlock();
                    mesh.GetPropertyBlock(tree.saved);
                    roomProperties ??= new MaterialPropertyBlock();
                    mesh.GetPropertyBlock(roomProperties);
                    roomProperties.SetVector(Shepherd, subject);
                    roomProperties.SetVector(Flock, flock);
                    roomProperties.SetFloat(Fade, opacity);
                    mesh.SetPropertyBlock(roomProperties);
                    swaps[activeSwaps++] = tree;
                    continue;
                }
                mesh.GetSharedMaterials(slots);
                if (slots.Count == 0) continue;
                if (activeSwaps == swaps.Count) swaps.Add(default);
                var swap = swaps[activeSwaps];
                swap.mesh = mesh;
                if (swap.original == null || swap.original.Length != slots.Count)
                {
                    swap.original = new Material[slots.Count];
                    swap.replacement = new Material[slots.Count];
                }
                bool changed = false;
                for (int i = 0; i < slots.Count; i++)
                {
                    var source = slots[i];
                    swap.original[i] = swap.replacement[i] = source;
                    if (!source || source.renderQueue > 2500 || !source.HasProperty("_MainTex")) continue;
                    if (!cutaways.TryGetValue(source, out var material))
                    {
                        material = new Material(source) { shader = roomShader };
                        material.SetFloat("_RoomProp", 1f);
                        cutaways.Add(source, material);
                    }
                    material.SetVector(Shepherd, subject);
                    material.SetVector(Flock, flock);
                    swap.replacement[i] = material;
                    changed = true;
                }
                if (!changed) continue;
                // Shared materials can be used by two props at different stages of the fade.
                swap.saved ??= new MaterialPropertyBlock();
                roomProperties ??= new MaterialPropertyBlock();
                mesh.GetPropertyBlock(swap.saved);
                mesh.GetPropertyBlock(roomProperties);
                roomProperties.SetFloat(Fade, opacity);
                mesh.SetPropertyBlock(roomProperties);
                swaps[activeSwaps++] = swap;
                mesh.sharedMaterials = swap.replacement;
            }
        }

        void RestoreRoomMaterials()
        {
            while (activeSwaps > 0)
            {
                var swap = swaps[--activeSwaps];
                if (!swap.mesh) continue;
                if (swap.original != null) swap.mesh.sharedMaterials = swap.original;
                swap.mesh.SetPropertyBlock(swap.saved.isEmpty ? null : swap.saved);
            }
        }

        void OnDestroy()
        {
            RestoreRoomMaterials();
            foreach (var material in cutaways.Values) Destroy(material);
        }
    }
}
