using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace ToyDash
{
 // Temporary local probe. Arm only in a test build by placing an empty
 // live-fields.once beside the executable. Never overwrite an existing report.
 internal sealed class LiveFieldProbe
 {
  readonly string report;
  LiveFieldProbe(string path) { report = path; }

  static bool Identifier(string name) =>
   System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[A-Za-z_][A-Za-z0-9_-]{0,63}\z");

  internal static LiveFieldProbe Begin(string dataPath, string[] args)
  {
   try {
    var folder = Path.GetDirectoryName(dataPath);
    if (!File.Exists(Path.Combine(folder, "live-fields.once"))) return null;
    var names = new SortedSet<string>(StringComparer.Ordinal);
    for (int i = 1; i < args.Length; i++) {
     string arg = args[i];
     if (!arg.StartsWith("--", StringComparison.Ordinal)) continue;
     int eq = arg.IndexOf('=');
     string key = eq < 0 ? arg : arg.Substring(0, eq);
     if (!Identifier(key.Substring(2))) continue;
     names.Add(key);
     // Known options always take a value, even if that value starts with "--".
     if (eq < 0 && (key=="--auth-token" || key=="--session-id" || key=="--play-id" ||
         key=="--ws-port" || key=="--language" || key=="--game-id")) i++;
    }
    string path = Path.Combine(folder, "live-fields.txt");
    using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write)))
     foreach (string key in names) writer.WriteLine(key);
    return new LiveFieldProbe(path);
   } catch (Exception) { return null; } // Never send diagnostic errors to Unity logs.
  }

  internal void Record(string json)
  {
   try {
    var names = new SortedSet<string>(StringComparer.Ordinal);
    using (var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(json)) { MaxDepth = 32 }) {
     while (reader.Read()) {
      if (reader.TokenType != Newtonsoft.Json.JsonToken.PropertyName) continue;
      string key = (string)reader.Value;
      if (Identifier(key)) names.Add(key);
     }
    }
    File.AppendAllLines(report, names);
   } catch (Exception) { } // Do not log parser messages containing payload text.
  }
 }

 // Receive-only. Keep profile fields out of outgoing GAME_EVENT payloads.
 internal sealed class LiveHostProfile
 {
  internal readonly string Nickname, AvatarUrl, Region, UserId, RoomId;
  internal readonly bool HasUserInfo;
  LiveHostProfile(string nickname, string avatarUrl, string region, string userId, string roomId, bool hasUserInfo)
  {
   Nickname = nickname;
   AvatarUrl = avatarUrl;
   Region = region;
   UserId = userId;
   RoomId = roomId;
   HasUserInfo = hasUserInfo;
  }

  internal static LiveHostProfile Parse(string json)
  {
   try {
    using var reader = new Newtonsoft.Json.JsonTextReader(new StringReader(json))
     { MaxDepth = 32, DateParseHandling = Newtonsoft.Json.DateParseHandling.None };
    var root = Newtonsoft.Json.Linq.JObject.Load(reader);
    if (!(root["payload"] is Newtonsoft.Json.Linq.JObject payload)) return null;
    var user = payload["user_info"] as Newtonsoft.Json.Linq.JObject;
    var room = payload["room_info"] as Newtonsoft.Json.Linq.JObject;
    // Only explicit authentication fields. Never substitute session, play or viewer identifiers.
    string Id(Newtonsoft.Json.Linq.JObject source, string key, string alias)
    {
     var token = source?[key] ?? source?[alias];
     if (token?.Type != Newtonsoft.Json.Linq.JTokenType.String &&
         token?.Type != Newtonsoft.Json.Linq.JTokenType.Integer) return null;
     string value = token.ToString().Trim();
     return value.Length is > 0 and <= 128 && value != "0" && !value.StartsWith("-", StringComparison.Ordinal)
         ? value : null;
    }
    var userId = Id(user,"user_id","userId") ?? Id(payload,"user_id","userId");
    var roomId = Id(payload,"room_id","roomId") ?? Id(room,"room_id","roomId") ?? Id(user,"room_id","roomId");
    if (user == null && userId == null && roomId == null) return null;
    string Field(string name)
    {
     var token = user?[name];
     if (token?.Type != Newtonsoft.Json.Linq.JTokenType.String) return null;
     var value = ((string)token).Trim();
     return value.Length == 0 ? null : value;
    }
    var region = Field("region");
    if (region != null && !System.Text.RegularExpressions.Regex.IsMatch(region, "^[a-zA-Z]{2}$")) region = null;
    return new LiveHostProfile(Field("nickname"), Field("avatar_url"), region?.ToUpperInvariant(),
        userId, roomId, user != null);
   } catch (Newtonsoft.Json.JsonException) { return null; }
  }
 }

 public sealed class TikTokLocalBridge:MonoBehaviour
 {
  [Serializable] class Message {public string type,version="1.0.0",auth_token,session_id,reason,message,error_code;public int reason_code;public long timestamp;public bool success;public Info client_info;public Payload payload;}
  const string HunterOrPreyGameId = "7715411641969494804";
  [Serializable] class Info {public string game_id;}
  static string ResolveGameId()
  {
   var id = Arg("--game-id");
   if (string.IsNullOrWhiteSpace(id) || id.StartsWith("--", StringComparison.Ordinal))
    id = Environment.GetEnvironmentVariable("TOY_DASH_GAME_ID");
   return string.IsNullOrWhiteSpace(id) ? HunterOrPreyGameId : id.Trim();
  }
  [Serializable] class Payload {public string command,@event;public Data data;}
  [Serializable] class Data {public string interaction_id,play_id,instruction,trigger_avatar_url,trigger_nick_name,trigger_encrypted_id,comment_text;public int count;public Ack ack_data;}
  [Serializable] class Ack {public string interaction_id;public bool result;public long ack_timestamp;}
  sealed class Result {public bool Completed,Success;public int Deliveries=1;}
  ClientWebSocket socket;CancellationTokenSource cancel;
  readonly ConcurrentQueue<string> incoming=new ConcurrentQueue<string>();
  readonly Queue<Message> outgoing=new Queue<Message>();
  readonly Dictionary<string,Result> results=new Dictionary<string,Result>();
  const int ReceiptLimit = 4096;
  readonly Queue<string> receiptOrder = new Queue<string>();
  SessionReceiptArchive archive;
  bool ReserveReceipt(string id, int slot, int count)
  {
   try {
    if(archive != null && archive.TryGet(id,out bool previous)){LiveMetrics.Current?.Request(slot,count,true);AckFor(id,previous);return false;}
    if(results.Count >= ReceiptLimit){
     string oldest=receiptOrder.Peek();
     var record=results[oldest];
     if(!record.Completed)throw new InvalidOperationException("Receipt still pending");
     if(archive==null)archive=new SessionReceiptArchive();
     archive.Add(oldest,record.Success);
     receiptOrder.Dequeue();
     results.Remove(oldest);
    }
    receiptOrder.Enqueue(id);
    return true;
   } catch(Exception error){
    Debug.LogException(error);
    status="Gift receipt storage unavailable. Restart the session.";
    BeginClose(false);
    return false;
   }
  }
  Task sending;bool closing,quitting,quitAllowed;float authDeadline;
  SheepHud panel;
  string play,gameId,status="";
  LiveFieldProbe fieldProbe;
  internal string HostKey => Authenticated ? LiveMetrics.HostKey(gameId,play) : null;
  internal string GameId => Authenticated ? gameId : null;
  public bool Authenticated {get;private set;}
  internal LiveHostProfile HostProfile { get; private set; }
  public int Acknowledged {get;private set;}
  public string Status=>status;
  public string LastInteraction {get;private set;}
  public bool LastResult {get;private set;}
  public string LastErrorCode {get;private set;}
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Install()
  {
   if(Arg("--ws-port")==null)return;
   var g=new GameObject("TikTok local session");DontDestroyOnLoad(g);g.AddComponent<TikTokLocalBridge>();
  }
  static string Arg(string key){var a=Environment.GetCommandLineArgs();for(int i=0;i<a.Length;i++){if(a[i].StartsWith(key+"=",StringComparison.Ordinal))return a[i].Substring(key.Length+1);if(a[i]==key&&i+1<a.Length)return a[i+1];}return null;}
  async void Start()
  {
   fieldProbe=LiveFieldProbe.Begin(Application.dataPath,Environment.GetCommandLineArgs());
   LiveHitchAnalytics.Bridge=this;
   LiveHitchAnalytics.StartLive();
   Application.wantsToQuit+=WantsToQuit;Application.runInBackground=true;
   int port;if(!int.TryParse(Arg("--ws-port"),out port)||port<1||port>65535||string.IsNullOrEmpty(Arg("--auth-token"))||string.IsNullOrEmpty(Arg("--play-id"))||string.IsNullOrEmpty(Arg("--language"))){LiveHitchAnalytics.EndLive("invalid_launch");status="Invalid TikTok launch parameters. Restart from TikTok LIVE Studio.";return;}
   gameId=ResolveGameId();
   if(string.IsNullOrWhiteSpace(gameId)){LiveHitchAnalytics.EndLive("missing_game");status="Set the Toy Dash Game ID (--game-id or TOY_DASH_GAME_ID).";return;}
   play=Arg("--play-id");
   cancel=new CancellationTokenSource();socket=new ClientWebSocket();socket.Options.KeepAliveInterval=TimeSpan.FromSeconds(15);
   try{
    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token)){timeout.CancelAfter(4000);await socket.ConnectAsync(new Uri("ws://127.0.0.1:"+port),timeout.Token);}
    await Send(new Message{type="AUTH",auth_token=Arg("--auth-token"),session_id=Arg("--session-id"),timestamp=Now(),client_info=new Info{game_id=gameId}});
    authDeadline=Time.realtimeSinceStartup+5;
    await Receive();
   }catch(Exception error){if(!closing)Debug.LogWarning("[TikTok] Receive ended: "+error.Message);incoming.Enqueue("END");}
  }
  static long Now()=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
  async Task Send(Message m){if(socket==null||socket.State!=WebSocketState.Open)return;var b=Encoding.UTF8.GetBytes(JsonUtility.ToJson(m));await socket.SendAsync(new ArraySegment<byte>(b),WebSocketMessageType.Text,true,cancel.Token);}
  async Task Receive()
  {
   var buffer=new byte[8192];
   while(socket.State==WebSocketState.Open||socket.State==WebSocketState.CloseSent){
    while(incoming.Count>=256)await Task.Delay(10,cancel.Token);
    using(var stream=new MemoryStream()){
    WebSocketReceiveResult r;do{
     r=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),cancel.Token);
     if(r.MessageType==WebSocketMessageType.Close){if(socket.State==WebSocketState.CloseReceived)await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",CancellationToken.None);incoming.Enqueue("END");return;}
     if(r.MessageType!=WebSocketMessageType.Text)throw new IOException("Expected text");
     stream.Write(buffer,0,r.Count);if(stream.Length>262144)throw new IOException("Message limit");
    }while(!r.EndOfMessage);
    incoming.Enqueue(Encoding.UTF8.GetString(stream.ToArray()));
   }}incoming.Enqueue("END");
  }
  void Update()
  {
   if(authDeadline>0&&!Authenticated&&Time.realtimeSinceStartup>authDeadline){authDeadline=0;LiveHitchAnalytics.EndLive("auth_timeout");BeginClose(false);}
   string json;int limit=0;
   double deadline = Time.realtimeSinceStartupAsDouble + 0.002;
   while(limit++<32 && Time.realtimeSinceStartupAsDouble < deadline && incoming.TryDequeue(out json)){
    if(json=="END"){End();continue;}
    Message m;try{m=JsonUtility.FromJson<Message>(json);}catch{continue;}if(m==null)continue;
    if(fieldProbe!=null && m.type=="AUTH_RESULT"){fieldProbe.Record(json);fieldProbe=null;}
    if(m.type=="AUTH_RESULT"){
     if(closing || authDeadline<=0)continue;
     authDeadline=0;
     Authenticated=m.success;
     HostProfile=m.success ? LiveHostProfile.Parse(json) : null;
     if(m.success)LiveMetrics.Current?.Connected(Time.realtimeSinceStartupAsDouble,HostKey,HostProfile,GameId);
     else LiveHitchAnalytics.EndLive("auth_failed");
     LastErrorCode=m.error_code;
     status=m.success?"":"TikTok authentication failed ("+m.error_code+"). Restart from TikTok LIVE Studio.";
     if(!m.success)BeginClose(false);
     continue;
    }
    if(m.type=="DISCONNECT"){LiveMetrics.Current?.PlatformDisconnect(m.reason_code);LiveHitchAnalytics.EndLive("platform_disconnect");BeginClose(false);continue;}
    if(!Authenticated||closing||m.type!="GAME_COMMAND"||m.payload==null||m.payload.command!="TRIGGER_EFFECT"||m.payload.data==null)continue;
    var d=m.payload.data;if(string.IsNullOrEmpty(d.interaction_id)||d.interaction_id.Length>160)continue;
    d.instruction=d.instruction?.Trim();
    int slot=ToyGiftQueue.ResolveSlot(d.instruction);
    Result result;if(results.TryGetValue(d.interaction_id,out result)){LiveMetrics.Current?.Request(slot,d.count,true);if(result.Completed)AckFor(d.interaction_id,result.Success);else result.Deliveries=Math.Min(32,result.Deliveries+1);continue;}
    // Keep interaction IDs for this session so retries cannot grant a gift twice.
    if(!ReserveReceipt(d.interaction_id,slot,d.count))continue;
    LiveMetrics.Current?.Request(slot,d.count,false);
    result=new Result();results.Add(d.interaction_id,result);
    Action<bool> complete=ok=>{if(result.Completed)return;if(!ok)LiveMetrics.Current?.Reject(slot,d.count);result.Completed=true;result.Success=ok;for(int n=0;n<result.Deliveries;n++)AckFor(d.interaction_id,ok);};
    if(d.play_id!=play){complete(false);continue;}
    if (!panel) panel = FindFirstObjectByType<SheepHud>();
    bool accepted = panel && (panel.ReceiveLiveGift(d.instruction, d.count, d.trigger_nick_name, d.trigger_avatar_url, d.trigger_encrypted_id, paid: slot >= 0)
      || panel.AcceptComment(d.instruction, d.comment_text, d.count, true, d.trigger_encrypted_id));
    if (accepted && (string.Equals(d.instruction,"web_like",StringComparison.OrdinalIgnoreCase) ||
        string.Equals(d.instruction,"AudienceLike",StringComparison.OrdinalIgnoreCase)))
        LiveMetrics.Current?.Likes(d.count);
    complete(accepted);
   }
   if(sending!=null&&sending.IsCompleted){if(sending.IsFaulted)End();sending=null;}
   if(!closing&&sending==null&&outgoing.Count>0&&socket!=null&&socket.State==WebSocketState.Open)sending=SendPending();
  }
  async Task SendPending()
  {
   double deadline = Time.realtimeSinceStartupAsDouble + 0.001;
   for (int sent = 0; sent < 32 && outgoing.Count > 0 && !closing; sent++)
   {
    await Send(outgoing.Dequeue());
    if (Time.realtimeSinceStartupAsDouble >= deadline) break;
   }
  }
  void AckFor(string id,bool result){Acknowledged++;LastInteraction=id;LastResult=result;outgoing.Enqueue(new Message{type="GAME_EVENT",timestamp=Now(),payload=new Payload{@event="GAME_TRIGGER_ACK",data=new Data{play_id=play,ack_data=new Ack{interaction_id=id,result=result,ack_timestamp=Now()}}}});}
  void End(){HostProfile=null;LiveHitchAnalytics.EndLive(quitting?"quit":Authenticated?"connection_lost":"connect_failed");Authenticated=false;authDeadline=0;if(string.IsNullOrEmpty(status))status="TikTok session ended. Restart the game from TikTok LIVE Studio.";}
  async void BeginClose(bool normalExit)
  {
   if(closing)return;closing=true;End();
   try{
    if(sending!=null)await sending;
    while(outgoing.Count>0&&socket.State==WebSocketState.Open)await Send(outgoing.Dequeue());
    if(normalExit&&socket!=null&&socket.State==WebSocketState.Open)await Send(new Message{type="DISCONNECT",reason_code=101,reason="GAME_EXIT",message="Game closed",timestamp=Now()});
    if(socket!=null&&socket.State==WebSocketState.Open)await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"Session ended",CancellationToken.None);
   }catch(Exception){}
   if(quitting){quitAllowed=true;Application.Quit();}
  }
  bool WantsToQuit(){if(quitAllowed||socket==null||socket.State!=WebSocketState.Open)return true;quitting=true;BeginClose(true);return false;}
  void OnGUI(){
        if(SheepHud.CinematicPlaying)return;
        if(!string.IsNullOrEmpty(status))GUI.Box(new Rect(20,20,600,55),status);}
  void OnDestroy(){HostProfile=null;if(LiveHitchAnalytics.Bridge==this){LiveHitchAnalytics.EndLive("bridge_destroyed");LiveHitchAnalytics.Bridge=null;}archive?.Dispose();Application.wantsToQuit-=WantsToQuit;cancel?.Cancel();socket?.Abort();socket?.Dispose();cancel?.Dispose();}
 }
}





