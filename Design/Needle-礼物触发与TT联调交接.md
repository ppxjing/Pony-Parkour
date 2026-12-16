# Needle 礼物触发、指令与 TT 联调交接

整理日期：2026-11-29。本文是 Needle 项目资料归档，供 Toy Dash 后续接入参考；不表示这些礼物已经移植到 Pony-Parkour。

## 版本与入口

Needle 工作区：`E:\TT Gaming\needle haystack`。恢复版源码位于 `OriginalRecovery/RecoveredProject/ExportedProject/Assets/Recovery`；标准服务位于 `needle-haystack-simulator-main/Tools/TikTok`。恢复版、独立原型、各 Evidence 测试副本和交付 ZIP 是不同产物，测试结果必须绑定具体包。

## 触发链路

标准模式：观众互动 → TT 平台映射 instruction/count → HTTPS Webhook → standard-service.mjs 验签、去重 → 本机 WebSocket GAME_COMMAND/TRIGGER_EFFECT → TikTokLocalBridge → RecoveryGiftPanel.QueueCopies → 礼物队列 → 游戏效果。游戏发送 GAME_TRIGGER_ACK，服务提交 event/ack；接受队列的成功回执不能等同于动画结束或实际草量到账。

字段：interaction_id、play_id、instruction、count、comment_text、trigger_nick_name、trigger_avatar_url、trigger_encrypted_id。重投使用相同事件 ID，避免重复效果；昵称/头像必须与每次效果对应。Secret 只配置在服务主机，不放入游戏或文档。

## 礼物目录与名称

下表从当前 RecoveryGiftCatalog 提取。内部 ID、Game Command Name、平台礼物名是不同字段；价格及平台送礼映射以飞书表和后台实际配置为准。HaystackDrop / StrawSahur、PigParade / TralaleroTralala 有历史命名差异，平台接入前核对实际 Routes，不能只根据展示名推断可用指令。ResetGameNow 属历史内部功能，不列为现行礼物。

| 内部键（含历史别名） | Game Command Name |
|---|---|
| StrawSahur | Straw Sahur |
| HaystackDrop | Haystack Drop |
| RapidSweep | Rapid Sweep |
| HotPotato | Hot Potato |
| HayCourier | Hay Courier |
| BeeSwarm | Bee Swarm |
| HayBlower | Hay Blower |
| HayVacuum | Hay Vacuum |
| Yeet | Yeet Cannon |
| HayRover | Hay Rover |
| Jail | Jail |
| Airdrop | Airdrop |
| HarvestFlamethrower | Hay Flamethrower |
| TralaleroTralala / PigParade | Tralalero Tralala |
| StreamerClones | Clones |
| HayRain | Hay Rain |
| HayEngraving | Hay Engraving |
| Tornado | Tornado |
| MeteorLasso | Meteor Crash |
| Airstrike | Airstrike |
| StrawAscension | Straw Spotlight |

## 点赞、评论与连续礼物

AudienceLike 为点赞入口；AudienceComment / MORE 为评论入口，comment_text 为 MORE。普通标准模式历史本地验证为每 100 赞抽一次、每 5 条 MORE 出一个送草工，批量保留余数；轮盘设置可能改变阈值，以当前设置为准，Esc 保存设置。抽奖有独立奖池和优先级，送草工可并行出行；普通礼物排队，中奖礼物优先。

count 必须逐份保留，不能只播放一次就认为整个批次完成。历史 ×50 Sahur 本地模拟达到 50 次撞击；不代表所有礼物 ×50 或真实 LIVE 通过。当前标准服务与游戏队列的实际限制以以下源码摘录为准，旧 README 的 1–20 限制属于旧说明。

本地调试：开发约定用 T 开关面板、数字与 Ctrl+数字选择礼物；实际恢复版键位需按面板和当前实现核对。正式交付需关闭调试入口，验证正式直播触发仍然有效。

## 联调操作

在 Needle 根目录执行；Node.js 22+，准备匹配版本的游戏包。

