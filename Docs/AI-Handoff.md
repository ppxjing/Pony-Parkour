# Toy Dash · AI 交接（2026-12-11）

## 2026-12-24 火山双重震屏与自由视角

更新前一条镜头规则。每次喷发有 0.28 秒上冲及横震，牧羊女被击飞后实际落地有 0.20 秒下压回弹，包括空手和礼物结束后的落地。震屏仅叠加在镜头局部平面的显示位置上，不写入旋转、俯仰、跟随点或跟随距离。无持续震屏，无强制转向。未修改玩家文案。

Unity 6000.3.23f1 隔离工程编译和森林 Play Mode 模拟输入测试通过。测试观察至礼物结束，共记录 10 次喷发、9 次落地，结束前最后一波仍在空中。模拟鼠标水平转动 33.6° 后回转偏差 0°，俯仰从 14° 到 6.8° 再回到 14°。已检查实景截图，未做真机、真实直播、完整物理通关或打包。GameGiftScreens.Run -volcanoOnly 完成 609 项检查，0 布局警告。已查看竖屏提示和喷发截图。编辑器仍有 Rider 目录及 Search 索引异常。证据见 Logs/LavaShake。

## 2026-12-24 火山保留玩家镜头

本条替代此前火山镜头规则。移除火山强制俯视、击飞跟随偏移和喷发、落地震屏。保留普通跟随、羊球大小适配、玩家转向、碰撞避障和其他礼物的镜头。保留角色与羊球击飞、着火、掉羊和落地尘土。无玩家文案更改。

Unity 6000.3.23f1 隔离工程编译和 GameGiftScreens.Run -volcanoOnly 通过。29 种语言、7 组分辨率共 609 项检查，0 布局警告。已查看喷发和竖屏礼物截图。未做完整物理通关、真机、真实直播或导出包。隔离工程通过模拟鼠标在 Input System 更新后注入位移，森林场景 299 帧，水平转动 33.6° 后回转，最终偏差 0°，俯仰 14° → 6.8° → 14°。实际输入验证见 direct.log，之前批处理输入绑定失败日志仅用于排查。编辑器启动仍有 Rider 目录与 Search 索引异常。证据见 Logs/FreeOrbit。

## 2026-12-24 火山击飞、掉羊与余火

更新下方直上直下的表现。火山命中后通过角色碰撞移动横向抛飞，保留方向控制，平地约 0.71 秒落地。牧羊女失衡侧倾，整球围绕冲击轴先快后慢滚动。实际扣羊时从球面羊模型的位置分批抛出，最多展示 20 只，原十波分摊和保护规则不变。Scorch 由场景维护，球面材质受热，叠加扰动火焰、烟和火星，脱离岩浆后火焰约 2.6 秒、烟火约 3.1 秒消退。礼物结束不再扣羊，重新开局清空。无玩家文案变更。

Unity 6000.3.23f1 隔离工程编译与森林场景 Play Mode 模拟送礼通过，101 种扣羊总数回归通过。首波从静止横移约 3.5 米，脚底上升约 5.3 米，抛出的羊模型从 8 增至 20。第 240 帧世界结束时仍有火，294 帧仍有烟火，300 帧已清空，期间 148 只羊保持不变。查看了起飞、空中掉羊、余火和消退截图。GameGiftScreens.Run -volcanoOnly 通过，29 种语言、7 组分辨率共 609 项检查，0 布局警告。已检查竖屏提示和喷发截图。录像 14 秒，证据见 Logs/Scorch。编辑器启动仍有 Rider 目录与 Search 索引异常。未做完整物理通关、真机性能、真实直播或打包。

## 2026-12-24 火山即时预警与移动预判

取消火山开场倒计时和送礼条秒数，保留送礼信息与躲避提示。火山世界开始即锁定地面预警，0.35 秒后首次喷发，之后每秒一波，10 秒共 10 波。按水平速度与剩余预警时间预计位移，取 92% 作为前置距离，受当前跑速限制，前方无地面则退回脚下。圈出现后位置与半径固定。旧喷口保留，扣羊仍按每次 250–350 分摊。

Unity 6000.3.23f1 隔离副本编译、GameGiftScreens.Run -volcanoOnly、森林场景模拟送礼 Play Mode 通过。预警、首波时间、锁定圆心与半径、移出后免扣、旧喷口和 10 波均已检查。29 种语言 × 7 组分辨率共 609 项布局检查，0 警告。录像以 400 只羊开始，直跑、反向、再转向前跑，这条路线十波全中。躲避回归采用预警锁定后移出范围的模拟位置。未做完整物理通关、真机、真实直播或打包。GameLanguageScreens.Run 通过，29 种语言无缺字。已查看中文竖屏、阿拉伯语预警、希伯来语 HUD 和实景录像帧。编辑器仍记录 Rider 目录和 Search 索引异常。证据见 Logs/VentAim。

## 2026-12-24 火山落地冲击、着火与扣羊

本条替代下方固定扣 299 只的规则。火山世界每次启动随机抽取 250–350（含两端），十波共用，每波按 ToyGiftQueue.Share 分摊。未命中、保护或羊数不足不追扣。礼物价格仍为 299。牧羊女与羊球分别检测接触、附着火焰和火星。火焰离开岩浆后短暂保留再熄灭，羊数为零仍显示牧羊女身上的火。

ThirdPersonMotor 在火山顶飞后的首次落地碰撞记录帧号，SheepArena 在羊球更新后按实际落点触发 0.24 秒镜头震动与 0.55 秒尘土碎石。着地反馈独立于喷口寿命。未改玩家文案。Unity 6000.3.23f1 隔离工程 GameGiftScreens.Run -volcanoOnly 通过，29 种语言、7 组分辨率共 812 项检查，0 布局警告。已查看竖屏倒计时与喷发截图。

最终编译、101 个扣羊总数分摊回归和森林 Play Mode 冒烟通过。模拟送礼，4.24 秒切换为 64 只以覆盖小球及空手。8 次落地均触发扬尘，最后一次第 238 帧触发，242 帧仍在，262 帧已消退。已查看大球燃烧、空手和落地截图。11 秒录像和日志见 Logs/Impact。编辑器启动仍有 Rider 目录和 Search 索引异常。未做完整物理通关、真机性能、真实直播或打包。

## 2026-12-24 火山顶飞与熔岩内部

本条更新下方的运动规则。火山世界每波锁定半径为 0.85 米加 1.04 倍可见羊球半径，无羊时保留 0.85 米。旧喷口沿用锁定的大小。LavaJets 在喷柱内部加入翻涌熔岩面、中心柱和六股上升支流。命中后 ThirdPersonMotor 驱动牧羊女与整球一起离地，平地约 0.6 秒落回，保留角色碰撞和横向操作。零羊与最后一只羊被扣除时仍能顶飞，保护和泡泡飞行状态不触发顶飞。原有十波扣羊上限与世界互斥不变。

Unity 6000.3.23f1 隔离工程 GameGiftScreens.Run -volcanoOnly 通过，29 种语言、7 组分辨率合计 812 项检查，0 布局警告。检查了喷发和竖屏倒计时截图。此后仅调整了小球和空手时的镜头跟随。未改玩家文案。

最终编译和森林场景 Play Mode 冒烟通过。模拟送礼，初始 400 只，约 4.24 秒人为切到 64 只以覆盖小球和空手。脚底首波升高 4.294 米，空手升高 2.648 米，落回原地面。已查看三种状态截图。录像前 9 秒、测试日志、位置数据及证据清单在 Logs/Loft。编辑器仍有 Rider 和 Search 启动异常。未做完整物理通关、真机、真实直播、导出包或性能测试。

## 2026-12-24 火山持续喷发与羊球燃烧

每次火山世界保留已喷发位置，移动后旧柱继续喷，重复位置复用。每 0.7 秒统一检查牧羊女和羊球是否触及任一喷口，最多扣一份，十波上限仍为 299 只。羊球接触时起火，脱离后 0.36 秒熄灭。实际损失复用负数飘字，最多 14 个羊模型从球面抛飞，牧羊女保持原运动。未改玩家文案。

Unity 6000.3.23f1 隔离工程编译通过。森林 Play Mode 模拟送礼并往返穿过喷口，首波羊数 400 → 371，第二波 341，结束 102（实景计数含场内其他变化）。录像 Logs/LavaBurn/Burn.mp4 为前 8 秒，日志 final.log 覆盖完整世界。GameGiftScreens.Run -volcanoOnly 通过旧位置命中、躲避、边界和十波限额回归。29 种语言、7 组分辨率共 812 项检查，0 布局警告，已查看实景、喷发与倒计时截图。编辑器启动仍有 Rider 目录与 Search 索引异常。未做完整物理通关、真机、真实直播、导出包或性能测试。

## 2026-12-24 火山世界整圈喷发

Bell 保持 RocketSupport，海洋世界仍为 RobotVacuum。两个世界互斥，另一方等待当前世界结束后完整执行。已移除交界着色、重叠时段扣除和抵消提示。牧羊女不下坠，镜头不俯冲。

SheepArena.Quake.cs 锁定每波预警的圆心和半径，主喷口沿同一圆周取 96 个采样点贴地。LavaJets.shader 在 0.29 秒内将岩浆向上推至约 24 米或更高，前侧按视线淡化。远处的喷口只作环境效果。仍然是 3 秒倒计时，10 秒内 10 波，最多扣 299 只羊。

Unity 6000.3.23f1 隔离副本运行 GameLanguageScreens.Run 和 GameGiftScreens.Run -volcanoOnly。29 种语言无缺字，7 组分辨率共 812 项检查，0 布局警告。预警半径、躲避、10 波结算和无下坠通过。森林 Play Mode 验证火山、海洋、火山依次执行，无重叠，海洋本次完整加 350 只。编辑器启动有 Rider 目录与 Search 索引异常，测试成功退出。测试证据见 Logs/Eruption。未做其他主题逐张验收、真机、真实直播或打包。

## 2026-12-24 地震礼物（已由火山世界替代）

Bell 仍用 RocketSupport，旧 Airstrike 指令归属不变。槽位 13 在 SheepArena.Quake.cs 中执行 10 波地震。每波锁定脚下震区，预警 0.74 秒后按范围、保护和受击状态结算，10 波全中扣 299。深渊使用地表投影和视差岩壁，牧羊女模型下沉再恢复，不改地图碰撞或导航。镜头俯冲 0.39 秒，间隔超过 2.6 秒才再次触发。地震音效取现有 Thunder 与 Stomp。

Unity 6000.3.23f1 在 Logs/CreatorTreesQA 隔离产品中移除 AI Assistant，调整副本旧探针。29 种语言无缺字。GameGiftScreens 全量 10565 项零布局警告，碎岩与提示位置调整后另测地震 7 组分辨率 × 29 种语言。森林 Play Mode 模拟送礼，检查两次连续命中、移动躲避和镜头恢复。证据见 Logs/Quake。编辑器日志另有 Rider 插件目录及 Unity Search 索引异常。未执行其他主题全流程、真机、真实直播或打包。

## 2026-12-23 选图与五套主题

HunterRoundSettings 设置后打开选图，SheepHud.NextRound 保留 pendingReplay 进入同一场景时直接打开选图。返回或 Esc 可改设置。六张卡片直接启动 ToyDash_Playtest，随机避开上一张。原森林为默认地图。五个 Resources/Maps 主题预制体保存材质、装饰和动物引用，复用岛屿的出生点、碰撞、NavMesh 和玩法。南极替换常规场上动物和收集球，使用程序摆动。主角为牧羊女。计分、直播协议、专属礼物及冠名狼沿用原设定。大型装饰和原碰撞体轮廓有差异。

