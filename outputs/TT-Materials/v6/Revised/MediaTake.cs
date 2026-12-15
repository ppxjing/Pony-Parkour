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
 cam.targetTexture=new RenderTexture(1080,996,24);pic=new Texture2D(1080,996,TextureFormat.RGB24,false);Time.captureFramerate=60; keyboard=InputSystem.AddDevice<Keyboard>();h.StartRound();return;}
 if(n<0){n++;return;}
 bool test=System.IO.File.Exists("test.txt");int count=test?32:237;
 if(n==count){EditorApplication.Exit(0);return;}
 int idx=test?(n%8<4?new int[]{0,44,83,115}[n%8]:new int[]{131,166,191,219}[n%8-4]):n;
 float t=idx<126?idx/30f:5+(idx-126)/30f;
 float ang=test?new float[]{205,25,115,295}[n/8]:205;
 cv.enabled=false;a.Shoot(cam,t,ang);var old=RenderTexture.active;cam.Render();RenderTexture.active=cam.targetTexture;pic.ReadPixels(new Rect(0,0,1080,996),0,0);pic.Apply();System.IO.File.WriteAllBytes("Run/"+n.ToString("0000")+".jpg",pic.EncodeToJPG(96));RenderTexture.active=old;
 n++;
 }catch(System.Exception e){Debug.LogException(e);EditorApplication.Exit(2);}
 }
}
