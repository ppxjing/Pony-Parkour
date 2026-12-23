using System.IO;
using UnityEditor;
using UnityEngine;
using ToyDash;

public static class MapBake
{
    const string Root="Assets/_Project/Resources/Maps/";
    static Color Tint(string hex)
    {
        ColorUtility.TryParseHtmlString("#"+hex,out var c);
        return c;
    }

    static T Asset<T>(string name,T data) where T : Object
    {
        string path=Root+name;
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old) { AssetDatabase.CreateAsset(data,path); return data; }
        EditorUtility.CopySerialized(data,old);
        Object.DestroyImmediate(data);
        return old;
    }

    static Mesh Shape(string id)
    {
        using var input=new BinaryReader(File.OpenRead("Logs/MapBake/"+id+".bin"));
        var count=(int)input.BaseStream.Length/15;
        var xyz=new Vector3[count];
        var colors=new Color32[count];
        var indices=new int[count];
        for(int i=0;i<count;i++)
        {
            xyz[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            var c=new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),255);
            colors[i]=((Color)c).linear;
            indices[i]=i;
        }
        var mesh=new Mesh {name=id,vertices=xyz,colors32=colors,triangles=indices};
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.Optimize();
        return Asset(id+".asset",mesh);
    }

    [MenuItem("Maps/Bake postcards and prefabs")]
    public static void Run()
    {
        var palette=Asset("Palette.mat",new Material(Shader.Find("ToyDash/MapPalette")) {
            name="Palette",enableInstancing=true });
        void Theme(string id,string tree,string accent,string landmark,string grass,string path,string bush,string rock)
        {
            var go=new GameObject(id);
            try
            {
                var cfg=go.AddComponent<MapTheme>();
                cfg.tree=Shape(tree);
                cfg.accent=Shape(accent);
                cfg.landmark=Shape(landmark);
                if(id=="Antarctica") { cfg.prey=Shape("Penguin"); cfg.predator=Shape("Bear"); }
                var floor=new Material(Shader.Find("ToyDash/MapGround")){name=id+"Ground",color=Tint(grass)};
                floor.SetColor("_Path",Tint(path));
                cfg.ground=Asset(id+"Ground.mat",floor);
                cfg.palette=palette;
                cfg.foliage=Tint(bush);
                cfg.rock=Tint(rock);
                PrefabUtility.SaveAsPrefabAsset(go,Root+id+".prefab");
            }
            finally { Object.DestroyImmediate(go); }
        }
        Theme("Antarctica","Ice","Floe","Igloo","c5edff","8dcce9","b2e1f2","85bad3");
        Theme("Egypt","Palm","Obelisk","Pyramid","f4c377","d99346","bb973c","d78945");
        Theme("Japan","Sakura","Lantern","Torii","accd73","eeb79b","ee839e","967577");
        Theme("Korea","Maple","Pagoda","Pavilion","e0ab52","bc7545","db5c2d","927265");
        Theme("USA","Mesa","Cactus","Windmill","e79557","b65832","b29448","bd593b");
        AssetDatabase.SaveAssets();
        Debug.Log("Baked five map themes");
    }
}