新增美术来自 Tools/BakeMapArt.py。在项目根目录用 Blender 4.1.1 后台运行该脚本可重建卡片和 Logs/MapBake，再用 Unity 的 MapBake.Run 更新原生资源。运行游戏不需要 Blender。Unity 6000.3.23f1 在独立产品名 MapSandbox23 的副本中临时移除 AI Assistant。GameLanguageScreens.Run 通过 29 种语言。MapRoundCheck.Run 通过设置、选图、南极昼夜、提前结束、下一局和随机，使用按钮回调和实际场景，没有完整物理通关、直播、真机或打包。GameGiftScreens.Run 仍在既有炸弹雨尺寸断言处中断。报告和截图见 Logs/MapQA。


## 2026-12-23 迪斯科天空与舞池

演出和返场用舞台时钟与鼓点驱动霓虹天空及森林 Terrain 全地形彩格。相机剔除前更新天空，退场还原原地形材质。Unity 6000.3.23f1 隔离工程临时移除缺依赖的 AI Assistant，编译、森林主秀、返场、结束首帧和再次触发通过。GameGiftScreens.Run 在炸弹雨尺寸断言中断，单跑礼物面板 7 组分辨率、29 种语言共 629 项通过，0 警告。未做完整试玩、真机、直播或导出。证据见 Logs/DiscoSky23。

## 2026-12-23 迪斯科羊球与镜头

移除主秀期间的大球隐藏条件。按预计发奖后的球径布置舞台，森林限制舞台占地并加大俯角，返场按当前球径恢复跟随距离。Unity 6000.3.23f1 隔离工程编译和森林实景抽查通过，直径 15 时球顶与台前沿略有重叠，返场首帧右侧可见树枝。GameGiftScreens 覆盖 7 组分辨率和 29 种语言，9496 项通过，0 显示警告。证据见 Logs/Disco1223。未做室内实景、完整试玩、真机、直播或导出验证。

## 2026-12-23 影分身岸墙

影分身起跳和镜头重置时避开岸墙，脚下无地面时重新定位，贴墙朝外也可到时召回。Unity 6000.3.23f1 隔离工程实景碰撞检查覆盖 2400 条起跳路径，均未穿岸墙。场外恢复和移动检查通过。GameGiftScreens 9496 项通过，0 显示警告。证据见 Logs/CloneWall1223。未做完整试玩、真机、直播或导出验证。

## 2026-12-21 Windows 启动和公羊雕像

Windows 非批处理启动覆盖外部传入的 540×960 窗口参数。Regent 与 RegentPlinth 导入时绑定 RamMonumentGold，保留 RamGold 读取的顶点颜色和表面类型。按要求仅改工程，未重打包。下次出包需带原窗口参数核对全屏，并查看雕像和底座颜色。

## 2026-12-21 零羊随机减羊与扫帚

随机减羊按骰子结果播放全部离场动画，只有结算时预留的羊参与扣减。两把扫帚在 3.15 秒内外扫三次，仅首次接触扣羊。Unity 6000.3.23f1 隔离副本 GameGiftScreens.Run 通过 9465 项，0 显示警告。零羊、中途归零及扫帚 3.14 秒截图与报告见 Logs/BroomDice1221。未做真机、直播或导出验证。

## 2026-12-21 炸弹雨跳跃与时长

替代 12 月 20 日离地重置预警的规则。开演后 10 秒内落下 10 波，间隔 0.95 秒，预警 0.74 秒，最后一波在第 9.29 秒引爆。每波锁定一次地面，空中移动不改落点。沿用原命中范围和扣羊规则。

Unity 6000.3.23f1 隔离副本通过持续滞空模拟和 GameGiftScreens.Run，7 种分辨率 × 29 种语言共 9182 项，0 显示警告。测试同步补上造物主开演时的回执推进。证据见 Logs/BombRain1221。未做完整场景物理试玩、真机、直播或导出验证。

## 2026-12-21 礼物调度与面板专项回归

已按更新后的双吹风机、巨人昼夜切换与可配置羊数目标合并。只有候播票能预约，交接会等已开始的场地和计分收尾，结算反击只改变未开始的次序。普通礼物窗口 8 秒，价格组等候 30 秒提升优先级，普通预约 45 秒后短暂释放再重选。详见 Docs/GiftScheduling.md。

Unity 6000.3.23f1 隔离场景通过 RunPanelDrain、RunGiftBurstSuite、GameGiftScreens.Run -giftPanelOnly 和本地模拟签名联调。面板 20 种各 1 份均兑现，共 9729 币。满队 12 份火车共 120 次撞击，娃娃机、大脚、送羊员和吹风机各 1 份。倒计时反击恢复、满场香蕉皮换局通过。六档共接收 14650 份，五分钟混送 3000 份时 825 份生效、2175 份尚待生效，未在 Unity 逐份播完所有压力积压。高负载两档低于 10 FPS，批处理与多个隔离编辑器共用资源。面板显示专项 629 项、0 警告。Rider 路径、搜索索引及视频时间戳提示未阻断验收。未测真机、真实直播、完整人工对局与导出包。待播队列不跨进程。报告及证据位于 E:/Codex/MigratedData/DocumentsCodex/2026-12-21/xian/outputs。

## 2026-12-21 巨人舞台与昼夜

67 圆台按鞋底高度和模型倍率定位，彩砖走道加宽，镜头和牧羊女站位同步调整。唤醒巨人开演进入白天，大脚出队开演进入黑夜，各重置 300 秒，取消切换预警。Unity 6000.3.23f1 隔离副本编译通过，GiantPhaseCheck 验证夜间预警中唤醒、提前结束演出保留白天、大脚进入黑夜。GameGiftScreens.Run 7 种分辨率 × 29 种语言共 8316 项，0 警告。实拍与记录见 E:/Codex/MigratedData/DocumentsCodex/2026-12-21/1/outputs 和 work/phase.txt、work/checks.txt。编辑器搜索索引和 Rider 插件路径异常未影响验收。未测完整对局、真实直播、真机与导出包。

## 2026-12-21 评论砸帽

羊球同步版见 Logs/FlockFlat-20261221/ADD.mp4 和 preview.png。砸帽后羊球贴地向远离牧羊女的方向摊开，和角色共用压扁回弹曲线。Unity 6000.3.23f1 隔离工程编译、CommentDropCheck 及昼夜场景检查通过。白天三次命中时球宽 1.9 倍、高 0.16 倍，回弹高 1.65 倍，羊数 10 和判定半径 0.313 保持不变。夜间 496 只羊的球压扁时仍能看见牧羊女。已验证暂停、恢复和结束清场。未改文案、礼物或直播提示。编辑器搜索索引异常未阻断测试。未测完整对局、真机、真实直播和导出包。

牧羊女压扁回弹版见 Logs/AddFlat-20261221/ADD.mp4 和 preview.png。Unity 6000.3.23f1 隔离工程编译和 CommentDropCheck 通过，已查看前景羊遮挡和夜间狼群。三次命中测得模型宽 2.85 倍、高 0.16 倍，回弹高 1.65 倍，碰撞体高度均为 0.823。暂停、恢复、压扁中结束对局与空投数量通过。角色模型绕脚底缩放，遮挡淡化中心下移。未改玩家文案。启动时编辑器搜索索引异常未阻断测试。未测完整对局、真机、真实直播和导出包。

粗描边版见 Logs/AddOutline-20261221/ADD.mp4 和 small.png。BonkOutline.shader 按剪影向外画金黄粗边和深色外沿，宽度约为画面短边的 2%。Unity 6000.3.23f1 隔离工程编译和 CommentDropCheck 通过，已查看昼夜 720p 实拍及 432 像素宽缩小图。测试中顶部榜首牌与计时提示有重叠，未改相关界面。编辑器搜索索引异常未阻断测试。未测完整对局、真机、直播压缩或导出包。

上一版见 Logs/AddFocus-20261221/ADD.mp4。砸帽动物按原演出尺寸放大至 1.8 倍，加金边、四道拖尾、大星星与轻震。中心遮挡处保留约 25% 像素，近看有细网点。Unity 6000.3.23f1 隔离工程编译和 CommentDropCheck 场景测试通过。已查看白天临时前景羊遮挡、下落、命中和夜间狼群画面，三次命中均约 0.30 秒，落地恢复材质，数量和清场正常。授权超时后重试成功，编辑器搜索索引异常未阻断测试。未改界面、礼物与玩家文案。未测完整对局、真机、直播压缩或导出包。以下显示检查对应此前移除连刷进度的版本。

一条 `add` 就能触发完整砸帽。白天羊、夜间狼从天而降，牧羊女头顶冒星星，动物翻滚弹开。已移除连刷升级和左下角五星进度。密集评论合并砸帽动作，每条空投照常结算。香蕉皮仍是独立礼物。编辑器对局按 F6 试刷，详见 Docs/GiftScheduling.md。未改玩家文案。

Unity 6000.3.23f1 隔离工程编译通过。ToyDash_Playtest 场景的 CommentDropCheck 通过，白天三次命中均约 0.30 秒，压扁时纵横缩放比均为 0.613。白天增加 5 只野羊，夜间狼容量增加 11。暂停、恢复、方向口令和清场均通过。GameGiftScreens 覆盖 29 种语言和 7 种分辨率，7728 项检查零显示警告。已查看中文横竖屏、阿拉伯语横屏及昼夜场景。

证据在 Logs/AddSingle-20261221，ADD.mp4 为无声相机录制，夜间用调试入口切换。测试贴图最大 1024，Play Mode 启动时 UnityEditor.Search 索引异常，未阻断测试。未覆盖同期其他改动、完整对局、真机、真实直播或导出包。

## 2026-12-20 云杉局部透视

树木近景与远景保留原材质，通过 Sightline.cginc 复用局部透视。Unity 6000.3.23f1 隔离工程用云杉预制体和模拟角色碰撞体检查了遮挡、恢复与远景。主场景跑动和羊群遮挡未实测。见 Logs/GroveProbe/manifest.json。

## 2026-12-19 泡泡羊

平台边缘修正后，悬空落点沿用脚下高度，镜头遮挡时前移泡泡。隔离工程横竖屏 8 组位置断言通过，GameGiftScreens 6753 项零警告，已看横屏送礼榜。见 Logs/LambEdge-manifest.json。未在原场景实机复现。

后续调整取消玩家泡泡、保护、飞行和十连海洋效果，每批独立计时四秒。Unity 编译通过，已核对横屏礼物榜，GameGiftScreens 在中文 EnterNight 倒计时文字为空时中止。见 Logs/LambOnly-manifest.json。未跑 SheepLab 实战回归。

BounceBubble 保留护盾与飞行，每批六次弹跳入球，每次增加该批礼物份数对应的羊。Unity 6000.3.23f1 隔离副本 GameGiftScreens 完成 4920 项检查，零警告，已看横竖屏礼物榜。时序模拟见 Logs/BubbleTiming.txt，证据见 Logs/BubbleBounce-manifest.json。尚未实测场景演出、实际加羊、完整对局、真机、直播或导出包。

## 2026-12-16 牧场音乐盒分数上限

单次开奖限 ±200、±300、±600 三轮相加，三连翻倍，绝对值最高 3600。目标无法满足时保留三连判定，从固定组合抽取。Unity 6000.3.23f1 隔离副本 GameGiftScreens 通过 5632 次开奖和 3076 项显示检查，零警告，已核对横竖屏三连截图。证据见 Logs/SlotCap-manifest.json。未测完整对局、真机、直播或导出包。

## 2026-12-16 大脚首踢镜头

礼物 19 首踢前保持牧羊女正面特写 0.5 秒，绕回跟随视角用时 0.5 秒，归位后 0.05 秒出脚，1.25 秒首次命中。两个机位都受阻时保留原视角。Unity 6000.3.23f1 隔离副本 OwnerFootPlayCheck 实测 20 次命中用时 15.77 秒，67 连击与 3000 RUN 积分通过。报告中的 hit 时间沿用动作时钟，比演出时间少 0.75 秒。GameGiftScreens 通过 3076 项，零显示警告。证据见 Logs/KickPortraitQA/return-manifest.json。未测真机、真实直播或导出包。