```powershell
ttgame config set --game-id 7709460843868113685 --app-key <AppKey>
ttgame console --api-port <本机空闲端口>
node .\needle-haystack-simulator-main\Tools\TikTok\standard-service.mjs --recovered --game .\OriginalRecovery\Builds\TikTokRecoveryPreview\NeedleInAHaystack.exe --play-id <主播play_id> --language en --api-base http://127.0.0.1:<本机空闲端口>/webcast/game_revenue/interaction/open
```

Secret 通过 ttgame 交互配置或 TIKTOK_APP_SECRET 注入。默认 Webhook 为 http://127.0.0.1:3939/webhook；工具填写可访问的地址。正式环境使用已登记 HTTPS Webhook，转发时保留原始请求体和签名头；删除本地 --api-base，使用服务默认正式地址。--legacy-ttgame 仅用于旧本地工具兼容，不用于正式 API。

流程：start_game → 按响应指定间隔 heartbeat → 模拟同一 play_id 的 instruction/count → 检查 Webhook 验签与去重 → 检查游戏效果及归属 → event/ack → end_game，结束时核查未回执队列。快速模式由 LIVE Studio 提供 --ws-port、--auth-token、--play-id、--language，另有可选 --session-id；它与标准服务模式的启动方式不同。

## 测试证据与尚未完成项

- Evidence/TikTokRecovery-20261123：恢复版接入和官方模拟；official-mock/history-summary.json 保存官方工具记录。20 项接收回执不等于 20 项实际效果全部验收。
- Evidence/StandardUserSetup：标准模式点赞与 MORE 批处理；courier-batch-full.log 为历史送草工测试日志。
- Evidence/GiftSessionPressure、Evidence/RealBurst：连击与队列相关测试。
- Evidence/WheelConditions：轮盘设置、Esc 保存及包体；录像可能早于最终送草工入场修改。
- 历史官方模拟中 HayCourier 实送 120 根；满草堆 Airdrop 曾实际新增为 0，不能只看 ACK。
- 同类 count=1、多次、50；不同送礼者；混合礼物；重复事件；余数；重置；断线重试；结束排队；镜头恢复；奖励归属都应逐项验。
- 真实 LIVE、真实头像、手机观众画面、LS 同开性能和所有最终包礼物效果仍需针对候选包完成实测。本文未重新运行游戏或开展真实直播测试。

## 飞书与平台参考链接

以下链接来自本地项目保存的文档与证据，未重新在线读取；权限、版本及内容可能变化。

