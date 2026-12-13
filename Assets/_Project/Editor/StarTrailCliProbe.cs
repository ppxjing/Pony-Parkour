using UnityEditor;
using UnityEngine;
using Adventure.Player;
using System.Reflection;

public static class StarTrailCliProbe
{
    [InitializeOnLoadMethod]
    private static void CheckRequest()
    {
        if (System.IO.File.Exists("Temp/star-probe-request"))
            EditorApplication.delayCall += Run;
    }

    public static void Run()
    {
        System.IO.File.Delete("Temp/star-probe-request");
        var scenePlayer = Object.FindFirstObjectByType<ThirdPersonMotor>(); 
        if (!scenePlayer) throw new System.Exception("Open the arena scene first");
        var rig = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_prefab/玩家/PlayerRig.prefab"));
        rig.hideFlags = HideFlags.HideAndDontSave;
        try {
        var motor = rig.GetComponentInChildren<ThirdPersonMotor>(true);
        motor.transform.position = scenePlayer.transform.position + Vector3.right * 2f;
        typeof(ThirdPersonMotor).GetProperty("StarBoostActive", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(motor,true);
        var puff = motor.transform.Find("Star Sprint Puffs").GetComponent<ParticleSystem>();
        for (int i = 0; i < 50; i++)
        {
            motor.transform.position += Vector3.forward * .12f;
            puff.Simulate(.02f,true,false,false);
        }
        Debug.Log("STAR_PROBE particles=" + puff.particleCount + " bounds=" + puff.GetComponent<Renderer>().bounds + " material=" + puff.GetComponent<Renderer>().sharedMaterial);
        System.IO.File.WriteAllText("Logs/StarTrailProbe.txt", "particles=" + puff.particleCount + " bounds=" + puff.GetComponent<Renderer>().bounds + " material=" + puff.GetComponent<Renderer>().sharedMaterial);
        
        var orbit = rig.GetComponentInChildren<ThirdPersonOrbitCamera>(true);
        orbit.DistanceOverride = 8.5f;
        orbit.SnapToTarget();
        var cam = orbit.GetComponent<Camera>();
        var rt = new RenderTexture(720,320,24);
        var tex = new Texture2D(720,320,TextureFormat.RGB24,false);
        var previous = RenderTexture.active;
        try {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0,0,720,320),0,0);
            tex.Apply();
            System.IO.File.WriteAllBytes("Logs/StarTrailArena.png",tex.EncodeToPNG());
        } finally { RenderTexture.active = previous; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); }
        if (puff.particleCount < 100) throw new System.Exception("Too few particles");
        } finally { Object.DestroyImmediate(rig); }
    }
}