## 2026-12-16 牧场音乐盒送礼者

礼物 14 的送礼卡随各自机身显示，翻倍时移至横幅下方，侧栏不重复。Unity 6000.3.23f1 隔离副本 GameGiftScreens.Run 共 3274 项检查，0 条显示警告。中文横竖屏覆盖单台、翻倍及多台并排，截图与报告在 Logs/SlotSenderQA/Logs/GiftScreens。未做真实直播和真机验证。

## 2026-12-15 黑羊撞击反馈

牧羊女被撞扣羊时，从撞击闪光中心飞出一个黑羊头像，沿抓羊轨迹飞向顶部计数。普通黑羊和羊王均为每次一个，扣分规则不变。Unity Roslyn 编译通过，未做场景试玩。记录见 Logs/BlackSheepHit-20261215。

## 2026-12-15 倒计时、大脚和获胜结算

结算等在场礼物和计分收尾后再开始。4000 羊优先大脚、火车，0 羊优先唤醒主人、娃娃机。规则见 Docs/GiftScheduling.md。隔离场景通过最后 0.45 秒大脚逆转、0 羊等待 20 脚完成、唤醒主人越过同价积压和冷却的检查。日志见 Logs/CounterGift-20261215。火车和娃娃机只做了队列方向测试。

SheepHud.Settlement 读取原有 10 秒计时，0 羊红色、4000 羊金色。大脚每次命中弹出 3～15 个黑羊图标，每脚扣 50 羊的规则不变。Unity 6000.3.23f1 隔离场景通过两端倒计时和取消、20 脚、连续两次获胜视频、两种结算页和按钮回调检查。羊数由调试接口设置，送礼为模拟数据。未测设备和导出包。场景截图、音效和日志在 Logs/VictoryFoot-20261215。

下一位接手者只负责 UI。可以调整界面布局、字号、间距和控件样式。下列礼物均已修改，请保留当前实现。即使代码位于 SheepHud，也请保留礼物触发、排队、结算、数值、动画时序和专属资源。若 UI 需求涉及这些行为，请先与负责人确认。

## 相对上一次远端 main（341f8b0）的更新

| 礼物 | 本次交接要点 |
| --- | --- |
| 香蕉皮礼物 | 12 月 15 日更新。香蕉皮向下探测实际落点，无支撑时缩短距离，仍无落点则排队。已移除上方首字母、头像和双圈，保留地面预警圈、落地回弹和击中特效。新改动已编译，待场景复测。ShepherdAnimator 负责收腿前翻与落地动作。ThirdPersonMotor 使用弹簧鞋高度，腾空锁移动，落地减速 50% 持续 1 秒。Unity 场景已验收（Logs/BananaQA）：模拟前进时空中水平位移为零，落地后速度 2.5，1 秒后恢复 5。待机高光改为 7 个表面闪点和扫光，默认镜头连续帧见 Logs/PeelGloss/sequence.png。 |
| 点赞盲盒 | 新增独立的盲盒演出脚本，包含弹簧鞋、磁铁吸羊和范围显示。 |
| 星星加速 | 牧羊女头顶旋转 0.5 秒，落下 0.45 秒后触发星光爆发、渐变变身和彩虹双飘带，3 倍移速持续 1 秒。Unity 分段预览与材质恢复检查通过，尚未完整试玩直播礼物触发流程。 |
| 冠名大羊 | 更新生成位置选择、观众头像加载及名牌显示。 |
| 弹飞泡泡 | 12 月 16 日更新。面板提供单送和 10 连，直播大额按每批最多 10 份排队。保护期间牧羊女的泡泡持续显示，碰羊播放破裂特效，不消耗连击数。单送保护和飞行 4 秒，撞击弹飞 4 米内的羊。10 连海洋世界、飞行和保护同步持续 10 秒，期间反作用力为原来的 45%，水波用 0.55 秒扩至 10 米。两档均排除友方跟随羊。 |
| 电吹风 | 双吹风机将羊球向镜头前方吹散，不接管视角。起风时按 `ToyGiftQueue.DryerLoss` 一次扣除，当前最多 30 只，其余羊滚回重组。 |
| 枕头遮挡 | 更新多个枕头的出现位置和计时，并调整落下预览。 |
| 黑化骰子、净化骰子 | 更新多骰投掷轨迹、落地时序、预览着色和分数贴图。 |
| 影分身 | 更新分身移动路线及奔跑、腾空动画。 |
| 火箭炮支援 | 更新范围判定和羊被击飞的演出。 |
| 玩具老虎机 | 新增机柜模型预览、拉杆动画、三轮依次停转及点数显示。 |

联动改动涉及玩家移动、礼物队列、观众效果和 SheepLab 调试入口。Standalone 编译符号中移除了 SENTIS_ANALYTICS_ENABLED。本次交接按源码差异整理，未做 Unity 实机回归。

扫地机器人（299）已接入礼物面板和 RobotVacuum 命令。WASD 移动，10 秒一局，暂定胜负各 ±1，超时平局。Unity 编辑器试玩截图见 outputs/vacuum/duel.png。
玩具火车过境现已放大至原尺寸的 2.4 倍，三路红线和方向箭头先于车体出现。编辑器菜单 Tools/Toy Dash/Preview Train Crossing 可从礼物入口预览。当前运行时代码通过 Roslyn 编译检查，待核对 Unity 画面。
快递盒捕捉（500）接入礼物面板及 ParcelTrap。每份 3 箱、每箱最多 2 羊、落地后 8 秒，最多并行两组。Unity 试玩场景截图 outputs/parcel/gameplay.png 使用预览近景镜头；拆箱计分及十连仍待手动验收。
主人的大脚（1000 coins，Owner Foot）：礼物面板单击或 Ctrl 连发。预警锁定牧羊女当前脚下，0.85 秒后红鞋落下，命中扣 1 分，收脚后强制狂暴。连送间隔至少 0.5 秒。Unity Roslyn 运行时程序集编译通过，画面、音效与实机试玩待验。
快递盒每组最多 10 箱，绕牧羊女分散落下，每箱随机水平朝向，捕捉范围同步旋转。Unity 俯视截图 outputs/parcel/random-facing.png，拆箱操作待复测。
Unity Play Mode 验收通过，静止命中 -1、D 键躲避保留 0 分、落点锁定及十连完整结算。截图与日志位于 outputs/owner-foot。红鞋朝向已转为侧面，声音听感未复核。
2026-12-12 娃娃机 ClawMachine（Gift25）接入 ToyDash_Playtest。E 登台或返回，WASD 瞄准，空格抓取。每份一次，普通羊命中 +1。Unity 6000.3.23f1 模拟输入记录见 outputs/claw/final.txt。
俯视操作台位于屏幕底部，最新验证见 outputs/claw/check.txt 和 bottom.png。

### 2026-12-12 暗影分身视觉样板
Shadow Clones 沿用原判定、落点和 10 秒生命周期。MirrorBurst 管理分身材质、首组破镜与光轨，ToyDashColorGrade 在渲染期间短时收窄视角并叠加蓝光。Unity 6000.3.23f1 隔离副本在 Playtest 场景验证单份结束清理和双份六分身、一次镜头。尚未测试设备性能和打包。预览不包含独立角色起手动画。

### 2026-12-12 唤醒主人（3000 coins）
单次触发 WakeOwner 或唤醒主人。12 秒共舞，开场附近羊向舞台聚集，抓羊阶段可抓，追击阶段暂停羊群攻击。Unity 6000.3.23f1 的 ToyDash_Playtest 场景通过面板按钮触发、截图和舞台清除检查。Tools/Toy Dash/Preview Wake Owner 可复测。证据见 outputs/wake-owner。未验收直播平台绑定、打包、设备性能和完整操作回归。
2026-12-12 玩具火车过境已接入 MidnightExpress FBX、动态车轮连杆、夜色、铁路警示线和汽笛。outputs/train/train-0 至 train-5 为首轮 Unity 试玩截图，末帧仍见轨道。第二轮修改了蒸汽、信号灯与第三条路线，Unity 已编译，扫地机预览占用期间未完成二次实机验证。

### 扫地机器人三阶段试玩
RobotVacuum 进入约 1 秒后直接开打，10 秒上限，约 1 秒结算。ToyDash_Playtest 三连送用编辑器模拟方向输入，胜、负、平后回到 0 分并恢复移动。截图及记录见 outputs/vacuum/stages.jpg 和 check.txt。人工手感、直播头像及打包待验。
快递盒捕捉（500）单次演出更新。牧羊女举杖、飞翼羊徽传送门、分批弧线投递最多 10 箱，落地后各计时 8 秒。Tools/Toy Dash/Preview Parcel Trap 可复测。Unity 编辑器实拍见 outputs/parcel/parcel-flight-2.png，10.5 秒清场见 parcel-flight-5.png。未实测按 R 后计分、设备和打包。

### 扫地机器人固定场地
卧室西侧斜坡和纸箱之间，圆心 X=-1.3、Z=8.2，镜头朝西。ToyDash_Playtest 从两个位置、三个朝向触发，胜负平均恢复原位和朝向，证据在 outputs/vacuum/fixed。
2026-12-12 · 第 15 号老虎机使用独立相机、舞台灯光和屏幕居中的自适应布局。独立 Unity 工程关键帧见 outputs/slot-stage-20261212，完整比赛与 WebGL 待复核。
### 2026-12-12 · 结算界面
SheepHud.Results.cs 按 PSD 布局加载 Resources/RoundResults。沿用 OverallTopThree，头像为小羊占位。下一局返回模式选择，主菜单返回 HunterStartPage。Unity 6000.3.23f1 实际场景中模拟计分和贡献，提前结束空榜、通关前三名、按钮点击和场景跳转通过。证据见 Logs/clearResults.png、Logs/endedResults.png 和 Logs/ResultsQA.txt。未完整手玩或验证导出包。

### 扫地机器人难度和超时判定
提高橙车拦截与回防能力，双方击退系数一致。超时按车心到圈边余量，短者负，精确同距沿用最后领先方。地面虚线和 HUD 实时比较，超时定格 0.65 秒。Unity Playtest 持续向右直冲失败，另两局使用预置最后 0.48 秒的站位分别验证超时胜负，详见 outputs/vacuum/edge。
2026-12-12 · Gift14 黑甲巨炮采用 SheepArena.RocketArt 运行时网格，按牧羊女身高缩放。Unity 隔离副本 ToyDash_Playtest 模拟六次左键，已检查六格熄灭、末炮侧翼与到期清场。截图与校验见 outputs/rocket-armor。群体命中、人工试玩、设备及打包待验。
2026-12-12 玩具火车过境预警 0.45 秒、速度 20、间隔 1.05 秒，三路围住触发点，循环车厢和连续碰撞持续至第 10 秒。隔离 Unity Play Mode 在 9.66 秒记录 34 节追加车厢和 3 个挡路碰撞体，10.60 秒均归零。见 outputs/train/long-express。未手动测试强行穿越。

### 扫地机器人判负与击飞
越线标红定格 0.85 秒，超时对比车心到边线的距离并定格 1.55 秒，再跟拍败方翻滚和落地。Unity 试玩录屏 outputs/vacuum/knockout/duel.mp4 为无声测试，含直冲出圈和两个预设超时站位。

