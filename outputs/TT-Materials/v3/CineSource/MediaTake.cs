using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using ToyDash;
[InitializeOnLoad] static class MediaTake {
 static MediaTake(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("MediaTake",false)) EditorApplication.update+=Step;};}
 public static void Run(){
 if(!Application.dataPath.Contains("CineTake"))throw new System.Exception("isolation");
 UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/ToyDash_Playtest.unity");
 SessionState.SetBool("MediaTake",true); EditorApplication.EnterPlaymode();}
 static int last=-1,n=-25; static Camera cam; static Canvas cv; static Texture2D pic; static SheepHud h; static SheepArena a; static Keyboard keyboard;
 static void Step(){
 if(!EditorApplication.isPlaying||last==Time.frameCount)return;
 last=Time.frameCount;
 try{
 if(!cam){
 cam=Camera.main;h=Object.FindFirstObjectByType<SheepHud>();a=Object.FindFirstObjectByType<SheepArena>();cv=h.GetComponentInParent<Canvas>();if(!cv)cv=GameObject.Find("Toy Dash Canvas").GetComponent<Canvas>();
 cv.renderMode=RenderMode.ScreenSpaceCamera;cv.worldCamera=cam;cv.planeDistance=cam.nearClipPlane+.02f;
 cam.targetTexture=new RenderTexture(1920,1080,24);pic=new Texture2D(1920,1080,TextureFormat.RGB24,false);Time.captureFramerate=60; keyboard=InputSystem.AddDevice<Keyboard>();h.StartRound();return;}
 if(n<0){n++;return;}
 bool test=System.IO.File.Exists("test.txt");int count=test?72:500;
 if(n==count){EditorApplication.Exit(0);return;}
 float t=test?new float[]{0,.9f,1.8f,2.66f,3.16f,3.62f,4.26f,4.58f,5.3f,6.4f,7.3f,8.25f}[n%12]:n/60f;
 float ang=test?new float[]{-75,160,205,-110,40,90}[n/12]:205;
 cv.enabled=false;a.Shoot(cam,t,ang);var old=RenderTexture.active;cam.Render();RenderTexture.active=cam.targetTexture;pic.ReadPixels(new Rect(0,0,1920,1080),0,0);pic.Apply();System.IO.File.WriteAllBytes("Run/"+n.ToString("0000")+".jpg",pic.EncodeToJPG(96));RenderTexture.active=old;
 n++;
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
 }
}