- [Needle 礼物需求表](https://ecnknepzjhqb.feishu.cn/docx/YeLBdPSPfouJiuxLQytcveM6nSd)：目录源码注明曾核对 revision 392。
- [TT 互动游戏接入指南](https://bytedance.sg.larkoffice.com/docx/QoLfdO7dnocfVBxSHu8lYKKygge)
- [本地联调与自测章节](https://bytedance.sg.larkoffice.com/docx/QoLfdO7dnocfVBxSHu8lYKKygge#doxlg5Sf0kWRGPjIzdz7YL2cxpf)
- [其他接入参考（本地记录，标题待在线核实）](https://bytedance.larkoffice.com/docx/N7Pqd9y33ohoAUxguQBmXszWyKc)
- [其他项目参考（本地记录，标题待在线核实）](https://bytedance.my.larkoffice.com/docx/Fo2Bd03GcobnMyxUTspmZHgEy7g)
- [指南关联文档 SHk（标题待核实）](https://bytedance.sg.larkoffice.com/docx/SHkOdbvEKozidAxkASglxljkgxg)
- [指南关联文档 ZS51（标题待核实）](https://bytedance.sg.larkoffice.com/docx/ZS51dnIhjoOrqWxISxjlC3eYgTf)
- [TikTok for Gaming](https://cp-game.tiktok.com)

## 原接入 README 归档

以下保留旧说明供追溯，具体实现与限制优先参考当前源码。路径均相对 Needle 工作区，不是本仓库内可执行依赖。
# Needle Haystack · TikTok LIVE 标准接入

Game ID 为 7709460843868113685。本包基于独立 Unity 工程 needle-haystack-simulator-main，联调场景为 HaystackPlayground。

## 启动

在运行 Webhook 服务的 Windows 主机上，通过 ttgame 的交互式提示配置该游戏的 Secret。

```powershell
ttgame config set --game-id 7709460843868113685 --app-key <AppKey>
```

App Key 用于 ttgame 游戏管理，服务端 API 和 Webhook 的 HMAC 使用 App Secret。服务也支持从进程环境变量 TIKTOK_APP_SECRET 读取 Secret。生产环境应通过服务主机的密钥配置注入该值。

Webhook 默认监听 http://127.0.0.1:3939/webhook。正式联调时，将注册到 TikTok 的 HTTPS Webhook 转发至此地址，保留原始请求体及签名标头。入口由合作方配置。服务与 Windows 游戏进程当前部署在同一台主机。

```powershell
node .\Tools\TikTok\standard-service.mjs --play-id <主播play_id> --language en
```

服务自动启动 Builds/TikTok/NeedleHaystack.exe。可通过 --game 指定别的同版本可执行文件。服务需要 Node.js 22 或更新版本。普通单机试玩可直接打开 EXE。

## 指令映射

- gift_add_hay 和 gift_remove_hay 每次分别请求增加或移除 100 根草，按 count 倍增。界面显示实际变化，草堆达到容量或没有可移除对象时回传实际结果。移草保留针。
- 其余指令复用现有礼物效果。可在平台配置 gift_tornado、gift_hot_potato、gift_airstrike、gift_yeet、gift_banana_peel、gift_pill_trip、gift_send_home、gift_jail、gift_release_from_jail、gift_upside_down、gift_black_hole、gift_sky_laser、gift_drill、gift_white_hole、gift_hay_rain、gift_cave_in、gift_airdrop、gift_helpers、gift_remove_worker 和 gift_reset_game_now。
- 每条指令支持 1–20 次触发。对于持续效果，回执表示游戏已触发该效果。昵称和来自允许的 TikTok HTTPS CDN 的头像在短时提示中展示。头像下载失败时仍显示昵称及效果。

## 本地验收

从项目根目录执行 node .\Tools\TikTok\smoke.mjs。该测试用签名模拟服务和实际 Windows 游戏验证会话、回执、增减草和重复投递。正式直播间需要真实 play_id、启用标准投递的游戏配置，以及已登记且可达的 HTTPS Webhook。

## 恢复版联调

从 Needle 工作区根目录启动恢复版独立联调副本。

```powershell
node .\needle-haystack-simulator-main\Tools\TikTok\standard-service.mjs --recovered --game .\OriginalRecovery\Builds\TikTokRecoveryPreview\NeedleInAHaystack.exe --play-id <主播play_id> --language en
```

恢复版覆盖现行飞书表的 20 条指令。原有九条之外，已补接 HaystackDrop、RapidSweep、HayCourier、BeeSwarm、HayBlower、HayVacuum、HarvestFlamethrower、StreamerClones、HayEngraving、MeteorLasso 和 StrawAscension。回执表示活动农场的礼物队列已接受指令。昵称、头像和草量反馈使用恢复版现有实现。独立工程中的 gift_add_hay、gift_remove_hay 不属于这张礼物表。

本机模拟测试已验证恢复版的会话鉴权、心跳、结束及 原九条指令进入活动农场并实际启动，新增十一条指令全部获得农场接收回执。回执及场景测试证据见下文。满草堆场景的 Airdrop 实测落草为 0。完整打包脚本在音频替换阶段发现 resources.assets 的哈希不符合旧音频补丁记录，联调副本保留 LiveArtCleanupPreview 的现行资源。证据见根目录 Evidence/TikTokRecovery-20261123。



## 当前恢复版路由及数量约束摘录
`	ext
        complete(panel.ReceiveAudience(play, d.interaction_id, d.instruction, d.count, d.comment_text,
    if(!panel||!pile||!pile.IsServer||pile.IsVictory||d.count<1||
       !Routes.TryGetValue(d.instruction??"",out var route)){complete(false);continue;}
            ["id"]=d.trigger_encrypted_id,
            ["name"]=d.trigger_nick_name,
            ["avatar_url"]=AllowedAvatar(d.trigger_avatar_url)
            ["event_id"]=d.interaction_id,
            ["count"]=d.count,
            ["sender"]=sender
        bool accepted=panel.QueueCopies(route,payload.ToString(Newtonsoft.Json.Formatting.None),d.count);
  static readonly Dictionary<string,string> Routes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
      ["StrawSahur"]="StrawSahur",
      ["RapidSweep"]="RapidSweep",
      ["HayCourier"]="HayCourier",
      ["BeeSwarm"]="BeeSwarm",
      ["HayBlower"]="HayBlower",
      ["HayVacuum"]="HayVacuum",
      ["HarvestFlamethrower"]="HarvestFlamethrower",
      ["StreamerClones"]="StreamerClones",
      ["HayEngraving"]="HayEngraving",
      ["MeteorLasso"]="MeteorLasso",
      ["StrawAscension"]="StrawAscension",
      ["HotPotato"]="HotPotato", ["gift_hot_potato"]="HotPotato",
      ["Yeet"]="Yeet", ["gift_yeet"]="Yeet",
      ["HayRover"]="HayRover", ["gift_hay_rover"]="HayRover",
      ["Jail"]="Jail", ["gift_jail"]="Jail",
      ["Airdrop"]="Airdrop", ["gift_airdrop"]="Airdrop",
      ["TralaleroTralala"]="TralaleroTralala",
      ["HayRain"]="HayRain", ["gift_hay_rain"]="HayRain",
      ["Tornado"]="Tornado", ["gift_tornado"]="Tornado",
      ["Airstrike"]="Airstrike", ["gift_airstrike"]="Airstrike"
      foreach (var key in new List<string>(Routes.Values))
          if (name != null) Routes[name] = key;
  const maxCount = 2147483647;
  if(closing||!ready||(isComment && typeof comment !== 'string')||(!legacyMock&&event.game_session_id!==platformSession)||!Number.isInteger(d.count)||d.count<1||d.count>maxCount||typeof d.instruction!=='string'||d.instruction.length>128||Math.abs(Date.now()/1000-Number(event.ts_unix))>30){complete(id,false);return json(res,200,{accepted:true});}
```

## Toy Dash 礼物接入（2026-11-29）

`ToyDash_Playtest` 进入回合后按 F8 或 T 打开礼物面板。点击格子或按 1–0 测前十格，Shift+1–0 测后十格，按住 Ctrl 每次送 10 份。面板显示本场景累计派发数量。20 个格子共用接收队列，按到达顺序逐份派发，当前游戏效果留空。

平台指令为 Gift01 至 Gift20，也可沿用 Needle 的 20 个礼物指令。标准模式运行 `node Tools/TikTok/standard-service.mjs --game-id <Toy Dash 游戏 ID> --play-id <主播 ID> --game "<新版 Toy Dash Windows 程序路径>"`。凭据使用对应游戏的 ttgame 配置或 TIKTOK_APP_SECRET。HUNTER or PREY 快速模式使用 LIVE Studio 的启动参数，游戏 ID 依次取 --game-id、TOY_DASH_GAME_ID、包内默认值 7715411641969494804。--play-id 独立用于会话校验。构建后运行 node Tools/TikTok/hunter-auth-smoke.mjs "<游戏 exe 路径>" 检查本地 AUTH。若 ttgame 直连失败且本机 HTTP 代理监听 127.0.0.1:7897，可运行 Tools/TikTok/hunter-console.cmd 启动控制台（Node 26，优先使用已有 HTTPS_PROXY）。回执表示已接收入队，同一会话重复的 interaction_id 返回已有结果。

本次验证通过游戏脚本编译，全部 20 格各测试单份和 50 份，按顺序派发共 1,020 份。尚未验证真实直播或游戏内面板操作。