### 扫地机器人共用距离条
蓝橙按各自距边线的非负距离占总距离的比例共用一条，白线固定标示 50%。编辑器复测出圈及两个超时预设，见 outputs/vacuum/comparison。
2026-12-12 · 娃娃机升级。ClawCabinet 动态生成红金机身及机械臂。每份 15 秒 5 爪，第五爪最多抓 3 只。E 登台或离开，WASD 瞄准，空格下爪。Unity 6000.3.23f1 ToyDash_Playtest 模拟键盘、预置羊群，前四爪各 1 分、末爪 3 分、第二份超时回位。横屏相机图不含 HUD。见 outputs/claw/verified。未人工试玩、未打包。
主人的大脚（67）现为每批一次 10 秒追踩，共 6 脚。半透明红区投射到落脚面，每次预警锁定后停止追踪。Unity Play Mode 实测 9.98 秒，首脚 -1，第二脚躲避 0，第三脚重新定位，最后收脚狂暴。第四脚用测试脚本定位至倾斜滑板。证据 outputs/owner-67/ground-warning。
2026-12-12 火车逐列预警瞄准牧羊女脚下，每列每次接触扣 1 分并击退。轨道按房间边界延伸，车尾驶过后收回碰撞和红线。隔离 Unity 试玩首撞后第三列重新定位，6 秒预置车厢侧碰，9.66 秒 43 节，10.45 秒 17 节，11.25 秒清空。证据 outputs/train/exit-verified。交叉时车体有重叠。
2026-12-12 · 娃娃机改为鼠标移动瞄准、左键下爪、E 退出。操作机位向下 53°，活动羊群持续跑动避爪。ToyDash_Playtest 模拟面板点击和鼠标，落点、下爪、羊群移动与超时退出记录见 outputs/claw/shoulder.txt，横屏相机图 shoulder.png 不含 HUD。
2026-12-12 · 娃娃机范围磁吸。15 秒共 5 爪，前四爪半径 2.5 各限 5 只，第五爪半径 5 限 15 只。左键即时锁定，下降 0.25 秒，普通周期 0.9 秒。ToyDash_Playtest 两轮脚本直接调用瞄准和下爪，自然跑动选密集处及每次预置 22 只均抓获 5+5+5+5+15，非手动均值。outputs/claw/magnet.txt、magnet1.png、magnet5.png、magnet-manifest.json，截图不含 HUD。

### 2026-12-12 野羊漫步
抓羊阶段，警戒圈外的野羊随机慢走，距圈边 2～7 米且周围不拥挤时有 25% 概率尝试靠近挑衅。运行时代码编译及模拟导航检查通过，待在场景中观察。见 Logs/RoamEvidence.json。
2026-12-12 · 娃娃机瞄准改为漫画网点、双色断弧、头顶箭头和随爪计数牌。隔离 Unity Play Mode 脚本自动选密集羊群 5+5+5+5+12，见 outputs/claw/ink.txt。预置空地展示 center0.png 和 center4.png 不含 HUD。场景遮挡仍会截断地面图形。
2026-12-13 · Gift14 改为第一人称、鼠标准星和视角相对横移。Unity 独立副本预置六只羊，模拟左键一炮 +6，发光网兜、跟随与退回第三人称通过。模拟转向 21° 后 D 横移保持朝向。后台测试关闭系统光标锁定。截图见 outputs/rocket-fps。未人工试玩或打包。
快递盒改为 E 拆箱。靠近 3 单位内最近的有羊箱时显示金边 E 键，优先于娃娃机。Unity 测试预置受困羊和娃娃机次数，R 未开箱、E 开箱并清除提示，未进入娃娃机。证据 outputs/parcel/key-test.txt 及 key-prompt.png、key-open.png。
2026-12-13 · 娃娃机升级为漫画猫机身及抓头，ClawPop.shader 做描边及分层着色。第 5 次下爪前自动切橙金色，退出恢复常规色。独立 Unity 预置羊群测试 5+5+5+5+12。outputs/claw/cat0.png、cat4.png、cat5.png、cat.txt。相机截图不含 HUD。
2026-12-13 · 娃娃机猫脸重新制作。机身与抓头共用圆脸、立体尖耳、胡须和 KittenFace.shader，普通绿眼，黄金黄眼。独立 Unity 场景预置 8 只羊，五爪抓获 5+5+5+5+14，证据 outputs/claw/kitten0.png、kitten4.png、kitten5.png、kitten.txt，截图不含 HUD。
2026-12-13 · 机身和抓头恢复方脸机械猫并去除两颗白色虎牙。将虎牙生成行临时加回内存文本后 SHA-256 与 outputs/claw/cat-manifest.json 完全一致。移除 KittenFace.shader，Unity Roslyn 编译通过，本次未重拍。
2026-12-13 · 娃娃机按可操作时间满 10 秒后的首次下爪触发黄金爪，点击时冻结类型，含空爪，每礼物一次，提前用完 5 爪无黄金。随机三维挤压排列与晃动。独立 Unity 脚本测试第 3 爪 9.72 秒普通，跨 10 秒不变，第 4 爪 10.75 秒黄金（预置羊群抓 15），第 5 爪 13.25 秒普通。第二份 6.5 秒下完五爪均普通。outputs/claw/pile.txt、pile4.png、pile-manifest.json。

## 2026-12-13 牧羊女接触反馈

直接抓羊在接触点显示 0.36 秒金色星光，保留跟随羊的加分与爱心。实际被羊撞中时显示 0.26 秒红橙冲击线和 0.56 秒扣分，跟随牧羊女脚底坐标向上偏移。连续触发复用同一组 UI，暂停与重开时隐藏。未调整礼物、计分、免疫或击退。Unity 6000.3.23f1 Roslyn 编译与 SheepPolarityChecks 48 项通过，见 Logs/ContactFX。尚未在场景检查星光位置、连撞、羊王数字与暂停恢复，未做设备或打包验证。
2026-12-13 · 15 号老虎机出队时按模式切换差额抽取盘面，50% 目标反转，逐轮计分。独立验证见 outputs/slot-review-1213，未覆盖多人同时推进与锁定期。
2026-12-13 · 67 大脚每脚红区预警 1 秒，含下落的最后 0.2 秒。隔离 Unity 运行 6 次实测 0.987–1.002 秒，共 9.99 秒。第二脚用脚本移位，主工程同步期间有分身代码改动，大脚逻辑已比对一致。见 outputs/owner-67/one-second。
2026-12-13 · 67 大脚红区预警改为 0.5 秒，含 0.2 秒下落。隔离 Unity 实测六次 0.485–0.501 秒，整轮 9.99 秒，第二脚用脚本移位。见 outputs/owner-67/half-second。

### 12 月 13 日屏幕与镜头补充

直接抓羊时金色光圈外扩 0.32 秒，连续 0.18 秒内复用首次反馈。受击时来袭方向红橙亮边内收 0.42 秒，羊王更强。镜头附加角度逐帧清零，保留原 FOV。火箭、抓机和吸尘器期间跳过新增屏幕和镜头反馈。Roslyn 编译和 48 项逻辑检查通过。Grade 使用兼容定义独立编译至 ps_5_0 通过，原水下 pow 有 X3571 警告。左右权重和峰值按公式检查。证据见 Logs/ContactFX/screen-manifest.json。Unity 场景、实机与打包未验。
2026-12-13 · 15 号老虎机采用 Crown 透明面板与独立 3D 滚轮、黄铜拉杆组合，单台与三台同屏见 outputs/slot-crown。已验证独立 Unity 工程，比赛场景与 WebGL 待复核。
2026-12-13 · 娃娃机取消下爪次数限制和 HUD 次数显示，15 秒内可反复下爪，满 10 秒后的第一次下爪仍为黄金爪。归零后等当前爪完成再结算。修正抓走对话羊后访问已销毁导航组件的问题。Unity 副本脚本实测 14 爪，11 爪金，14.72 秒最后一爪抓 4 只计入 43 只，另一份不操作正常超时。见 outputs/claw/timed.txt、timed-final-manifest.json。
2026-12-13 · 黄金爪固定为本份礼物最后一爪。前 10 秒普通爪不限次，满 10 秒后的第一爪收回后立即结算，含空爪，不再恢复普通爪。不点击仍 15 秒超时。独立 Unity 脚本实测首份 10 普通 + 1 黄金，10.26 秒点击，2.15 秒后结算。第二份 10.15 秒模拟空爪，2.15 秒后结算 0。见 outputs/claw/gold-final.txt 和 gold-final-manifest.json。
2026-12-13 · 15 号礼物使用 GrandCarousel.obj 横向三圆窗机柜。Unity 运行时组装拉杆、滚轮与舞台，独立渲染预览及同屏验证见 outputs/slot-3d。比赛场景与 WebGL 尚未复核。
2026-12-13 快递盒现有规则验证，Unity 6000.3.23f1 隔离场景。每模式每位置 5 轮，出生点附近 Hunter 0/50 箱命中、Prey 12/50，密集区 Hunter 9/46、Prey 11/50。受控测试固定一只羊的落点并隔离其他羊，贴身 E 开箱 Hunter +1、Prey -1，距离 2.1 时开箱本身均 0 分。详见 outputs/parcel/audit。
2026-12-13 · 15 号老虎机的滚轮、动态补分与总分使用 Jackpot 字形图集、筹码底纹和扫光材质。独立 Unity 预览见 outputs/slot-type，尚未在 WebGL 复核。
2026-12-13 · 15 号老虎机增加圆窗裁切、拉杆冲击、停轮回弹和双层金币抛射，单机金光扩展，多机收窄。独立 Unity 预览见 outputs/slot-motion/JackpotMotion.mp4 和 ReelSlow.mp4。尚未验证完整游戏及 WebGL。
2026-12-13 · HunterStartPage 主菜单画布和生成脚本统一使用 Expand，验收脚本增加缩放配置检查。两个编辑器脚本单独编译通过，8 种尺寸的预制体边界计算通过，见 Logs/MenuFit。未验证实际渲染和点击。
2026-12-13 · Gift14 新增炮口闪焰、双螺旋尾迹、冲击环、烟团与分层音效。Unity 6000.3.23f1 隔离副本预置 6 只羊、模拟左键计分 0→6、横移与到期退出通过。outputs/rocket-power/RocketPower.mp4 为 40 fps 定步长实拍，按时点混入游戏音效。主工程另有并行大脚与接触反馈改动，详见清单。未人工试玩、未验负向及末炮、未打包。

2026-12-13 · 直接抓羊保留全屏金色波纹，新增细亮边、双环、羊毛与星光。被撞出现锯齿环、来袭侧闪电、飞散火星和方向性屏幕速度线，羊王加大。两者共用 18 个 UI 粒子和一张图集。计分、礼物和击退不变。Unity 6000.3.23f1 独立工程 GoldPreview 提取本次粒子方法和调色 shader，纯色背景渲染三组各 38 帧，见 outputs/contact-vfx，GIF 慢放约 0.42 倍。预览中调色套用在粒子合成后，实际 HUD 在调色后绘制。脚本编译及现有 48 项逻辑回归通过。未验证完整场景、镜头同步、真机及导出。证据 Logs/ContactFX/both-manifest.json。
2026-12-13 · 15 号老虎机滚轮数字与裁切改为每帧逐面通过 MaterialPropertyBlock 提交。独立 Unity 验证 +700、+3600、-1597，见 outputs/slot-digits/frame153.png，完整游戏待复验。
2026-12-13 · 67 大脚红区半径 1.35 × 1.9 米，按移动方向预判 0.2 秒，最多提前 1 米，预警出现后锁定。隔离 Unity 用模拟速度及定位验证，短轴 1.15 米扣 1 分，2.25 米躲开，6 脚共 9.99 秒。见 outputs/owner-67/challenge。
2026-12-13 · 67 大脚每次触地独立震镜 0.30 秒，俯仰 2.4°、侧倾 0.55°，踩空也触发。隔离 Unity Play Mode 9.99 秒六脚，触地偏转均 2.462°，0.320–0.324 秒采样全部回零，见 outputs/owner-67/camera/result.txt。
2026-12-13 · 主人的大脚改为 3000 coins。提取价格表与查询方法并和队列一起编译验证，19 号单次触发通过，未重跑 Unity 场景。
2026-12-13 · 主人的大脚恢复为 1000 coins。C# 价格表与队列测试通过，连送 3 份仍触发一次，未重跑 Unity 场景。
2026-12-13 · 抓羊场景 SheepArena 默认跟随距离从 8.5 调至 3.3。Unity Roslyn 编译通过，牧羊女静止时预计占画高约 24%～27%，未进场景实拍。
2026-12-13 · 抓羊镜头保持距离 3.3，基础垂直视野角从 60° 扩至 65°。Unity Roslyn 编译通过，未实拍。
2026-12-13 · 娃娃机普通半径 5 米、黄金 7.5 米，黄金圈主边框宽为普通的 3 倍。Unity 独立场景分别验证距边界内外 0.15 米锁定和排除，单爪上限仍是 5/15，黄金爪后结算。outputs/claw/wide.txt、wide0.png、wide1.png、wide-manifest.json。相机图不含 HUD，场景物件遮挡部分边缘。
2026-12-13 · 娃娃机新增 ClawShow 漫画计分与抓取反馈、2.35 秒结算，图集用 Tools/BakeClawShow.py 生成。专属界面临时隐藏常规 gameplay。独立 Unity Play Mode 预置羊群脚本测试 5+5+15 共 25，最佳 15，最高连抓 3，退出已恢复原 UI。截图通过相机模式采集 Canvas，未打包。见 outputs/claw/show0.png、show2.png、show3.png、show4.png、show.txt、show-manifest.json。

