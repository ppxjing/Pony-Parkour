using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ToyDash
{
    public sealed partial class SheepArena
    {
        // Keep the sweep length and camera independent of the giant sheep's width.
        const int ChargeScale = 5;
        float LaneSpacing => chargeSpacing*ChargeScale;
        const float RecoveryDuration = 3f;
        readonly List<(Transform tree,Vector3 start,Quaternion rotation,Vector3 scale,float age)> flyingSpruces = new();
        ParticleSystem chargeDust, chargeDirt;
        Material mudPaint;
        Color32[] mudColors;
        float sprayClock;
        int sprayBeat;

        Mesh chargeRiderMesh;
        Renderer chargeLeader;
        MaterialPropertyBlock chargeColors;
        GiftPortrait chargeSender;
        RawImage chargeFace;
        RectTransform chargeTag;
        float chargeHatHeight;

        void MountChargeRiders(string avatar)
        {
            // Bake a single seated shepherdess in world axes, with the hips at the origin.
            var source = Instantiate(Resources.Load<GameObject>("PlayerCharacterPrefabs/shepherd"),
                Vector3.zero, Quaternion.identity);
            var seat = source.GetComponent<Adventure.Player.ShepherdAnimator>().SampleChargeSeat();
            var skin = source.GetComponentInChildren<SkinnedMeshRenderer>();
            chargeRiderMesh = new Mesh { name = "Seated shepherdess" };
            skin.BakeMesh(chargeRiderMesh);
            var vertices = chargeRiderMesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = skin.transform.TransformPoint(vertices[i]) - seat;
            chargeRiderMesh.vertices = vertices;
            var normals = chargeRiderMesh.normals;
            for (int i = 0; i < normals.Length; i++)
                normals[i] = skin.transform.TransformDirection(normals[i]);
            chargeRiderMesh.normals = normals;
            chargeRiderMesh.RecalculateBounds();
            var materials = skin.sharedMaterials;
            source.SetActive(false);
            Destroy(source);

            float saddle = shellMesh.bounds.max.y * .86f;
            float scale = .68f / chargeRiderMesh.bounds.size.y;
            chargeHatHeight = saddle + chargeRiderMesh.bounds.max.y * scale;
            foreach (var runner in chargers)
            {
                var rider = new GameObject("Shepherdess", typeof(MeshFilter), typeof(MeshRenderer));
                rider.transform.SetParent(runner, false);
                rider.transform.localPosition = new Vector3(0, saddle, -.065f);
                rider.transform.localScale = Vector3.one * scale;
                rider.GetComponent<MeshFilter>().sharedMesh = chargeRiderMesh;
                rider.GetComponent<MeshRenderer>().sharedMaterials = materials;
            }
            chargeLeader = chargers[ChargeSize/2].GetComponent<Renderer>();
            if (shellMaterial) chargeLeader.sharedMaterial = shellMaterial;
            chargeColors ??= new MaterialPropertyBlock();
            chargeColors.SetVector("_Shepherd", Vector4.zero);
        }

        void CreateOceanSender(string avatar)
        {
            chargeSender = CreateGiftPortrait(avatar, vacuumName);
            if (!gainBadge) return;
            if (!defaultViewerPortrait) defaultViewerPortrait = Resources.Load<Texture2D>("ToyDash/ViewerAvatar");
            var panel = new GameObject("Charge sender", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            panel.raycastTarget = false;
            panel.color = new Color(.09f,.045f,.16f,.86f);
            chargeTag = panel.rectTransform;
            chargeTag.SetParent(gainBadge.parent, false);
            chargeTag.pivot = new Vector2(.5f,0);
            chargeFace = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            chargeFace.transform.SetParent(chargeTag,false);
            chargeFace.raycastTarget = false;
            chargeFace.rectTransform.anchorMin = chargeFace.rectTransform.anchorMax = new Vector2(0,.5f);
            chargeFace.rectTransform.anchoredPosition = new Vector2(33,0);
            chargeFace.rectTransform.sizeDelta = Vector2.one * 54;
            var label = new GameObject("Sender",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(chargeTag,false);
            label.raycastTarget = false;
            label.font = GameLanguage.Font;
            label.fontSize = 34;
            label.supportRichText = false;
            label.text = RivalName;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1,.91f,.55f);
            float width = Mathf.Clamp(label.preferredWidth+12,60,380);
            label.rectTransform.sizeDelta = new Vector2(width,62);
            label.rectTransform.anchoredPosition = new Vector2(29,0);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 34;
            chargeTag.sizeDelta = new Vector2(width+80,66);
        }

        void UpdateChargeLeader()
        {
            var leader = chargeLeader.transform;
            float size = leader.localScale.x;
            bool visible = leader.gameObject.activeSelf && size > LaneSpacing*.1f;
            if (visible)
            {
                var p = leader.position;
                chargeColors.SetVector("_StarBody",new Vector4(p.y-.5f*size,1.4f/size,1.5f,p.x));
                chargeLeader.SetPropertyBlock(chargeColors);
            }
            if (!chargeTag) return;
            var point = view.WorldToViewportPoint(leader.TransformPoint(0,chargeHatHeight,-.065f));
            var center = view.WorldToViewportPoint(leader.position);
            visible &= center.z > 0 && center.x > 0 && center.x < 1 && center.y > 0 && center.y < 1;
            chargeTag.gameObject.SetActive(visible);
            if (!visible) return;
            chargeFace.texture = chargeSender.Portrait ? chargeSender.Portrait : defaultViewerPortrait;
            var screen = ((RectTransform)chargeTag.parent).rect.size;
            float scale = Mathf.Min(screen.x/790,screen.y/950);
            chargeTag.localScale = Vector3.one*scale;
            float margin = (chargeTag.sizeDelta.x*.5f+8)*scale/screen.x;
            chargeTag.anchorMin = chargeTag.anchorMax = new Vector2(Mathf.Clamp(point.x,margin,1-margin),
                Mathf.Clamp(point.y+8*scale/screen.y,.02f,.86f-76*scale/screen.y));
            chargeTag.anchoredPosition = Vector2.zero;
        }

        void ClearChargeRiders()
        {
            if (chargeTag) Destroy(chargeTag.gameObject);
            if (chargeRiderMesh) Destroy(chargeRiderMesh);
            if (chargeSender != null && giftPortraits.Remove(chargeSender) && chargeSender.Portrait)
                Destroy(chargeSender.Portrait);
            chargeSender = null;
        }

        void BeginSpray()
        {
            if (!feedbackBurst) return;
            PreparePeelPuffs();
            chargeDust = Instantiate(peelPuffs,trailRoot);
            chargeDirt = Instantiate(peelPuffs,trailRoot);
            foreach (var ps in new[]{chargeDust,chargeDirt})
            {
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 2400;
                main.gravityModifier = ps == chargeDirt ? 2.7f : 0;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var emission = ps.emission;
                emission.enabled = false;
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.34f),new GradientAlphaKey(0,1)});
                fade.color = gradient;
                var size = ps.sizeOverLifetime;
                size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,ps==chargeDust?.32f:1,1,ps==chargeDust?1.4f:.5f));
                ps.Play();
            }
            sprayClock = 0;
            sprayBeat = 0;
        }

        void SprayHooves(float dt)
        {
            if (!chargeDust) return;
            sprayClock -= dt;
            while (sprayClock<=0)
            {
                sprayClock += .045f;
                sprayBeat++;
                for (int i=0;i<ChargeSize;i++)
                {
                    if (!chargers[i].gameObject.activeSelf) continue;
                    float seed = i*17.17f+sprayBeat*7.41f;
                    Vector3 p = chargers[i].position + vacuumRoot.right*(Mathf.Sin(seed)*LaneSpacing*.37f)
                        -vacuumRoot.forward*(LaneSpacing*.34f);
                    p.y = ChargeFloor(p)+.18f;
                    chargeDust.Emit(new ParticleSystem.EmitParams {
                        position=p, velocity=Vector3.up*(1.2f+.6f*Mathf.Sin(seed))+vacuumRoot.right*Mathf.Cos(seed),
                        startSize=3.5f+Mathf.Sin(seed*3), startLifetime=1.18f,
                        startColor=new Color(.77f,.55f,.31f,.37f)
                    },1);
                    for (int k=0;k<4;k++)
                    {
                        float a = seed+k*2.4f;
                        chargeDirt.Emit(new ParticleSystem.EmitParams {
                            position=p, velocity=Vector3.up*(7+4*Mathf.Sin(a*5))+vacuumRoot.right*(4*Mathf.Cos(a))
                                -vacuumRoot.forward*(2+2*Mathf.Sin(a)),
                            startSize=.21f+.14f*Mathf.Cos(a*3), startLifetime=.76f,
                            startColor=Color.Lerp(new Color(.2f,.08f,.025f),new Color(.55f,.29f,.11f),.5f+.5f*Mathf.Sin(a))
                        },1);
                    }
                }
            }
        }

        void TickTrail(float dt)
        {
            if (!trailRoot) return;
            for (int i=flyingSpruces.Count-1;i>=0;i--)
            {
                var flight = flyingSpruces[i];
                var tree = flight.tree;
                flight.age += dt;
                float t = Mathf.Clamp01(flight.age/1.48f);
                if (!tree || t>=1)
                {
                    if (tree)
                    {
                        tree.gameObject.SetActive(false);
                        tree.SetPositionAndRotation(flight.start,flight.rotation);
                        tree.localScale = flight.scale;
                    }
                    flyingSpruces.RemoveAt(i);
                    continue;
                }
                if (marchRuins)
                {
                    tree.rotation = Quaternion.AngleAxis(89*Mathf.SmoothStep(0,1,t*1.6f),trailRoot.right)*flight.rotation;
                    tree.position = flight.start-Vector3.up*(2*t*t);
                    flyingSpruces[i] = flight;
                    continue;
                }
                float side = Mathf.Sign(Vector3.Dot(flight.start-trailRoot.position,trailRoot.right));
                var velocity = trailRoot.forward*6+trailRoot.right*(side*4);
                tree.position = flight.start+velocity*t+Vector3.up*(44*t*(1-t));
                tree.rotation = Quaternion.AngleAxis(380*t,trailRoot.right+trailRoot.forward*side*.55f)*flight.rotation;
                tree.localScale = flight.scale*Mathf.SmoothStep(1,0,(t-.58f)/.42f);
                flyingSpruces[i] = flight;
            }
            if (vacuumRoot || marchFrame) return;
            restoreAfter -= dt;
            if (restoreAfter<=0) { RestoreTrail(); return; }
            float age = marchRuins ? RecoveryDuration*(1-restoreAfter/RumblingConfig.Regrowth) : RecoveryDuration-restoreAfter;
            if (!marchRuins && age<.85f) return;
            float Growth(float z) => marchRuins
                ? Mathf.SmoothStep(0,1,(age/RecoveryDuration-.55f*ChargeProgress(z))/.45f)
                : Mathf.SmoothStep(0,1,(age-.85f-1.14f*ChargeProgress(z))/.98f);
            foreach (var (item,z,scale) in trailProps)
            {
                float growth = Growth(z);
                if (!item || growth<=0) continue;
                if (item.name=="Tree trunk")
                {
                    if (growth>.85f && !item.activeSelf) item.SetActive(true);
                    continue;
                }
                item.transform.localScale = scale*growth;
                if (!item.activeSelf) item.SetActive(true);
            }
            foreach (var (index,z) in trailTrees)
            {
                float growth = Growth(z);
                if (growth<=0) continue;
                var tree = originalMeadow.GetTreeInstance(index);
                tree.widthScale *= growth;
                tree.heightScale *= growth;
                chargeMeadow.SetTreeInstance(index,tree);
            }
            for (int row=0;row<=mudRows;row++)
            {
                float alpha = 1-Growth(Mathf.Lerp(ChargeStart,chargeEnd,(float)row/mudRows));
                for (int x=0;x<=MudColumns;x++)
                    mudColors[row*(MudColumns+1)+x].a = (byte)(255*alpha);
            }
            mud.colors32 = mudColors;
        }

        RectTransform gainBadge;
        Text gainNumber;
        float gainPulse, gainHold;
        int displayedGain;

        void ShowChargeGain(int amount,bool final)
        {
            if (amount<0 || !view) return;
            if (!gainBadge)
            {
                var layer = new GameObject("Charge gain",typeof(RectTransform),typeof(Canvas));
                var canvas = layer.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = view;
                canvas.planeDistance = view.nearClipPlane+.1f;
                canvas.sortingOrder = 90;
                gainBadge = new GameObject("Gain",typeof(RectTransform)).GetComponent<RectTransform>();
                gainBadge.SetParent(layer.transform,false);
                var image = new GameObject("Sheep",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                image.transform.SetParent(gainBadge,false);
                image.texture = Resources.Load<Texture2D>("RoundResults/Happy_sheep");
                image.rectTransform.sizeDelta = new Vector2(96,90);
                image.rectTransform.anchoredPosition = new Vector2(-95,0);
                image.raycastTarget = false;
                gainNumber = new GameObject("Amount",typeof(RectTransform),typeof(Text),typeof(Outline)).GetComponent<Text>();
                gainNumber.transform.SetParent(gainBadge,false);
                gainNumber.rectTransform.sizeDelta = new Vector2(255,130);
                gainNumber.rectTransform.anchoredPosition = new Vector2(82,0);
                gainNumber.font = GameLanguage.Font;
                gainNumber.fontStyle = FontStyle.Bold;
                gainNumber.fontSize = 88;
                gainNumber.alignment = TextAnchor.MiddleLeft;
                gainNumber.resizeTextForBestFit = true;
                gainNumber.resizeTextMaxSize = 88;
                gainNumber.resizeTextMinSize = 32;
                gainNumber.raycastTarget = false;
                var outline = gainNumber.GetComponent<Outline>();
                outline.effectDistance = new Vector2(4,-4);
                outline.effectColor = new Color(.09f,.055f,.015f,1);
            }
            displayedGain = amount;
            gainNumber.text = "+"+amount;
            gainNumber.color = final ? new Color(1,.85f,.13f) : new Color(.55f,1,.23f);
            gainPulse = final ? .38f : .2f;
            gainHold = final ? 1.65f : 2;
            TickGain(0);
        }

        void ClearGain()
        {
            if (gainBadge) Destroy(gainBadge.parent.gameObject);
            gainBadge = null;
            displayedGain = 0;
        }

        void TickGain(float dt)
        {
            if (!gainBadge) return;
            gainPulse = Mathf.Max(0,gainPulse-dt);
            if (!vacuumRoot && (gainHold-=dt)<=0) { ClearGain(); return; }
            var size = ((RectTransform)gainBadge.parent).rect.size;
            float scale = Mathf.Min(size.x/950,size.y/980);
            float bounce = 1+gainPulse*Mathf.Sin(gainPulse*8);
            gainBadge.localScale = Vector3.one*scale*bounce*Mathf.SmoothStep(0,1,gainHold/.28f);
            var target = view.WorldToViewportPoint(ball && ball.gameObject.activeSelf ? ball.position : player.FootPosition);
            // Offset from the shepherdess, who stands directly behind the ball.
            float side = target.x>.62f ? -1 : 1;
            float x = Mathf.Clamp(target.x+side*Mathf.Min(.215f,330*scale/Mathf.Max(1,size.x)),.23f,.77f);
            float y = Mathf.Clamp(target.y-.09f,.23f,.43f);
            gainBadge.anchorMin = gainBadge.anchorMax = new Vector2(x,y);
            gainBadge.anchoredPosition = Vector2.zero;
            if (chargeTag && chargeSender != null)
            {
                chargeFace.texture = chargeSender.Portrait ? chargeSender.Portrait : defaultViewerPortrait;
                chargeTag.localScale = Vector3.one * scale;
                chargeTag.anchorMin = chargeTag.anchorMax = new Vector2(x,y);
                chargeTag.anchoredPosition = Vector2.up * (66 * scale);
            }
        }
    }
}
