using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ToyDash;

[InitializeOnLoad]
internal static class FollowerCheck
{
    const string Request="Temp/follower-check";
    const string Key="ToyDash.FollowerCheck";
    const string Dir="outputs/Follower/";
    static int step,frame;
    static float started;
    static SkinnedMeshRenderer caught;
    static double deadline;
    static FollowerCheck()
    {
        EditorApplication.update+=Tick;
        deadline=EditorApplication.timeSinceStartup+90;
    }
    static void Log(string msg)=>File.AppendAllText(Dir+"result.txt",msg+"\n");
    static void Require(bool ok,string msg)
    {
        if (!ok) throw new InvalidOperationException(msg);
        Log("PASS "+msg);
    }
    [MenuItem("Tools/Toy Dash/Verify follower outfit")]
    static void RequestCheck()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!=SheepLabWindow.ScenePath)
            throw new InvalidOperationException("Open ToyDash_Playtest in Edit Mode first.");
        File.WriteAllText(Request,"check");
    }
    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            if (!SessionState.GetBool(Key,false))
            {
                if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                File.Delete(Request);
                Directory.CreateDirectory(Dir);
                File.WriteAllText(Dir+"result.txt",DateTime.Now.ToString("s")+" Unity "+Application.unityVersion+"\n");
                if (File.Exists("Design/Follower/Bonnet.bin")) FollowerBake.Run();
                Require(SheepLabChecks.Rules(Debug.Log)==0,"SheepLab rules");
                Require(SceneManager.GetActiveScene().path==SheepLabWindow.ScenePath,"ToyDash_Playtest");
                SessionState.SetBool(Key,true);
                step=frame=0;
                deadline=EditorApplication.timeSinceStartup+90;
                EditorApplication.EnterPlaymode();
                return;
            }
            if (EditorApplication.timeSinceStartup>deadline) throw new TimeoutException("stage "+step);
            if (!Application.isPlaying || !EditorApplication.isPlaying || frame==Time.frameCount || Time.frameCount<4) return;
            frame=Time.frameCount;
            var arena=UnityEngine.Object.FindFirstObjectByType<SheepArena>();
            var hud=UnityEngine.Object.FindFirstObjectByType<SheepHud>();
            if (!arena || !hud) return;
            if (step==0) {hud.LabRestart(); step++; Log("Started");return;}
            var round=arena.Round;
            if (step==1)
            {
                if (arena.WildCount<10) return;
                if (arena.LabFollowers<4) {arena.LabApproach(false);return;}
                started=Time.time;step++;return;
            }
            if (step==2)
            {
                if (Time.time-started<3.2f) return;
                var list=arena.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.sharedMesh && s.sharedMesh.name=="FollowerBonnet").ToArray();
                Require(list.Length==arena.LabFollowers && list.Length>=4,"outfits "+list.Length);
                caught=list[0];
                Require(caught.sharedMaterials.Length==2 && caught.sharedMaterials[1].shader.isSupported,"fabric");
                var agent=caught.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
                Require(agent.transform.Find("Follower halo").gameObject.activeSelf && Mathf.Abs(agent.radius-.273f)<.001f,"halo and radius");
                Require(Mathf.Abs(agent.transform.Find("Sheep Visual").localScale.x-.7f)<.09f,"70 percent");
                Shot(Camera.main,"game");
                Portrait(caught,"front",1);
                Portrait(caught,"back",-1);
                started=Time.time;step++;return;
            }
            if (step==3)
            {
                if(Time.time-started<.32f)return;
                Portrait(caught,"stride",.1f);
                round.LabSetDarkness(3000);step++;return;
            }
            if(step==4)
            {
                if(round.Side!=Polarity.Chase)return;
                if(caught.sharedMesh.name=="FollowerBonnet")return;
                Require(caught.sharedMaterials.Length==1 && !caught.GetComponentInParent<UnityEngine.AI.NavMeshAgent>().transform.Find("Follower halo").gameObject.activeSelf,"chase restores mesh and removes halo");
                round.LabSetDarkness(1000);step++;return;
            }
            if(round.Side!=Polarity.Catch || arena.LabFollowers!=0)return;
            Require(!arena.GetComponentsInChildren<SkinnedMeshRenderer>().Any(s=>s.sharedMesh && s.sharedMesh.name=="FollowerBonnet"),"purified, team released");
            Log("DONE");
            Stop();
        }
        catch(Exception e){Log("FAIL "+e);Stop();}
    }
    static void Stop()
    {
        if(SessionState.GetBool(Key,false) && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        SessionState.SetBool(Key,false);
    }
    static void Portrait(SkinnedMeshRenderer s,string name,float side)
    {
        var go=new GameObject("Outfit check camera");
        try
        {
            var cam=go.AddComponent<Camera>();cam.enabled=false;cam.nearClipPlane=.01f;
            var visual=s.GetComponentInParent<UnityEngine.AI.NavMeshAgent>().transform.Find("Sheep Visual");
            var focus=visual.position+Vector3.up*.175f;
            go.transform.position=focus+visual.TransformDirection(new Vector3(Mathf.Abs(side)<.5f?.65f:.22f,.26f,.61f*side));
            go.transform.LookAt(focus);
            cam.fieldOfView=52;
            var halo=s.GetComponentInParent<UnityEngine.AI.NavMeshAgent>().transform.Find("Follower halo");
            int oldLayer=s.gameObject.layer, haloLayer=halo.gameObject.layer;
            try
            {
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.27f,.32f,.38f);
                cam.cullingMask=1<<30;
                s.gameObject.layer=halo.gameObject.layer=30;
                Shot(cam,name);
            }
            finally {s.gameObject.layer=oldLayer;halo.gameObject.layer=haloLayer;}
        }
        finally {UnityEngine.Object.DestroyImmediate(go);}
    }
    static void Shot(Camera cam,string name)
    {
        int w=name=="game"?1280:600,h=name=="game"?720:540;
        var rt=RenderTexture.GetTemporary(w,h,24);
        var before=RenderTexture.active; var old=cam.targetTexture;
        var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,w,h),0,0);
            File.WriteAllBytes(Dir+name+".png",tex.EncodeToPNG());
        }
        finally{cam.targetTexture=old;RenderTexture.active=before;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
    }
}