### 2026-12-13 RobotVacuum
- Doubled radius to 6.6 disc widths (~5.54 m). Each distance label and edge guide requires margin < 0.5 radius, including verdict. Shared bar stays visible. Nearby scenery visibility restored on exit.
- Added animated flame ring, motion/contact sparks, cosmetic wear, VacuumRally and VacuumCrash. Unity ToyDash_Playtest rerun in outputs/vacuum/inferno. Hold right won at timeout, two final-position fixtures checked both outcomes and motor return. No balance pass. Preview audio mixed from the same clips using hit timestamps.

2026-12-13 快递盒捕捉（500）新版，以此条为准。每份最多 10 箱，随机朝向，落地固定，3 秒内每箱收至多 3 只，首只范围 13、后续 7。全批落地后靠近任一有羊箱 3 单位，E 联动同批。Hunter 每只 +1 并入队，Prey 向外弹射、落地停顿 1.25 秒，按键时获得 3 秒防羊撞护盾。未触发的箱子落地 8 秒释放。保留既有投递入口，没有新增连送设计。
Unity 6000.3.23f1 独立存档 Playtest 五轮，证据 outputs/parcel/v2。两轮 Hunter 追踪到的 15、18 只均入队，首轮总分变化 +16 包含追踪名单外的变化。两轮 Prey 各 30 只，护盾期无扣分，过期后正常扣分。超时轮 16 只全部恢复。测试脚本控制接近位置并注入 E，视频为无声相机帧，未包含 OnGUI。未做完整人工走位、设备测试和导出。道具密集时有遮挡，坡道可能穿箱。编辑器报告 Rider 路径缺失与 Search 索引异常，未中断验证。

2026-12-13 局内 HUD 更新。SheepHud.HunterBoard 使用 Resources/HunterHUD 的 38 张分层图，左右实时榜改为右上两条送礼提示，保留结算统计与 6/8 指令。四项礼物图鉴只作展示。Unity 6000.3.23f1 使用隔离存档与缓存精简包验证，SheepLabChecks.Rules 20/20，通过 ToyDash_Playtest 模拟积分、点赞、礼物和身份切换。Editor Search 索引异常未中断测试。未实连直播或打包。截图位于 E:\Codex\MigratedData\DocumentsCodex\2026-12-13\k/outputs。

2026-12-13 HUD 二次对图，以此条为准。恢复原图英文弹幕提示，支持 HUNTER/PREY 独立词（不区分大小写），保留旧数字兼容。首屏四项，按 SourcePublish Needle 的 6 秒节奏轮播五页 19 项，不展示 slot -1。取消常驻角色标记和开场身份条，切换保留。Unity 6000.3.23f1 独立存档精简包 20/20，实测五页回环、英文输入、身份切换，Search 索引异常不影响截图。HUD-Preview 使用模拟分数、点赞和通知。证据 E:\Codex\MigratedData\DocumentsCodex\2026-12-13\k/outputs/HUD-*.png。未实连或导出。

### 2026-12-13 Vacuum crowd and repeat charges
Viewer rebounds diagonally after each contact, brakes, locks aim and rushes. 38 cosmetic sheep with team flags, hit-synced hops and synthesized cheer. Main gameplay HUD hidden for duel. ToyDash_Playtest hold right saw contacts on frames 57,96,136,217 then ring out. Two forced timeout cases and all three return transforms passed. Preview in outputs/vacuum/cheers uses post-synced audio.
2026-12-13 HUD 身份字号跟随确认后的 Side，当前 122%，另一侧 78%。五页 19 项，HELP/TRICK 随页独立压暗，老虎机暂归 HELP、扫地机器人归 TRICK。隔离 Unity 场景交叉验证四种组合和五页，规则 20/20，Search 索引异常未影响运行。证据 Logs/RoleGuide/review.png。

### 2026-12-13 Vacuum outer stands
38 front row GameObjects plus up to 18 staggered rows of GPU instances, drawn only for the duel camera on instancing-capable devices. Scene view shows only the front row. Verified Game view corners, knockout and return transform in outputs/vacuum/stands. Capture interrupted during subsequent timeout fixtures. Preview audio mixed from hit timestamps.
2026-12-13 · 大脚 10 秒 9 脚，预判 0.34–0.43 秒，上限 4.1 米，预警 0.5 秒锁定。踩中压扁减速 0.25 秒、0.45 秒恢复，连踩计数踩空归零。隔离 Unity 9.99 秒 9 脚，定点移位躲第 2 脚，其他 8 脚各 -1，震镜回稳及狂暴通过。outputs/owner-67/pressure 留有测试时 HUD 源码，同文件随后有无关老虎机改动。
2026-12-13 · 15 号礼物改为牧场音乐盒，旧 Toy Slots 指令仍有效。Tools/BakeMeadow.py 烘焙独立模型和色板，独立 Unity 预览 outputs/meadow/Meadow.mp4。完整游戏和 WebGL 未复验。

### 2026-12-13 Vacuum finale
Front row and outer stands use per-seat deterministic variations in reaction time, ballistic height, landing compression and rest. Verdict cheer followed by stronger jumps at knockout. Verified one ring out and two staged timeout verdicts with restored controls and transforms. outputs/vacuum/finale includes post-synced preview and silent half-speed ending.
2026-12-13 · 67 大脚 1000 coins，首脚 0.5 秒跟随预警后必中，10 秒 20 脚，19 次带起，最后约每 0.1 秒触地，各扣 1 分。隔离 Unity 预警内移位 2.5 米后实测 9.99 秒，升降 2.42 至 0.49 米，释放和狂暴通过。见 outputs/owner-67/barrage，测试时的主场脚本另存，未覆盖其他并行改动。

2026-12-13 HUD 宽高比适配。SheepHud 按可用安全区拉伸局内容器，HunterBoard 独立锚定六组，16:9 基准等比缩放。隔离 Unity 通过 20 项规则检查，同局切换 7 个渲染目标，按 Expand 设置目标缩放，49 组边界无裁切。见 Logs/Viewport/qa2.log、review.png。编辑器 Search 索引异常未中断。未实测异形屏、手动拖动窗口或导出。
2026-12-13 · 大脚命中后牧羊女持续压扁，升空高度比例 28%，宽度 236%，靠鞋底近侧贴合。Unity 6000.3.23f1 隔离 Play Mode 9.99 秒 20 脚，全程压扁与释放复原通过，已检查升空截图 outputs/owner-67/flattened/lift.png。

2026-12-13 腐化条以紫色占比表示腐化，净化负值指针右移，黑化正值左移。箭头移到标题两侧，老虎机给底部预留空间。未反转骰子和老虎机结算。独立 Unity 场景实测净化 -100、黑化 +20、老虎机 -600/+300/+200，规则检查 20/20。反向结算间隔短时箭头会短暂共存。Search 索引异常未中断测试。见 Logs/MeterDirection/qa4.log 和 review.png。

2026-12-13 中线提示和图鉴标签更新。当前页宽亮勾选，另一页灰色小字。显示实际腐化值和等待自然切换的秒数，切换时箭头及指针短暂放大反馈。未改数值规则。隔离 Unity 规则 18/18，调用 TryCatch 11 次、Tick 快进 64 和 45 秒，实测 2000→2001，HUNTER 弹幕回到 2000，10 份 Darken 至 2400。Search 索引异常未中断。见 Logs/CenterCheck/review.png。

2026-12-13 中线身份提示。金色 YOU 标记跟随实际 Side，非当前头像缩小压暗，自动倒计时改为 AUTO SWITCH IN。隔离 Unity 第二轮规则 26/26，六次身份断言通过。2000 Catch → 2001 预警 → Chase，HUNTER 弹幕触发反向预警，礼物将数值推到 2400 保持 Chase。Search 索引异常未中断。见 Logs/RoleFocus/RoleFocus.png。

2026-12-13 · 模式切换预警已接入 SheepRound、SheepHud.Switch 和 RoundResults/SwitchPanels。按 2000/2001 越线，保留当前操作 5 秒，回拉立即挽回，主人之手和脚立即生效。UI 角色为插画位移动画。Unity 6000.3.23f1 隔离工程规则 26/26，ToyDash_Playtest 通过模拟 Gift06 挽回、反向超时换边及 HUD 恢复。见 Logs/SwitchTest/qa3.log、Switch2.png 至 Switch8.png 和 manifest.json。Rider 插件目录与 Search 索引异常未中断。未测试真实平台、导出、设备或完整手玩。
2026-12-13 更新替代上一版 YOU。高亮实际身份文字与轨道内边，非当前头像缩至 72%，恶魔羊加深。隔离 Unity qa4 规则 26/26，6 次换边断言通过，Search 索引异常未中断。见 Logs/RoleFocus/RoleFocus.png。
2026-12-13 · 移除预警礼物卡上方蓝粉条和滑块，挽回差额降低时短暂放大变色，常规腐化条保留。隔离 Unity 6000.3.23f1 规则 26/26，固定 1280×720 场景检查两方向、Gift06 差额 66→42、挽回和常规 HUD 恢复。见 Logs/SwitchClean/review.png、fixed.log 和 manifest.json。Rider 目录与 Search 索引异常未中断，未测试设备、导出和真实直播。
2026-12-13 已移除当前模式金色内框，保留高亮字和头像对比。隔离 Unity qa5 规则 26/26，6 次无框及高亮检查通过。Search 索引异常未中断。
2026-12-13 · SwitchPanels 逃跑阵营底图改为紫色和浅紫放射纹。Unity 隔离复测通过，见 Logs/SwitchClean/Purple/Switch2.png、purple.log 和 Purple/manifest.json。

2026-12-13 · 开局界面移除滑条，Mode_panel 使用左紫羊、礼物向两侧指示、右白羊。默认和下一局选抓羊，两种模式使用原点选强度 ±1000，得分从 0 开始。LabRestart 保留中性起点。Unity 6000.3.23f1 ToyDash_Playtest 按钮事件、下一局和模拟送礼推进 5 秒预警后双向切换通过，见 Logs/MenuGiftVerify.log、Logs/ToyDash-Chase/menu-default.png 和 menu-run.png。未测真实直播与导出。

### 2026-12-13 Vacuum handling
Host speed 4.5 disc widths/s, acceleration 15, braking 18, countersteering 20. Keep initial hit recoil at 7 for up to 0.22s. Editor request handling runs a start, coast, reverse and steering sequence followed by timeout fixtures. In outputs/vacuum/handling/check.txt the vehicle stopped between 1.414 and 1.663s, travelling 0.4533m after release.
牧场音乐盒三同独立 1/3，固定面值不足时三只羊用相同的 25 倍数面值，目标反转 50%。独立验证见 outputs/meadow/Compare.mp4 和 triples.txt（起始余额、三同数、过线数，每行一万次）。

