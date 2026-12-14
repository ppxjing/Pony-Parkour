using UnityEngine;
using UnityEngine.InputSystem;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float PopRadius = 2.35f;
        private Transform toyBase, toyModel, toyBall;
        private BoxCollider toyBox;
        private LineRenderer toyCircle;
        private Material toyPaint, toyGlow;
        private Texture2D toyPlate, toyBanner, toyIcon, toySheep, toyRing;
        private bool toySeated, toyNear, toyAimValid;
        private Vector3 toyAim, toyStart, toyEnd;
        private float toyFlight, toyNotice;
        private GiftEffect toyImpact;
        private string toyMessage;
        private Font toyFont;
        private static readonly Color ToyGold = new(1f,.77f,.12f);

        private void BuildToyStation()
        {
            foreach (var box in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                var parent = box.transform.parent;
                if (box.name != "Cardboard_Box_02" || !parent || parent.name != "Objects_Grp_11" ||
                    !parent.parent || parent.parent.name != "Bedroom_Objects_Grp" || box.gameObject.scene != gameObject.scene) continue;
                toyBox = box;
                break;
            }
            var model = Resources.Load<GameObject>("ToyDash/PirateKit/cannon");
            if (!toyBox || !model)
            {
                Debug.LogWarning("Toy station missing Objects_Grp_11/Cardboard_Box_02 or PirateKit/cannon.");
                return;
            }
            toyBase = new GameObject("Toy cannon").transform;
            toyBase.SetParent(toyBox.transform, false);
            toyBase.localPosition = toyBox.center + Vector3.up * (toyBox.size.y * .5f);
            toyModel = Instantiate(model, toyBase, false).transform;
            toyPaint = new Material(Shader.Find("Standard")) {
                mainTexture = Resources.Load<Texture2D>("ToyDash/PirateKit/Textures/colormap")
            };
            toyPaint.SetFloat("_Glossiness", .22f);
            foreach (var part in toyModel.GetComponentsInChildren<Renderer>()) part.sharedMaterial = toyPaint;
            var bounds = toyModel.GetComponentInChildren<Renderer>().bounds;
            // Normalize the imported model independently of the room's scale.
            toyModel.localScale *= 1.05f / Mathf.Max(.001f, bounds.size.y);
            bounds = toyModel.GetComponentInChildren<Renderer>().bounds;
            toyModel.position += toyBase.position - new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            toyGlow = new Material(Shader.Find("Sprites/Default")) { color = ToyGold };
            toyCircle = RocketLine(toyBase, 48, true);
            toyCircle.useWorldSpace = true;
            toyCircle.sharedMaterial = toyGlow;
            toyCircle.widthMultiplier = .08f;
            toyBall = Mark(toyBase, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .38f, toyGlow);
            toyBall.gameObject.SetActive(false);
            toyPlate = Resources.Load<Texture2D>("HunterHUD/30");
            toyBanner = Resources.Load<Texture2D>("HunterHUD/46");
            toyIcon = Resources.Load<Texture2D>("HunterHUD/g13");
            toySheep = Resources.Load<Texture2D>("HunterHUD/43");
            toyRing = Resources.Load<Texture2D>("ToyDash/RoleHUD/Ring");
            toyFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 32);
            ResetToyStation();
        }

        private void ResetToyStation()
        {
            LeaveToyStation();
            toyFlight = toyNotice = 0;
            if (toyImpact != null) toyImpact.Root.gameObject.SetActive(false);
            toyNear = false;
            if (!toyBase) return;
            toyBall.gameObject.SetActive(false);
            var toward = Vector3.ProjectOnPlane(roomBounds.center - toyBase.position, Vector3.up);
            toyBase.rotation = Quaternion.LookRotation(toward.sqrMagnitude > .01f ? toward : Vector3.forward);
        }

        private void DisposeToyStation()
        {
            if (toyImpact != null && toyImpact.Root) Destroy(toyImpact.Root.gameObject);
            if (toyBase) Destroy(toyBase.gameObject);
            if (toyGlow) Destroy(toyGlow);
            if (toyPaint) Destroy(toyPaint);
            if (toyFont) Destroy(toyFont);
        }

        private void LeaveToyStation()
        {
            if (!toySeated) return;
            toySeated = false;
            toyCircle.enabled = false;
            if (toyModel) toyModel.gameObject.SetActive(true);
            EndRocketView();
            if (player) player.enabled = Round.Status == RoundStatus.Playing && !usingClaw && !vacuumRoot;
        }

        private bool OnStationTop(Vector3 point)
        {
            if (!toyBox) return false;
            var local = toyBox.transform.InverseTransformPoint(point) - toyBox.center;
            var half = toyBox.size * .5f;
            return Mathf.Abs(local.x) <= half.x + .02f && Mathf.Abs(local.z) <= half.z + .02f &&
                Mathf.Abs(local.y - half.y) <= .24f;
        }

        private void TickToyStation()
        {
            if (!toyBase || !view || !orbit) return;
            if (!toySeated && Round.Side == Polarity.Chase && Round.ToyAmmo > 0)
                toyPaint.color = Color.white;
            else if (!toySeated) toyPaint.color = new Color(.55f,.55f,.62f);
            toyNotice -= Time.deltaTime;
            // Continue the landing effect even when the final shot exits first person.
            if (toyImpact != null && toyImpact.Root.gameObject.activeSelf)
            {
                toyImpact.Age += Time.deltaTime;
                DrawRocketImpact(toyImpact, .18f + toyImpact.Age, false, 0, PopRadius);
                if (toyImpact.Age >= .4f) toyImpact.Root.gameObject.SetActive(false);
            }
            bool dark = Round.Side == Polarity.Chase;
            if (toyFlight > 0)
            {
                toyFlight = Mathf.Max(0, toyFlight - Time.deltaTime);
                float t = 1 - toyFlight / .46f;
                toyBall.position = Vector3.Lerp(toyStart, toyEnd, t) + Vector3.up * (4*t*(1-t));
                if (toyFlight <= 0)
                {
                    toyBall.gameObject.SetActive(false);
                    PopToyBall(dark);
                    if (Round.ToyAmmo == 0) LeaveToyStation();
                }
            }
            var local = toyBox.transform.InverseTransformPoint(player.FootPosition) - toyBox.center;
            var half = toyBox.size * .5f;
            toyNear = Mathf.Abs(local.x) <= half.x+.18f && Mathf.Abs(local.z) <= half.z+.18f &&
                Mathf.Abs(local.y - half.y) < .55f;
            bool blocked = usingClaw || vacuumRoot || dryerModel || disco || (!toySeated && RocketViewActive) ||
                TryGetBlasterState(out _,out _) || ParcelFreezesFlock || Round.Status != RoundStatus.Playing;
            bool toggle = Keyboard.current?.fKey.wasPressedThisFrame == true;
            if (toySeated && (toggle || blocked || !dark || !toyNear))
            {
                LeaveToyStation();
                return;
            }
            if (!toySeated)
            {
                if (!toggle || !toyNear || blocked || !dark || Round.ToyAmmo == 0 ||
                    !player.enabled || !orbit.enabled || !player.IsGrounded) return;
                toySeated = true;
                player.enabled = false;
                toyModel.gameObject.SetActive(false);
            }

            // Share the blaster's first-person pose, input, FOV and renderer restoration.
            BeginRocketView(toyBase.position);
            var eye = view.transform.position;
            var rotation = view.transform.rotation;
            var mouse = Mouse.current;
            // The seated shepherdess is hidden but her controller still occupies the box.
            int hits = Physics.RaycastNonAlloc(eye, rotation * Vector3.forward, sightHits, 70f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit hit = default;
            for (int i = 0; i < hits; i++)
            {
                var candidate = sightHits[i];
                if (candidate.collider == playerCapsule || candidate.transform.IsChildOf(player.transform)) continue;
                if (!hit.collider || candidate.distance < hit.distance) hit = candidate;
            }
            toyAimValid = hit.collider && hit.collider != toyBox && hit.normal.y > .35f;
            toyCircle.enabled = toyAimValid && toyFlight <= 0;
            if (!toyCircle.enabled) return;
            toyAim = hit.point;
            var plane = Quaternion.FromToRotation(Vector3.up, hit.normal);
            for (int i=0; i<toyCircle.positionCount; i++)
            {
                float angle = i * 2 * Mathf.PI / toyCircle.positionCount;
                toyCircle.SetPosition(i, toyAim + hit.normal*.06f + plane * new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * PopRadius);
            }
            if (!orbit.RocketClickAllowed || mouse == null || !mouse.leftButton.wasPressedThisFrame || !Round.UseToyShot()) return;
            toyStart = eye + rotation * new Vector3(0,-.14f,1);
            toyEnd = toyAim;
            toyFlight = .46f;
            toyCircle.enabled = false;
            toyBall.position = toyStart;
            toyBall.gameObject.SetActive(true);
            GiftRipple(toyStart,ToyGold);
            if (feedbackAudio != null) feedbackAudio.PlayOneShot(feedbackAudio.Grip,.65f);
        }

        private void PopToyBall(bool dark)
        {
            if (toyImpact == null)
            {
                EnsureGiftMaterials();
                toyImpact = new GiftEffect { Root = GiftRoot("Toy station impact"), FiredAt = 0, RocketLanded = true };
                BuildRocketImpact(toyImpact);
            }
            toyImpact.Root.gameObject.SetActive(true);
            toyImpact.Age = 0;
            toyImpact.Landing = toyEnd;
            int cleared = 0;
            if (dark)
            {
                for (int i=flock.Count-1; i>=0 && cleared < Round.ChaseCapacity; i--)
                {
                    var sheep = flock[i];
                    if (sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing ||
                        driftingFlock.ContainsKey(sheep) || clawLocks.Contains(sheep) ||
                        !sheep.Visual.gameObject.activeSelf) continue;
                    Vector3 at = sheep.Agent.transform.position;
                    if ((at-toyEnd).sqrMagnitude > PopRadius*PopRadius ||
                        Physics.Linecast(toyEnd+Vector3.up*.22f, at+Vector3.up*.32f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    LaunchDefeatedSheep(sheep, toyEnd);
                    cleared++;
                }
                Round.ClearDarkSheep(cleared);
            }
            PlayRocketImpact(toyImpact, cleared, false, false);
            DrawRocketImpact(toyImpact, .18f, false, 0, PopRadius);
            toyMessage = cleared > 0 ? $"CATCH +{5*cleared}" : "";
            toyNotice = 1.3f;
            if (Round.ToyAmmo == 0)
            {
                toyMessage = "弹药用尽！！  " + toyMessage;
                toyNotice = 3f;
            }
        }

        private void DrawToyStation()
        {
            if (Event.current.type != EventType.Repaint || !toyBase || !view ||
                Round.Status != RoundStatus.Playing || Time.timeScale <= 0 ||
                usingClaw || vacuumRoot || disco || (!toySeated && RocketViewActive)) return;
            bool available = Round.Side == Polarity.Chase;
            if (!available && !toyNear && toyNotice <= 0) return;

            float h = Mathf.Min(Screen.width / 10f, Mathf.Clamp(Screen.height * .062f, 34, 78));
            float cx = Screen.width * .5f;
            var ink = new Color32(7, 42, 44, 255);
            var style = new GUIStyle(GUI.skin.label) {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                font = toyFont, richText = false, wordWrap = false, padding = new RectOffset(),
                fontSize = Mathf.RoundToInt(h*.42f), normal = { textColor = ink }
            };
            void Plate(string text, float x, float y, Texture2D icon, bool alert = false)
            {
                float inset = icon ? h*.88f : 0;
                float width = Mathf.Max(h*3.4f, style.CalcSize(new GUIContent(text)).x + inset + h*.9f);
                var face = new Rect(Mathf.Clamp(x-width/2, 0, Screen.width-width), y, width, h);
                var skin = alert ? toyBanner : toyPlate;
                // The exclamation marks extend above the text area of the existing gift banner.
                float extra = alert ? h*.37f : 0;
                GUI.DrawTexture(new Rect(face.x, y-extra, width, h+extra), skin);
                if (icon) GUI.DrawTexture(new Rect(face.x+h*.16f, y+.03f*h, h*.93f, h*.8f),
                    icon, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(face.x+inset, y-h*.05f, width-inset, h), text, style);
            }

            int left = Mathf.CeilToInt((float)Round.ToyReload);
            string ammo = left > 0 ? $"{left/60:00}:{left%60:00}" : $"{Round.ToyAmmo}/5";
            if (toySeated)
            {
                float d = h*.5f;
                var ring = new Rect(cx-d/2, (Screen.height-d)/2, d, d);
                GUI.DrawTexture(new Rect(ring.x-2, ring.y-2, d+4, d+4), toyRing,
                    ScaleMode.ScaleToFit, true, 0, ink, 0, 0);
                GUI.DrawTexture(ring, toyRing, ScaleMode.ScaleToFit, true, 0,
                    toyAimValid ? new Color(.35f,1f,.91f) : new Color(1,.32f,.42f), 0, 0);
                Plate($"左键发射   {ammo}    F 退出", cx, Screen.height*.72f, toyIcon);
            }
            else if (toyNear)
            {
                string prompt = !available ? "黑化后解锁" : left > 0 ? "补充弹药  "+ammo : "F  使用玩具炮  "+ammo;
                Plate(prompt, cx, Screen.height*.72f, toyIcon);
            }
            else if (available)
            {
                Vector3 point = view.WorldToScreenPoint(toyBase.position+Vector3.up*1.65f);
                if (point.z>0 && point.x>0 && point.x<Screen.width && point.y>Screen.height*.24f && point.y<Screen.height*.78f)
                    Plate(ammo, point.x, Screen.height-point.y, toyIcon);
            }
            if (toyNotice > 0 && !string.IsNullOrEmpty(toyMessage))
            {
                bool empty = Round.ToyAmmo == 0;
                style.normal.textColor = empty ? new Color32(173,38,68,255) : new Color32(0,100,80,255);
                Plate(toyMessage, cx, Screen.height*.31f, empty ? null : toySheep, true);
            }
        }
    }
}
