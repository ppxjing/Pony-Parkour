using ToyDash;
using UnityEngine;
using UnityEngine.UI;

namespace HunterOrPrey
{
    internal enum MapId { Forest, Antarctica, Egypt, Japan, Korea, USA }

    internal static class RoundMap
    {
        internal static readonly MapId[] All = (MapId[])System.Enum.GetValues(typeof(MapId));
        static MapId? last;
        internal static MapId Current => last ?? MapId.Forest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => last = null;

        internal static void Pick(MapId? choice)
        {
            if (choice.HasValue) { last = choice; return; }
            int index = Random.Range(0, All.Length - (last.HasValue ? 1 : 0));
            if (last.HasValue && index >= (int)last.Value) index++;
            last = All[index];
        }
    }

    public sealed partial class HunterStartPageController
    {
        public static bool MapSelectionEnabled => false;

        GameObject maps;
        RectTransform mapGrid;
        Vector2 mapSize;

        void CloseMaps()
        {
            LiveMetrics.Current?.Funnel("map_back",Time.realtimeSinceStartupAsDouble);
            maps.SetActive(false);
            OpenSettings();
        }

        void Launch(MapId? choice)
        {
            if (leaving) return;
            HunterSettings.EquipOutfit(outfitIndex);
            LiveMetrics.Current?.Funnel(MapSelectionEnabled ? "map_confirm" : "load_start",Time.realtimeSinceStartupAsDouble);
            RoundMap.Pick(choice);
            Navigate(gameplayScene);
        }

        void LateUpdate()
        {
            if (maps && maps.activeSelf) FitMaps();
        }

        void FitMaps()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size == mapSize || size.x <= 0 || size.y <= 0) return;
            mapSize = size;
            int columns = size.x < size.y ? 2 : 3;
            int rows = 6 / columns;
            float height = rows * 290 + 252;
            mapGrid.localScale = Vector3.one * Mathf.Min(size.x/(columns*440+56),size.y/height);
            mapGrid.Find("Caption Choose a map").localPosition = Vector3.up * (height/2-67);
            for(int i=0;i<RoundMap.All.Length;i++)
                mapGrid.Find(RoundMap.All[i].ToString()).localPosition = new Vector3(
                    (i%columns-(columns-1)*.5f)*440, ((rows-1)*.5f-i/columns)*290,0);
            mapGrid.Find("Back").localPosition = new Vector3(-248,68-height/2,0);
            mapGrid.Find("Random map").localPosition = new Vector3(106,68-height/2,0);
        }

        public void ShowMaps()
        {
            if (!MapSelectionEnabled)
            {
                Launch(MapId.Forest);
                return;
            }
            HidePanels();
            if (forestActions) forestActions.gameObject.SetActive(false);
            if (maps) { maps.SetActive(true); FitMaps(); return; }
            var veil=Surface(transform,"Maps",0,0,0,0,new Color32(4,29,32,237));
            veil.raycastTarget=true;
            veil.rectTransform.anchorMin=Vector2.zero;
            veil.rectTransform.anchorMax=Vector2.one;
            maps=veil.gameObject;
            mapGrid=new GameObject("Map grid",typeof(RectTransform)).GetComponent<RectTransform>();
            mapGrid.SetParent(veil.transform,false);
            Caption(mapGrid,"Choose a map",0,0,850,57).color=Amber;
            foreach(var id in RoundMap.All)
            {
                var card=Surface(mapGrid,id.ToString(),0,0,414,264,Color.white);
                card.raycastTarget=true;
                var button=card.gameObject.AddComponent<Button>();
                button.targetGraphic=card;
                var colors=button.colors;
                colors.normalColor=new Color32(74,120,112,255);
                colors.highlightedColor=colors.selectedColor=Amber;
                colors.pressedColor=Ivory;
                button.colors=colors;
                button.onClick.AddListener(()=>Launch(id));
                var art=new GameObject("Postcard",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                art.transform.SetParent(card.transform,false);
                art.rectTransform.sizeDelta=new Vector2(404,196);
                art.rectTransform.anchoredPosition=Vector2.up*29;
                art.texture=Resources.Load<Texture2D>("Maps/Cards/"+id);
                art.raycastTarget=false;
                Surface(card.transform,"Label",0,-98,404,58,Pine);
                Caption(card.transform,id==MapId.Korea ? "South Korea" : id.ToString(),0,-98,390,34);
            }
            Action(mapGrid,"Back",0,0,234,34,CloseMaps);
            var random=Action(mapGrid,"Random map",0,0,440,41,()=>Launch(null));
            random.GetComponentInChildren<Text>().color=Pine;
            var palette=random.colors;
            palette.normalColor=Amber;
            palette.selectedColor=palette.highlightedColor=Ivory;
            palette.pressedColor=Color.white;
            random.colors=palette;
            FitMaps();
        }
    }
}