### 2026-12-13 Vacuum countdown
1s entry then a 3s input lock with pulsing 3/2/1 and WASD MOVE keycaps. Movement, AI and 10s clock start together at age 4. Preview holds right throughout and logs both positions plus match time. See outputs/vacuum/countdown/check.txt and verify.jpg for the start, both verdict guides and full-screen landing blast.
2026-12-13 · 67 大脚高抛、折返和定点快踩。每轮随机左右起步，前九次升空换位，受阻尝试改向、缩短或原地。隔离 Unity 测试 9.98 秒 20 脚、换位 9 次，首次升高 2.77 米横移 4.16 米，释放和狂暴通过，见 outputs/owner-67/drift/result.txt、float.png。
2026-12-13 · 大脚换位加强低台阶净空检测，已按 ApplyModeGift 复测，9.98 秒 20 脚，9 次换位与红区一致，恢复控制、满条、模式切换后狂暴均通过。以 outputs/owner-67/driftfinal/result.txt 为准。

### 2026-12-13 Vacuum Shift dash and adaptive opponent
Shift edge during play locks WASD or forward for 0.20 s at 10 disc widths/s, cancelled by contact. Two-second cooldown. Countdown keycaps and cooldown HUD verified via Unity editor preview in outputs/vacuum/dash. Difficulty starts at 0.50 and updates only between completed non-preview duels in the scene. It integrates win/loss differences and weights the latest ten outcomes. Timing, prediction and speed change with difficulty. Synthetic result sequences verified in difficulty.txt. Real player win rates have not been measured.

### 2026-12-13 Vacuum survival scoring, armor and draw
Host banks +1 per full second, KO pays bank +15, host ring-out forfeits the bank and costs 5 total. Timeout with both inside is DRAW +10, excluded from difficulty updates. No edge comparison panel. In-play edge labels only within half a radius, both at verdict. Only player can dash. Orange diameter and contact geometry scaled by 1.35, segmented armor is a single mesh. See outputs/vacuum/survival/armor.png for the in-game crop before the tiny eye depth adjustment. Unity captures and check.txt precede the final panel removal and DRAW wording. Final scripts compiled separately and extracted scoring branches tested in rules.txt. Leave active Play session undisturbed.

### 2026-12-14 快递盒 500，逐箱拆取
取消同批联动。最多 10 箱，检查箱身、翻盖净空，近处不足再找外围。落地后 3 秒收羊，每箱初始上限 3 只，20 秒超时放羊。靠近 3 单位内最近且收羊动作完成的有羊箱，按 E 只开该箱。Hunter 开箱另吸 14 单位内最多 4 只未占用羊，逐只入账。Prey 弹出该箱黑羊，在牧羊女身边触发击退，刷新 3 秒护盾。视角先宽后近，蓝圈内收、金圈外扩。
Unity 6000.3.23f1 隔离测试在 outputs/parcel/solo，测试脚本移动牧羊女并注入 E。两模式各 2 轮，逐次拆取、持键跨箱、剩余羊归属和超时释放见 results.txt。录像为无声相机画面，不含 OnGUI。未验证人工全程走位、直播端、设备和导出包。不同场地箱数和额外抓取量会变化。编辑器 Rider 路径与 Search 索引异常未中断场景测试。

### 2026-12-14 Gift14 火箭炮支援
10 秒内不限弹量，左键单击，间隔 0.4 秒。按发射时刻判定第 9 秒起的超级炮。10 秒停止接收点击，保留末发演出至发射后 0.55 秒。
隔离 Unity Play Mode 模拟鼠标输入，首发长按后继续点射，共 19 发，末秒 2 发超级炮，10.05 秒补点无效，确认退回常规视角。未测直播端、导出包和真人手感。截图和记录见 outputs/rocket-unlimited。编辑器 Rider 路径和 SearchDatabase 索引报错未影响测试完成。

### 2026-12-14 玩具牧场羊数与结局

以本条为准。开局只保留牧羊女任务说明和开始按钮。下一局直接抓羊。SheepRound 的内部进度仍从 0 开始，SheepCount 为 1000 加内部进度。抓羊、撞击、礼物和测试台都通过 ChangeSheep 处理。到 2000 只完成任务，到 0 只解锁终身打工，手动结束单独处理。黑化值表示羊群的坏心情，与羊数独立。沿用英文 UI，结局动画后续接入。

Unity 6000.3.23f1 运行时及编辑器编译通过。Tools/SheepCountChecks.cs 的 27 项断言和 SheepLabChecks 的 37 项规则检查通过。隔离场景通过开始、实抓、成功、重开、普通撞击、受控羊王冲撞、剩 2 只归零及再次重开。通过按钮事件触发开始和重开，测试台定位并预设临界数量，副本中为羊王设置冲锋和接触位置。1280×720 的开局、局内、暂停和两种结局均已检查。见 Logs/FlockQA 下的截图、scene.log、count.txt、lab.txt 与 manifest.json。编辑器 Rider 插件路径及 SearchDatabase 索引异常未阻断测试。未逐个实播送礼、完整手玩或导出验收。

### 2026-12-14 快递盒捕捉（500）改为单个巨箱

本条取代逐箱拆取。ParcelTrap 连送排队，每次投递一个带蓝胶带和羊徽的巨箱。落地后 3 秒内吸取半径 24 单位内最多 24 只符合条件的羊，箱顶显示实际装箱数，最多 3 只探头。Hunter 在装箱完成后靠近 4.5 单位内按 E，羊分批飞向牧羊女，抵达时逐只入队并增加羊数。落地满 20 秒未开箱则释放，不计入队。Prey 优先吸走靠近牧羊女的黑羊，自动回传并击退周围黑羊。护盾从投递开始持续约 8.2 秒。回传结束时优先在距牧羊女至少 18 单位的可用地面出生点恢复黑羊，不扣减场上总数。

Unity 6000.3.23f1 隔离场景，每轮 100 只野羊。脚本移动牧羊女并注入 E，Hunter 24 只分 24 帧入账，超时轮无入账无残留。Prey 无按键自动回传 24 只，清场时均距牧羊女超过 16 单位，冲击波期间记录到 56 只处于跳跃状态。录像、脚本与记录在 outputs/parcel/giant。相机录像无声且不含 OnGUI，未验证直播端、导出包及真人走位。Rider 路径与 SearchDatabase 索引异常未中断测试。

### 2026-12-14 快递盒自动发放与黑羊静止

取代上一条的手动拆箱、超时和击退规则。Hunter 装箱后自动开箱，取消距离、E 键和 20 秒等待，逐只飞到牧羊女身边入队。Prey 从投递到离场暂停黑羊追击、碰撞攻击、跳跃推进、羊王行动与自动换位，保留吸入动画、传送门与护盾，取消冲击击退。回传后延迟 1.25 秒再允许追击换位。

Unity 6000.3.23f1 隔离测试每轮 100 只，未注入按键或移动。Hunter 距箱 8.16 单位自动收取 24 只，Prey 导航对象最大位置偏移 0，羊数变化 0，24 只远处回场，无冻结标记残留。录像与测试脚本见 outputs/parcel/auto。无声相机录像不含 OnGUI，未测直播端、多礼物叠加及导出包。Rider 路径及编辑器搜索索引异常未中断测试。

### 2026-12-14 快递盒入箱与选羊顺序

两模式取消箱顶探头。羊越过翻盖后从箱口中央落入箱内，装箱后隐藏。Prey 每次按牧羊女当前位置筛选半径 24、高差 2.5 内的合格黑羊，由近到远吸取。Hunter 仍按箱子位置选择。Unity 隔离测试两模式各 100 只，已入箱羊重新显示次数均为 0，Prey 24 次选羊顺序全部正确，冻结期间位置偏移和扣羊均为 0。实机相机录像与记录见 outputs/parcel/inside，不含界面和声音，未测多礼物叠加。

### 2026-12-14 Prey 防围堵场景验证

Unity 6000.3.23f1，独立工程 Logs/PreyVerify14，存档 ToyDashQA14/PreyVerify14。107 个原运行时脚本散列一致。证据见 outputs/prey-verify14。运行时代码未改。

- 编译、真实场景冒烟、猎手贴身收羊 +1、SheepCountChecks 通过。SheepPolarityChecks 在旧的 63.34 秒首次切换断言失败。编辑器 Rider 路径和 SearchDatabase 异常未中断测试。
- results.txt 记录三轮自然追击，每轮 100 只，普通攻击名额峰值 5，最短受击间隔 1.20 秒，地面命中后恢复计时 1.50 秒。密集及救援禁补期内无调度。附近 5 单位内仍可聚集 72 只。星星保护期内无扣羊，原地可在保护结束时再次扣羊。该轮未验证连续移动输入，不能用位移评估突围。
- verified.txt 是有效移动对照。100 只中摆放 16 只围圈，两组出发时附近均为 19 只，起点不同。正常礼物入口 StarBoost。虚拟 A 键输入均 30/30 帧。首秒普通 5、星星 15 单位，星星撞飞 3 只，保护期无扣羊，3.57 秒恢复调度。只验证开阔方向。controlled.txt 是无效中间试验，测试脚本直接调用冲刺跳过特效初始化，已由 Verified.cs.txt 取代。
- 相机截图已检查。未做完整人工物理试玩、UI 验收、其他礼物逐项联测、直播端、设备及导出验证。不能据此推断整体脱困率。

### 2026-12-14 Prey 外围追击与出口

普通黑羊 5 个攻击名额。按可行走距离、移动输入与附近羊群选择约 70° 的出口，出口内不选普通攻击羊、不设外围目标、不回填掉队羊。其余按方向和目标人数分配到 8.5、10.75、13 单位处的导航点，实际路线仍会经过出口。保持 100 只野羊及原速度、羊王和星星规则。

Unity 6000.3.23f1 隔离工程，存档 ToyDashQA14/PreyVerify14，证据 outputs/prey-lanes14。before 与 v1 使用旧版移动、泡泡与切换 UI 脚本。v1 等星星的 31 帧未采样，受击间隔和补位统计作废。v2 墙角选路测到四向均为零后持续按 W 顶墙未动。v3 改为明确按 S 离开墙面。终版 107 份运行脚本核对时仅 SheepHud.Switch.cs 在工作区另有改动，未覆盖。使用 v3/verified.txt、Probe.cs.txt 及相机截图。

最终版六轮各 100 只。五轮不输入移动的前 9 秒，5 单位内黑羊峰值 6、8、11、8、9；相同三组起始种子基线 19、43、21，终版 6、8、11。停留阶段抽样 900 帧中 704 帧选中出口内无羊，仍可能被经过的羊暂时占据。普通攻击名额最多 5。两轮压力测试在墙角和斜坡旁各重排 16 只，虚拟键盘朝外移动，不用礼物，2 秒后附近从 22 到 7、35 到 8，各扣 1，位移含受击惯性。星星撞飞 3 只，保护期无扣羊，3.57 秒恢复补位。Hunter 收羊 +1。场景、编译、计分回归通过。SheepPolarityChecks 仍在既有 63.34 秒断言失败。相机画面已检查，未做完整人工物理试玩、UI 验收、其他礼物逐项联测、设备与导出验证。
2026-12-14 · 娃娃机取消普通和黄金爪数量限制，动态扩展箭头及羊群位置，UI 只显示预测抓取数。预警范围为半径外 1.5 米，受威胁速度 1.38 倍、加速度 2.2 倍，退出恢复。Unity 独立副本脚本三组各 16 只从半径 3.65 米起跑，约 0.56 秒出圈旧 44/48、新 48/48。预置密集羊群抓 16+30+55=101，退出正常，非手动均值。outputs/claw/free.txt、free3.png、free4.png、free-manifest.json。

