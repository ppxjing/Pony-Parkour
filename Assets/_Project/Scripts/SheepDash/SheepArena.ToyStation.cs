using UnityEngine;
using UnityEngine.InputSystem;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        private const float PopRadius = 2.65f;
        private const float CannonDodgeRadius = 2.35f;
        private Transform toyBase, toyModel, toyBall;
        private BoxCollider toyBox;
        private Renderer toyCircle;
        private Material toyGlow, toyEnamel, toyStripe;
        private Transform toyView, toyCrown, toyBeacon;
        private Light toyLamp;
        private Material toyBeaconInk, toyBaseInk;
        private Transform toyBaseGlow;
        private TrailRenderer toyTrail;
        private AudioClip toyThump;
        private float toyEntry;
        private const float ToyDuration = .46f;
        private Texture2D toyPlate, toyBanner, toyIcon, toyRing;
        private bool toySeated, toyNear, toyAimValid;
        private Vector3 toyAim, toyStart, toyEnd;
        private Vector3 CannonThreat => toyFlight>0 ? toyEnd : toyAim;
        private float toyFlight, toyNotice;
        private GiftEffect toyImpact;
        private Font toyFont;
        private static readonly Color ToyGold = new(1f,.77f,.12f);

        private void BuildToyStation()
        {
            if (!view) return;
            foreach (var box in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                var parent = box.transform.parent;
                if (box.name != "Cardboard_Box_02" || !parent || parent.name != "Objects_Grp_11" ||
                    !parent.parent || parent.parent.name != "Bedroom_Objects_Grp" || box.gameObject.scene != gameObject.scene) continue;
                toyBox = box;
                break;
            }
            var model = Resources.Load<GameObject>("ToyDash/StarRam");
            if (!toyBox || !model)
            {
                Debug.LogWarning("Toy station missing Objects_Grp_11/Cardboard_Box_02 or StarRam.");
                return;
            }
            toyBase = new GameObject("Toy cannon").transform;
            toyBase.SetParent(toyBox.transform, false);
            toyBase.localPosition = toyBox.center + Vector3.up * (toyBox.size.y * .5f);
            toyModel = Instantiate(model, toyBase, false).transform;
            toyModel.localRotation = Quaternion.Euler(0,180,0);
            var parts = toyModel.GetComponentsInChildren<Renderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            toyModel.localScale *= 1.25f / bounds.size.y;
            bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            toyModel.position += toyBase.position - new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            BuildToyBaseGlow();
            // Parent the overhead effects to the model so first-person views hide them together.
            toyBeaconInk = new Material(Resources.Load<Shader>("ToyDash/StationBeacon"));
            toyBeacon = Mark(toyModel, PrimitiveType.Quad, Vector3.zero, Vector3.one, toyBeaconInk);
            toyBeacon.name = "Station beacon";
            toyBeacon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            toyLamp = new GameObject("Station light").AddComponent<Light>();
            toyLamp.transform.SetParent(toyBeacon, false);
            toyLamp.color = new Color(1,.79f,.37f);
            toyLamp.range = 4.5f;
            toyLamp.shadows = LightShadows.None;
            toyView = Instantiate(model, view.transform, false).transform;
            toyView.localRotation = Quaternion.Euler(0,180,0);
            toyCrown = toyView.Find("Crown");
            toyView.localScale = Vector3.one * .17f;
            foreach (var part in toyView.GetComponentsInChildren<Renderer>())
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            toyView.gameObject.SetActive(false);
            toyThump = RocketSound(false);
            toyGlow = new Material(Shader.Find("Sprites/Default")) { color = ToyGold };
            toyCircle = BuildLandingGuide(toyBase, PopRadius);
            toyEnamel = new Material(Shader.Find("Standard")) { color = ToyGold };
            toyEnamel.SetFloat("_Glossiness", .75f);
            toyEnamel.EnableKeyword("_EMISSION");
            toyEnamel.SetColor("_EmissionColor", new Color(.55f,.15f,.01f));
            toyStripe = new Material(toyGlow) { color = new Color(1,1,.86f) };
            toyBall = Mark(toyBase, PrimitiveType.Sphere, Vector3.zero, Vector3.one * .27f, toyEnamel);
            Mark(toyBall, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.025f,.085f,1.025f), toyStripe);
            toyBall.gameObject.SetActive(false);
            toyTrail = toyBall.gameObject.AddComponent<TrailRenderer>();
            toyTrail.sharedMaterial = toyGlow;
            toyTrail.time = .14f;
            toyTrail.startWidth = .14f;
            toyTrail.endWidth = .01f;
            toyTrail.endColor = new Color(1,.5f,.1f,0);
            toyTrail.minVertexDistance = .05f;
            toyPlate = Resources.Load<Texture2D>("HunterHUD/30");
            toyBanner = Resources.Load<Texture2D>("HunterHUD/46");
            toyIcon = Resources.Load<Texture2D>("HunterHUD/g13");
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
            toyBeacon.gameObject.SetActive(false);
            toyBaseGlow.gameObject.SetActive(false);
            var toward = Vector3.ProjectOnPlane(roomBounds.center - toyBase.position, Vector3.up);
            toyBase.rotation = Quaternion.LookRotation(toward.sqrMagnitude > .01f ? toward : Vector3.forward);
        }

        private void DisposeToyStation()
        {
            if (toyImpact != null && toyImpact.Root) Destroy(toyImpact.Root.gameObject);
            if (toyBase) Destroy(toyBase.gameObject);
            if (toyGlow) Destroy(toyGlow);
            if (toyBeaconInk) Destroy(toyBeaconInk);
            if (toyBaseInk) Destroy(toyBaseInk);
            if (toyEnamel) Destroy(toyEnamel);
            if (toyStripe) Destroy(toyStripe);
            if (toyView) Destroy(toyView.gameObject);
            if (toyThump) Destroy(toyThump);
            if (toyFont) Destroy(toyFont);
        }

        private void LeaveToyStation()
        {
            if (!toySeated) return;
            toySeated = false;
            toyAimValid = false;
            nextAttackSelection = 0;
            foreach (var sheep in flock)
            {
                sheep.NextPathUpdate=0;
                if (introStation && sheep.Agent.enabled) sheep.Agent.enabled=false;
            }
            if (toyView) toyView.gameObject.SetActive(false);
            toyCircle.enabled = false;
            if (toyModel) toyModel.gameObject.SetActive(true);
            EndRocketView();
            if (player) player.enabled = StationRound.Status == RoundStatus.Playing && !usingClaw && !vacuumRoot;
        }

        private bool OnStationTop(Vector3 point)
        {
            if (!toyBox) return false;
            var local = toyBox.transform.InverseTransformPoint(point) - toyBox.center;
            var half = toyBox.size * .5f;
            return Mathf.Abs(local.x) <= half.x + .02f && Mathf.Abs(local.z) <= half.z + .02f &&
                Mathf.Abs(local.y - half.y) <= .24f;
        }

        private void BuildToyBaseGlow()
        {
            toyBaseInk = new Material(Resources.Load<Shader>("ToyDash/StationBaseGlow"));
            toyBaseGlow = new GameObject("Station base lights").transform;
            toyBaseGlow.SetParent(toyModel,false);
            var box = toyBox.transform;
            toyBaseGlow.SetPositionAndRotation(toyBase.position,box.rotation);
            var size = Vector3.Scale(toyBox.size,box.lossyScale);
            var half = new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z))*.5f;
            var properties = new MaterialPropertyBlock();
            void Surface(PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 dimensions)
            {
                var face = Mark(toyBaseGlow,type,Vector3.zero,Vector3.one,toyBaseInk);
                face.SetPositionAndRotation(position,rotation);
                var scale = face.lossyScale;
                face.localScale = new Vector3(dimensions.x/scale.x,dimensions.y/scale.y,dimensions.z/scale.z);
                var renderer = face.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                properties.SetVector("_HalfSize",new Vector4(half.x,half.z,type==PrimitiveType.Quad ? 1 : 0,0));
                renderer.SetPropertyBlock(properties);
            }
            var center = box.TransformPoint(toyBox.center);
            Surface(PrimitiveType.Cube,center,box.rotation,half*2+Vector3.one*.035f);
            if (roomFloorY.HasValue)
            {
                center.y = roomFloorY.Value+.018f;
                Surface(PrimitiveType.Quad,center,box.rotation*Quaternion.Euler(90,0,0),
                    new Vector3(half.x*2+2,half.z*2+2,1));
            }
        }

        private void UpdateToyBeacon(bool prey)
        {
            bool lit = prey && StationRound.ToyAmmo > 0 && StationRound.ToyReload <= 0;
            if (toyBeacon.gameObject.activeSelf != lit) toyBeacon.gameObject.SetActive(lit);
            if (toyBaseGlow.gameObject.activeSelf != lit) toyBaseGlow.gameObject.SetActive(lit);
            if (!lit || !toyModel.gameObject.activeSelf) return;
            toyBaseGlow.SetPositionAndRotation(toyBase.position,toyBox.transform.rotation);

            var offset = view.transform.position - toyBase.position;
            var horizontal = Vector3.ProjectOnPlane(offset,Vector3.up);
            if (horizontal.sqrMagnitude > .001f)
                toyBeacon.rotation = Quaternion.LookRotation(horizontal);
            toyBeacon.position = toyBase.position + Vector3.up * 2.45f;
            var scale = toyModel.lossyScale;
            toyBeacon.localScale = new Vector3(4.5f/scale.x,5.2f/scale.y,1/scale.z);
            toyLamp.transform.position = toyBase.position + Vector3.up*1.48f + horizontal.normalized*.78f;
            toyBaseInk.SetFloat("_Power",1f);
            toyLamp.intensity = 3.8f+.36f*Mathf.Sin(Time.time*3.5f);
            toyBeaconInk.SetFloat("_Brightness",Mathf.Lerp(.56f,1.45f,Mathf.InverseLerp(3,14,offset.magnitude)));
        }

        private SheepRound StationRound => IntroRound ?? Round;

        private void TickToyStation()
        {
            if (!toyBase || !view || !orbit) return;
            toyNotice -= Time.deltaTime;
            // Continue the landing effect even when the final shot exits first person.
            if (toyImpact != null && toyImpact.Root.gameObject.activeSelf)
            {
                toyImpact.Age += Time.deltaTime;
                DrawRocketImpact(toyImpact, .18f + toyImpact.Age, false, 0, PopRadius);
                if (toyImpact.Age >= .4f) toyImpact.Root.gameObject.SetActive(false);
            }
            bool dark = StationRound.Side == Polarity.Chase;
            UpdateToyBeacon(dark);
            if (toyFlight > 0)
            {
                toyFlight = Mathf.Max(0, toyFlight - Time.deltaTime);
                float t = 1 - toyFlight / ToyDuration;
                toyBall.Rotate(480*Time.deltaTime,0,0);
                toyBall.position = Vector3.Lerp(toyStart, toyEnd, t) + Vector3.up * (4*t*(1-t));
                if (toyFlight <= 0)
                {
                    toyBall.gameObject.SetActive(false);
                    PopToyBall(dark);
                    if (StationRound.ToyAmmo == 0) LeaveToyStation();
                }
            }
            var local = toyBox.transform.InverseTransformPoint(player.FootPosition) - toyBox.center;
            var half = toyBox.size * .5f;
            toyNear = Mathf.Abs(local.x) <= half.x+.18f && Mathf.Abs(local.z) <= half.z+.18f &&
                Mathf.Abs(local.y - half.y) < .55f;
            bool blocked = usingClaw || vacuumRoot || dryerModel || disco || (!toySeated && RocketViewActive) ||
                TryGetBlasterState(out _,out _) || ParcelFreezesFlock || StationRound.Status != RoundStatus.Playing;
            bool toggle = Keyboard.current?.fKey.wasPressedThisFrame == true;
            if (toySeated && (toggle || blocked || !dark || !toyNear))
            {
                LeaveToyStation();
                return;
            }
            bool entering=!toySeated;
            if (!toySeated)
            {
                if (!toggle || !toyNear || blocked || !dark || StationRound.ToyAmmo == 0 ||
                    !player.enabled || !orbit.enabled || !player.IsGrounded) return;
                toySeated = true;
                if (king!=null && phase!=Ram.Follow) FinishDash(true);
                foreach (var sheep in flock)
                {
                    sheep.NextPathUpdate=0;
                    // Do not reuse a pursuit path as the first patrol route.
                    var agent=sheep.Agent;
                    if (sheep.Trap==null && !sheep.MagnetPull && !sheep.BubbleBouncing &&
                        !driftingFlock.ContainsKey(sheep) && sheep.JumpDuration<=0 &&
                        agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink)
                        agent.ResetPath();
                }
                toyEntry = 0;
                toyView.gameObject.SetActive(true);
                if (feedbackAudio != null) feedbackAudio.PlayOneShot(feedbackAudio.Grip,.48f);
                player.enabled = false;
            }

            // Share the blaster's first-person pose, input, FOV and renderer restoration.
            BeginRocketView(toyBase.position);
            if(entering && introStation) FaceIntroFlock();
            toyEntry = Mathf.Min(1, toyEntry + Time.deltaTime * 4);
            PoseToyView();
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
            if (toyAimValid) toyAim=hit.point;
            bool ready = toyAimValid && toyFlight <= 0;
            float fade = toyImpact != null && toyImpact.Root.gameObject.activeSelf
                ? Mathf.SmoothStep(0,1,(toyImpact.Age-.15f)/.16f) : 1;
            ShowLandingGuide(toyCircle, hit.point, hit.normal, new Color(.07f,.93f,1f), ready ? fade : 0);
            if (!ready || (introStation && StationRound.ToyAmmo<SheepRound.CannonCapacity)) return;
            if (!orbit.RocketClickAllowed || mouse == null || !mouse.leftButton.wasPressedThisFrame || !StationRound.UseToyShot()) return;
            toyStart = eye + rotation * new Vector3(0,-.24f,.84f);
            toyEnd = toyAim;
            toyFlight = ToyDuration;
            PoseToyView();
            toyCircle.enabled = false;
            toyBall.position = toyStart;
            toyBall.gameObject.SetActive(true);
            toyTrail.Clear();
            toyBall.rotation = rotation * Quaternion.Euler(-18,0,28);
            if (feedbackAudio != null) feedbackAudio.PlayOneShot(toyThump,.88f);
        }

        private void PoseToyView()
        {
            float age = ToyDuration - toyFlight;
            float kick = Mathf.Exp(-10*age) * Mathf.Cos(19*age) * Mathf.Clamp01(toyFlight*10);
            float lift = Mathf.SmoothStep(1,0,toyEntry);
            toyView.localPosition = new Vector3(0,-.59f - .24f*lift - .018f*kick,.48f - .04f*kick);
            if (toyCrown) toyCrown.localPosition = Vector3.forward * (.48f*kick);
            player.RocketKick = Mathf.Max(0,kick);
            RocketPunch = Mathf.Clamp01(1-age/.12f)*.65f;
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
            if (dark && StationRound.Side == Polarity.Chase && StationRound.Status == RoundStatus.Playing)
            {
                int limit = StationRound.ChaseCapacity;
                for (int i=flock.Count-1; i>=0 && cleared < limit; i--)
                {
                    var sheep = flock[i];
                    if (sheep.NightWhite || sheep.Boosted || sheep.Trap != null || sheep.MagnetPull || sheep.BubbleBouncing ||
                        driftingFlock.ContainsKey(sheep) || clawLocks.Contains(sheep) ||
                        !sheep.Visual.gameObject.activeSelf) continue;
                    Vector3 at = sheep.Agent.transform.position;
                    if ((at-toyEnd).sqrMagnitude > PopRadius*PopRadius ||
                        Physics.Linecast(toyEnd+Vector3.up*.22f, at+Vector3.up*.32f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    SpawnCatchPop(sheep);
                    LaunchDefeatedSheep(sheep, toyEnd);
                    cleared++;
                }
                if (StationRound.ResolveCannonHit(cleared))
                    ShowWeaponPressure(view.WorldToScreenPoint(toyEnd), SheepRound.CannonShotPoints);
            }
            PlayRocketImpact(toyImpact, cleared, false, false);
            DrawRocketImpact(toyImpact, .18f, false, 0, PopRadius);
            toyNotice = StationRound.ToyAmmo == 0 ? 3f : 0f;
        }

        private void DrawToyStation()
        {
            if (IntroRound!=null && !introStation) return;
            if (Event.current.type != EventType.Repaint || !toyBase || !view ||
                StationRound.Status != RoundStatus.Playing || Time.timeScale <= 0 ||
                usingClaw || vacuumRoot || disco || (!toySeated && RocketViewActive)) return;
            bool available = StationRound.Side == Polarity.Chase;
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

            int left = Mathf.CeilToInt((float)StationRound.ToyReload);
            string ammo = left > 0 ? $"{left/60:00}:{left%60:00}" : $"{StationRound.ToyAmmo}/{SheepRound.CannonCapacity}";
            if (toySeated)
            {
                float d = h*(.5f + .28f*RocketPunch);
                var ring = new Rect(cx-d/2, (Screen.height-d)/2, d, d);
                GUI.DrawTexture(new Rect(ring.x-2, ring.y-2, d+4, d+4), toyRing,
                    ScaleMode.ScaleToFit, true, 0, ink, 0, 0);
                GUI.DrawTexture(ring, toyRing, ScaleMode.ScaleToFit, true, 0,
                    toyAimValid ? new Color(.35f,1f,.91f) : new Color(1,.32f,.42f), 0, 0);
                Plate($"LMB {GameLanguage.T("Fire")}   {ammo}    F {GameLanguage.T("Exit")}", Screen.width - 4*h, Screen.height - 1.6f*h, toyIcon);
            }
            else if (toyNear)
            {
                string prompt = !available ? GameLanguage.T("Run mode only") : left > 0 ? GameLanguage.T("Reloading")+"  "+ammo : "F  "+GameLanguage.T("Use Toy Cannon")+"  "+ammo;
                Plate(prompt, cx, Screen.height*.72f, toyIcon);
            }
            else if (available)
            {
                Vector3 point = view.WorldToScreenPoint(toyBase.position+Vector3.up*1.65f);
                if (point.z>0 && point.x>0 && point.x<Screen.width && point.y>Screen.height*.24f && point.y<Screen.height*.78f)
                    Plate(ammo, point.x, Screen.height-point.y, toyIcon);
            }
            if (toyNotice > 0)
            {
                style.normal.textColor = new Color32(173,38,68,255);
                Plate(GameLanguage.T("Out of ammo!"), cx, Screen.height*.31f, null, true);
            }
        }
    }
}