2026-12-14 · 反转条与连续领先切换。SheepRound.CatchGiftScore / RunGiftScore 仅累计每局礼物，含模式礼物 4000 分。CatchTotal / RunTotal 也记录弹幕和玩家操作产生的推力。指针横坐标由 Darkness / 4000 确定，净化向左，黑化向右。越过 2000 且连续领先 3 秒才切换，回到中线或反超立即取消并短暂打勾。首局和下一局均从中线 Darkness 2000 开始，默认抓羊。SheepHud.PkBar、Switch、PushVideo 使用 HunterHUD/PK 与 StreamingAssets/Push，单侧一个视频层，同侧重叠时大档优先，推力按原队列完整结算。
Unity 6000.3.23f1 独立副本 Temp/PkVisualQA 的 ToyDash_Playtest 已编译，56 项规则通过。640×360 相机采样覆盖六个礼物视频、双向变身、剩约 0.23 秒时打断、满条反推、弹幕及重开。outputs/PKUnity/PK.mp4、final.log、manifest.json。录屏用本地脚本模拟礼物与直接推力，末尾手动设极值检查布局。编辑器出现 Rider 插件路径缺失和 SearchDatabase 异常，未阻断。未接真实直播间，未做真机、完整人工试玩、打包验收。
2026-12-14 · PK 条保留原宽和指针行程，条身高度减 25%，缩小表情、分牌与追逐区，移除追逐箭头。推力箭头与切换方向保留。Unity 6000.3.23f1 独立副本 640×360 场景回归通过，56 项规则通过，未做真机、人工整局或导出。证据见 outputs/Compact/compare.png、PK.gif、compact.log。
2026-12-14 · 指针修正为情绪升高向右，CATCH 向左，RUN 向右。箭头、脉冲配色、礼物视频及光束同步，分牌与切换规则保持原样。独立 Unity 6000.3.23f1 Logs/MoodAxisQA 场景验证，56 项规则通过，23 个指针坐标采样通过。中线起步送两份 RUN 共 80 分，Darkness 2080，连续领先 3 秒后 Prey。未做真机、直播间或完整人工试玩。见 outputs/MoodAxis/check.log、PK.gif。
2026-12-15 · 移除反转条每秒 3 点的自动推力、端点折返和空闲箭头。保留实际推力与越线 3 秒倒计时。Unity 6000.3.23f1 独立副本 Logs/MoodAxisQA，56 项规则通过，ToyDash_Playtest 静置 6 秒中线不动，无方向箭头，随后送礼及双向切换通过。未做真机或打包。见 outputs/IdleBar/idle.log。
2026-12-15 · 反转条改用屏幕总分 RunTotal 减 CatchTotal，左右各 2000，固定渐变。总分含礼物、弹幕与清羊。礼物分另记。模式礼物计 4000，等分不强制换边，超出的分差仍有效。独立 Unity 6000.3.23f1 Logs/MoodAxisQA，70 项规则及 17 次实景指针采样通过，640×360 核对三组图。编辑器 Rider 与 SearchDatabase 仍有异常，未阻断。未做真实观众或真机测试。见 outputs/ScoreAxis/final.log 与 Score.gif。
2026-12-15 · 指针改用左右各 6000 的显示量程，分差保留，绝对值低于 6000 才回移。端点坐标 ±430，追逐角色在末段上移避让头像。羊王、狂暴和模式切换判定不变。Unity 独立副本最新场景通过 86 项规则及 12 次指针采样，未做真机和打包。见 outputs/Range6000/scene.log。
2026-12-15 · 合并推条礼物与羊群反馈按钮。按钮仅反馈，持续贡献按方向保持，瞬时结算亮 0.3 秒。飞字落条结算，老虎机取最终净值，大脚黑方与唤醒白方各 3000。Unity 6000.3.23f1 隔离副本 ToyDash_Playtest 1280×720，86 项规则与七种礼物测试通过，已核对默认、双按、飞行截图。Rider 路径与 SearchDatabase 编辑器异常仍在。未验真机、直播、完整对局或导出。证据见 outputs/PushMerged/scene.log、evidence.json。
2026-12-15 · 3000 coins 主人的大脚 15 秒，20 次主脚每次扣 3，47 次分身演出，峰值 24 分身，冷场后 5 倍主脚。遵循新版 RUN 分反转规则。MoodAxisQA 隔离 Unity 固定时间步长 40 Hz，9 次换位，67 HIT、-60、控制恢复和 3000 RUN 通过，见 outputs/owner-67/storm67final/result.txt 和 Storm67.webp（20 fps 无声）。编辑器 Rider 和 SearchDatabase 异常未中断。未测设备性能、真送礼、音频与导出包。
2026-12-15 · 67 大脚左右交替接踩，牧羊女独立弹跳，命中帧固定贴地。MoodAxisQA 40Hz 实测 17 次独立腾空，9 次换位，15.03 秒 20 次主脚、67 HIT、扣 60、加 3000 RUN，收脚恢复通过。outputs/owner-67/relay/Relay.webp 为前 6 秒无声 20fps 预览。未测真机。
2026-12-15 · 67 大脚改为自主移动追踩。去除强制位移，压扁只影响外观 0.24 秒。隔离 Unity 以移动输入左右反向跑动，压扁时走出 1 米，后段连击跑动 6.38 米，20 次追踩全部命中、67 HIT 和结算通过。见 outputs/owner-67/freerun/Chase.webp、result.txt。
2026-12-15 · 67 大脚压住时锁移动与跳跃，普通压扁 0.24 秒，终脚 0.55 秒。三组横踢、反向补踢、追踩，合计 14 踩 6 踢。MoodAxisQA 40Hz 模拟方向输入实测 111 帧受压位移 0、3 次空中补踢、15.03 秒 67 HIT 与结算通过。见 outputs/owner-67/kicks/Kicks.webp 和 result.txt。
2026-12-15 · 67 大脚强化横踢、前后追踢、挑飞下砸。新增蓄力弧、飞行拖尾、爆星、速度线和终结冲击波，终结保持俯视。MoodAxisQA 40 Hz 模拟输入，实测最大水平位移 17.75m、挑飞下砸 5.48m、111 帧受压零位移、15.03 秒 67 HIT 结算通过。密集追击时近景有短暂遮挡。未测真机性能。见 outputs/owner-67/overdrive/Kicks.webp、result.txt、manifest.json。
2026-12-15 · 主人的大脚改为 9 连踢、挑高下踩、加速连踩、24 脚阵与终脚。隔离 Unity 40 Hz 实测挑高 9.98 米，下砸 10.35 米，受压 91 帧零位移，松脚正反移动 2.88/2.25 米，15.03 秒 67 HIT 扣 60 分，3000 RUN 结算通过。部分近景遮挡，未测真机与导出包。见 outputs/owner-67/volley/Kicks.webp、result.txt、manifest.json。

### 2026-12-15 · Palm（1 币）
Palm / Red Lightning 共用槽位 26。Unity 6000.3.23f1 的 ToyDash_Playtest 场景通过 PalmPlayCheck.Run 单送和三连送测试。平地静止起步横移 2.34，腾空 0.50 秒，模拟方向输入在命中后 0.20 秒恢复。三连送最短命中间隔 1.18 秒，结束后队列为空。日志与截图见 Logs/PalmQA。未测真实直播、设备和导出包。
2026-12-15 · 67 大脚后段 VFX 新增闪电、地裂、碎星、脚阵火花、终脚收束及二次波。隔离 Unity 40Hz 模拟 15.03 秒、20 命中、67 HIT、压住与恢复、3000 RUN 通过。未测真机性能与导出包。回放与同帧对照见 outputs/owner-67/thunder/Stomps.webp、StompCompare.jpg、manifest.json。
2026-12-15 · 大脚新增写入深度的立体爆炸、火柱与飞散碎片，固定同组脚阵朝向与中心，遮挡时尝试高机位。隔离 Unity 40 Hz 测试 8.5–14 秒模拟旋转 360°、7 个时点各 4 机位截图。20 命中、67 HIT、24 外围鞋与结算通过。转镜仅测试，密集脚阵仍短暂遮挡角色，未测手机与导出包。见 outputs/owner-67/volume3/Orbit.webp、Angles.jpg、result.txt、manifest.json。

## 2026-12-15 · INTRO 热身
接听后老板说完「活动活动筋骨」，隐藏对白、头像和羊数。牧羊女有移动输入且水平离开起点 0.4 米后提示碰羊，实际接触后继续。保留 SKIP。Unity Roslyn 双程序集编译及独立时序检查通过。编辑器占用，Tools/Toy Dash/Run Intro Smoke 新增的模拟 W 和画面状态检查尚未实跑。
同日补回老板和牧羊女的剧情对白，工伤保险放到热身前，碰羊后继续对话。主人镜头 55.5 秒，59.5 秒结束，另计玩家操作等待。6 段提示与对白无重叠，编译及独立时序检查通过，未实机试玩。

## 2026-12-15 · 反转条与羊群礼物
分界点按 CATCH 减 RUN 的累计分差定位，左右各 6000。净化从左向右，黑化从右向左，施放角色留在己方，光束瞄准指针。模式仍由持续领先 3 秒决定。独立 Unity 测试副本中 97 项规则、19 次指针采样通过，三档双向礼物用模拟指令检查，未接真实直播或手机。见 outputs/PKFill/final.log、PKFill.gif。编辑器有 Rider 路径与 SearchDatabase 索引异常，未中止检查。

### Palm 美术更新（2026-12-15）
Design/Palm/StarGlove.blend 保留分件。导出 StarGlove.fbx 使用线性顶点色和 GloveLeather，PalmImpact 控制弧光、接触闪光和扩散星环。隔离工程 PalmPlayCheck 单送及三连送通过，横移 2.343，0.20 秒恢复输入，0.50 秒落地。结果和截图在 Logs/PalmQA/StarGlove。其他礼物并行修改，验收快照保留两份对应的场景脚本。
2026-12-15 · Purify / Darken 先按下 0.12 秒再弹数，全程约 0.7 秒，羊群提示落条显示。唤醒主人仍按落羊分批累计 3000，弹幕保留即时计分。Unity 6000.3.23f1 隔离场景 1280×720、40 fps 固定步长，97 项规则及七种礼物检查通过。Rider 与 SearchDatabase 编辑器异常未阻断。未测真机、直播或导出。证据见 outputs/PressFirst/PressFirst.gif、scene.log、evidence.json。

## 2026-12-15 · 房间模式切换
SheepArena 在实际切换时启动 WorldFlipAge，移除脚下金色粒子，保留击退和保护。ToyDashColorGrade 与 ColorGrade.shader 在 1.55 秒内按场景深度表现紫色裂电或日光，镜头短推后回稳。独立 Unity 场景双向切换与 97 项规则通过，测试相机另绘 HUD。见 outputs/WorldFlip/hud.log 与 WorldFlip.gif。未测移动设备性能。

2026-12-15 INTRO 更新。18 句对白逐句点击，计数复用正式顶部 HUD，底部提示一次一个动作。Shift 移动并拉开距离，黑羊接触才扣羊。玩具大炮由镜头引导，按 F 后点击中央黑羊。运行时及编辑器编译、独立时序检查通过。场景测试到热身时模拟 W 输入为零，改为 InputState.Change 后尚未重跑，逃跑与玩具互动未完成场景验收。临时副本已清理。用户关注磁盘空间，后续默认不复制工程。

2026-12-15 床面贴合。普通地面羊的模型和接触判定按 SleepingQuilt 当前渲染三角形修正高度，保留原导航和跳跃。Unity Roslyn 编译和 23040 点独立采样通过。待在 ToyDash_Playtest 复测床头跑动与抓取。证据见 Logs/QuiltManifest.json。

2026-12-15 · 恢复净化与黑化推力 Gift06/07、12/13、16/17，不挂角色翅膀。T 或 F8 面板可选六档，6 和 7 为小档。视频在 HUD 中央亮相，0.34 至 0.92 秒缩小飞到 PK 条，双方视频错开，积分并行。各档 3 秒 40 点、10 秒 480 点、15 秒 1500 点。中大档金币价格未确认，沿用缺价跳过付费排行的规则。Unity 6000.3.23f1 Roslyn 运行时和编辑器编译通过，独立队列及计分测试见 outputs/PushCenter/test.log。未验场景、真机和导出。

2026-12-15 · 牧羊女礼物画面验收。Unity 6000.3.23f1，ToyDash_Playtest，HEAD 309cfec0 加工作区改动，见 outputs/GiftVisualQA/index.html 和 manifest.json。编译与 111 项规则通过，编辑器实景送礼和渲染已检查。开局 0 比 0，羊数 2000。大脚 20 次各扣 50 羊，推条 2375 加最后 625，普通受击另计。唤醒主人加 1000 羊和 3000 分。娃娃机一次抓 7 羊，火箭炮命中 2 羊，均见飞标。影分身三次镜头与亮度共用参数分别到峰值。两批火车均发车，画面拥挤。四向吹风风线可见，家具附近角色可被前景遮挡。到 4000 后退回 3999 取消倒计时，到 0 等满 10 秒失败，另一轮送礼恢复到 16 只立即取消。倒计时字偏小。Unity 对部分视频报 H.264 时间戳修正警告。抓取与命中通过脚本调用，未测手动完整物理试玩、直播平台、目标设备与导出包。

2026-12-15 · 大脚多脚落地补飞标，47 次外围落地各发一个黑羊，不增加扣羊或分数。编辑器礼物面板选中后预加载，队列无其他独占礼物时跳过空闲轮转，正在进行的互斥效果仍保留。Unity 6000.3.23f1 实景面板按钮事件两次触发约 32/20 ms，图像启用约 53/40 ms，第二次原冷却还剩 7.91 秒。第一份共推 3000，已检查六帧。111 项规则通过。本次未测打包、真机和直播。验收见 outputs/FootStormQA。UPM 进程异常退出后自动重连，两次列表请求 200，根因未定位。

## 2026-12-15 娃娃机配色验证

Unity 6000.3.23f1 隔离工程渲染 ClawCabinet，普通橙黄深紫、黄金提亮、恢复普通均通过。恢复图与普通图 SHA-256 一致。地面瞄准圈保留原色。证据在 Logs/ClawPalette15。未测完整场景、玩法、设备或导出包。

## 2026-12-16 骰子送礼者

明暗骰落稳后各自显示昵称，单送不重复占用侧栏，连送保留侧栏进度。Unity 6000.3.23f1 隔离副本 RunDice 通过，十人同屏截图见 Logs/DiceSenders/dice-senders.png。GameGiftScreens 共 3274 项，竖屏 disco 和 slot-pair 共 4 条重叠告警，详见 Logs/DiceSenders/checks.txt。未接真实直播。

## 2026-12-16 娃娃机送礼卡

送礼卡跟随抓爪，靠边换侧，结算隐藏。Unity 6000.3.23f1 隔离工程 Logs/ClawQA 中验证了横屏、4:3 和竖屏的连击、换人和长昵称，见 Logs/GiftScreens/*claw*.jpg。该副本其他礼物固定在测试时版本，disco 竖屏有 3 条重叠警告。未接真实直播。

## 2026-12-19 羊球镜头避障

常规跟随按近裁面扩大探测半径，约束牧羊女到焦点的路径。羊球贴地后按外壳和脉冲缩放检查机位，保留水平朝向，空间不足时试探更高俯角。Unity 6000.3.23f1 隔离物理测试（替代输入和角色依赖）通过大球、背墙、墙角、无球贴墙四组静态检查，每组重复定位 60 次。运行时程序集按项目 Bee 响应文件编译通过。未验证真实场景、连续运动、特殊镜头、真机或导出包。证据见 Logs/OrbitPhysics/manifest.json。
抓羊放大倍率默认 1.45，可在镜头与牧羊女窗口调整。狼撞击仍为 1.18。运行时和编辑器脚本编译通过，隔离工程提取动画逻辑模拟 30、60、120 FPS 的峰值与复原均通过，未检查实际场景观感。见 Logs/OrbitPhysics/pulse-manifest.json。
羊球使用 FlockSightline 材质，仅对近镜头和遮挡牧羊女的球壳做屏幕抖动淡出。保留墙体避障和材质不可用时的旧逻辑。Unity 隔离工程用三层方块和胶囊验证遮挡、近距和后景，已核图。未测实际场景与真机。见 Logs/OrbitPhysics/sight-manifest.json。

## 2026-12-19 普通跟随镜头穿过房间道具

普通跟随忽略房间、家具和关卡布置组中的道具碰撞，保留地板、AirWall 和生成的边界。主相机渲染期间对视线附近的不透明网格临时使用 FlockSightline，渲染结束恢复材质。新增场景根节点时核对 ConfigureRoomSightline 的收集范围。项目运行时编译通过。Unity 6000.3.23f1 隔离工程以胶囊和方块验证 80 个道具位置、局部透视、材质恢复、地面和边界，已核对截图。未验证完整场景、实机性能或导出包。见 Logs/OrbitPhysics/room-manifest.json。
透视按牧羊女和羊球分别检测，无遮挡的平地和斜坡保持原材质。球壳只在贴近镜头时淡出。隔离工程 SlopeCheck 用胶囊、球体和斜板验证并核对截图，未测实际房间和真机。见 Logs/OrbitPhysics/slope-manifest.json。
普通房间镜头取消碰撞缩距，按地板和空气墙范围调整俯角，极端顶角空间不足时限制机位。Unity 隔离测试覆盖临时碰撞体、241 个边缘位置及 360 个墙角朝向，未复现完整录像场景或验证连续转动手感。见 Logs/OrbitPhysics/edge-manifest.json。
普通跟随取消房间侧墙抬升，允许机位越过侧墙，保持地面和天花板限制。场景透视按模型独立渐变，0.12 秒打开、短暂失去遮挡保持 0.075 秒、0.22 秒关闭。Unity 隔离工程模拟 30、60、120 FPS，241 个贴墙位置和 360 个墙角朝向通过，已核对渐变截图。未复测实际房间。见 Logs/OrbitPhysics/wallfade-manifest.json。

## 2026-12-20 二楼平台导航

ToyDash_Playtest 清理模型后按场景现有 Surface 重烘羊群导航。沿用 CartonCheck 的 47 个纸箱临时禁行区，普通 Bake 会漏掉这些区域。Unity 6000.3.23f1 隔离场景测试中，Z < -10、Y > 5 的可达采样点从 1837 增至 1880（间距 0.2 米），纸箱地面重叠为零，绕行路径完整。见 Logs/IslandNav/results.txt、Logs/IslandNav4.log 与 Logs/IslandNav/manifest.json。未实际试玩。

## 2026-12-20 炸弹雨落点
在已有未提交改动上修复礼物 13。等牧羊女接地再以脚下为中心预警，预警期间离地则重新等落地，保留波次并重新给足 0.74 秒。Unity 6000.3.23f1 隔离工程 CharacterController 十波移动回归通过，GameGiftScreens 7319 项零显示警告，已查看中文横屏提示。证据见 Logs/BombRainLanding1220/manifest.json。尚待原场景实测连续击飞与跨平台跳跃，未测真机、直播或导出包。

## 2026-12-21 迪斯科球
DiscoStage 顶部居中球直径 15，36 束八色光按球的旋转投向三圈舞台平面光斑。宽屏送礼卡与普通倒计时分居两侧。Unity 6000.3.23f1 隔离工程 GameGiftScreens.Run 报告及 4 秒预览见 Logs/Disco-20261221。已查看中、阿横屏送礼卡。预览使用简化地面，编辑模式执行运行时代码有 Destroy 提示，未验证真实地形、倒计时与特效同屏、完整对局、真机、直播或导出包。

## 2026-12-21 迪斯科全向宽光束
替代上版全扫地布局。20 束侧向和上空光、16 束扫地光共用球体旋转，软边渐隐。Unity 6000.3.23f1 隔离工程 GameGiftScreens.Run 通过，查看了送礼截图与舞台帧。Logs/DiscoWide-20261221 内有预览及报告。简化场地编辑模式预览有 Destroy 提示，未验证实际对局、直播、真机或导出包。

## 2026-12-21 Prey 评论加狼
工作区 1b80b14 带未提交修改。SheepArena 保留已空降的狼，落地时采样导航网格，无法绑定则原对象等待，不再销毁重排。Unity 6000.3.23f1 隔离工程 CommentDropCheck 通过，强制落点在玩家脚下验证同一对象入群，夜间 100+11，待处理 0，暂停、清场通过。见 Logs/AddWolf-01a2953c/check.log 和 manifest.json。编辑器搜索索引异常未阻断测试。未测真实直播、整局和打包。

## 2026-12-21 牧羊女换装模型检查

工作区 2439a3a5 带未提交修改。Assets/ToyDashShepherd/WolfSkins 下新增 Rowan（第 2 套）、Rowan_NoGlasses 和 Moonfang（第 3 套）预制体，沿用 Shepherd 的 Avatar 和控制器。每份 .asset 包含网格、色板和一个材质。Moonfang 从 445608 减至 74435 个三角面，61026 顶点，16 位索引，调整了披肩法线。保留原菜单锁定状态，未修改运行时选择逻辑。接入时沿用原角色的比例和脚底位置，按相对路径映射骨骼，避免按耳朵和尾部包围盒重新定标。

Unity 6000.3.23f1 独立存档副本 ToyDash_Playtest 中检查预制体和场景牧羊女骨骼绑定，10 个状态各采样 8 帧。推羊、跑动抽查未见大面积穿模。尾巴随髋骨，无独立摆动，Moonfang 近看毛发细节减少。非全流程试玩，未测 WebGL 性能。Logs/WolfSkin21/test.log、push2.log 均有 SKIN PASS。Rider 插件路径和编辑器索引异常未阻断测试。对比图和清单位于 Logs/RigCompare21 的 review.jpg、push.jpg、game.jpg 和 manifest.json。

用户提供的 WolfGrandmother_V2 与 WolfGrandmother_Moonfang 基于 [Arsart](https://sketchfab.com/arsart) 的 [Shepherd](https://github.com/ppxjing/Pony-Parkour/tree/fa3047c1f1cffae5a4e3081d051d86c0ebd75775/Assets/ToyDashShepherd)，原骨骼与动画署名见 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。本次从换装模型制作 Unity 单材质预制体，另对 Moonfang 减面。

## 2026-12-21 牧羊女累计胜场解锁

工作区 2439a3a5 带未提交修改。首胜解锁 Rowan 戴眼镜版，累计两胜解锁 Moonfang，默认牧羊女始终可用。两份可用预制体已移到 Assets/_Project/Resources/PlayerCharacterPrefabs，网格仍在 Assets/ToyDashShepherd/WolfSkins。SheepArena 在实际回合从 Playing 进入 Cleared 时记录一次，PlayerPrefs 的 forest-outfit-wins 存到 2 为止，forest-outfit 记录点击开始时选择的已解锁皮肤。浏览锁定项后开局沿用上次装备。仅切换原牧羊女渲染器的网格和材质，校验 65 个骨骼顺序。锁定项用奖杯显示解锁要求，没有新增或修改游戏文字。

Unity 6000.3.23f1 在独立存档副本中验证菜单按钮、结束回合、模拟达标后的实际胜利结算、三次胜利、进入关卡的模型与材质、重启及切回默认皮肤。测试通过直接补足羊数并推进部分结算时间缩短等待。证据见 Logs/WolfSkin21/Logs/OutfitCheck/checks.txt、manifest.json 及 Logs/WolfSkin21/Logs/LanguageScreens。未跑整局自然胜利、独立失败分支和 WebGL 导出。编辑器的 Rider 路径和搜索索引警告未阻断检查。
