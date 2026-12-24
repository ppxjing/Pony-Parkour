# Hunter or Prey 直播卡顿

## TT 观众指标的可用范围（2026-12-24）

核对了 [互动游戏接入指南，第 193 版](https://bytedance.sg.larkoffice.com/docx/QoLfdO7dnocfVBxSHu8lYKKygge) 的快速接入、标准接入和项目的 `TikTokLocalBridge`。当前游戏接收映射后的互动指令，以下指标尚无已确认的来源，查询时应保留为空，不能用零填充。

| 指标 | 需要 TT 提供的数据 |
| --- | --- |
| 开局在线人数、每分钟在线人数 | 带采样时间的直播间在线人数及对应场次 |
| 峰值在线人数 | 场次峰值或连续在线统计。分钟采样最大值只能标记为采样峰值 |
| 累计进入观众人数、平均停留时长 | 场次去重观看人数、总观看时长及重入统计口径，或平台直接计算的指标 |
| 本场新增关注人数 | 归属于本场的新增关注统计或明确的关注事件映射。[用户信息接口](https://developers.tiktok.com/docs/en/tiktok-api-v2-get-user-info) 的 follower_count 是账号粉丝总数 |

`audience.command_users` 和 `audience.gift_senders` 是单次连接内分别累计去重的口令参与人数和送礼人数。两者可能重叠，均不含全部旁观者。连接内取末次有效快照，跨连接相加只能报告人次。礼物分析中的 follow 窗口表示后续送礼行为，与关注主播无关。

[事件管理器](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/events) · [SQL Data Explorer](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/sql-data-explorer)

项目按儿童应用创建。从 LIVE Studio 启动时默认分享连接诊断，认证成功后记录主播资料、性能和玩法。拒绝后不启动诊断。自定义事件不传送礼观众的昵称和头像地址，也不传账号、聊天、鉴权信息。Unity SDK 自带会话、设备和用户标识。发布前应核对分享开关是否可用、目标地区的告知和同意要求。

认证成功且允许分享时，connected 会上传主播明文昵称及可关联多次连接的 host_key。[Unity 隐私说明](https://docs.unity.com/en-us/analytics/privacy-and-consent/privacy-overview) 要求避免用自定义字段采集个人数据。发布前需核对昵称与跨场行为关联的适用条款、授权、访问和保留期限。

## 查最近七天的卡顿

在 SQL Data Explorer 使用以下查询。排查测试时把 FALSE 改为 TRUE。按 report_id 分组阅读同一份报告。

```sql
WITH h AS (
  SELECT event_timestamp, event_name, event_json:report_id::STRING AS rid,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events
  WHERE event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
    AND event_name IN ('performance_hitch','hitch_context')
)
SELECT rid, event_timestamp, event_name, m:max_frame_ms::FLOAT AS peak_ms,
       m:gift_key::STRING AS gift, m:gift_queue_count::INT AS queued,
       m:active_entity_count::INT AS sheep, m:memory_mb::FLOAT AS memory_mb,
       m:gc_count_delta::INT AS gc_delta, m:action_name::STRING AS action_name,
       m:relative_time_ms::FLOAT AS offset_ms, m:duration_ms::FLOAT AS duration_ms,
       m:item_count::INT AS copies, m
FROM h WHERE m:is_test::BOOLEAN = FALSE
ORDER BY MAX(event_timestamp) OVER (PARTITION BY rid) DESC, rid, COALESCE(m:sequence_index::INT,-1)
LIMIT 1000
```

- 普通卡顿为单帧超过 100 ms 或连续 5 帧超过 50 ms。报告完成后冷却 5 分钟，每 UTC 日最多 10 份。
- 严重卡顿为单帧至少 1 秒或连续 3 帧至少 500 ms。每天最多 5 份，持续流畅 30 秒后才判为下一次。严重时额外对比基线、卡顿前采样及峰值。趋势行的 gift_key 存放帧时、内存、排队量和羊数。
- 启动前 30 秒和切场景后 3 秒忽略。触发前 30 秒最多取最近 8 条，触发后 10 秒最多取前 4 条。窗口结束前退出、断开或切场景可能没有报告。硬崩溃无法由这套埋点捕获。
- gift_dispatch 的 duration_ms 是从入队到派发的等待，gift_handler_completed 是本次同步处理耗时，不包含后续特效播放。队列按待派发份数统计，羊数取实际场上羊群。peak_phase 区分抓羊、被追、视频和小游戏。峰值礼物取最近 30 秒最后一次派发，只能用于排查关联。卡顿报告只做采样，礼物和场次统计请查 live_metrics。
- Unity Play 模式进入 Tools / Performance 的普通或严重 Analytics Test，等待约 15 秒后按 Console 的 report_id 在事件浏览器查看。测试注入虚拟帧耗时，标记 is_test，不占正式额度。Tools/HitchCheck.cs 放入隔离测试工程 Assets 后可用 -executeMethod HitchCheck.Run 验证两档报告构造与礼物分批。

## 直播统计 live_metrics

[事件浏览器](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/eventBrowser) 中选 Valid Events。此事件的 report_id 为随机生成的单次连接编号，不使用平台账号、互动 ID 或房间号。metrics_json 中 seq 为会话内顺序，round 从 1 开始，0 表示对局外，kind 是下表的记录类型。手工模拟数据用 is_test 标记。

| kind | 统计口径 |
| --- | --- |
| launch | 带平台启动参数进入连接流程。previous_unclosed 为上次连接未执行清理，可能是强退、断电或崩溃。只有下次启动并允许分享时才能发现。 |
| connected / session_end | connected 的 data.host_key 为游戏 ID 和启动 play_id 的版本化 SHA-256 摘要（取前 128 位），不传原值。另记录认证耗时、连接持续时间和结束原因。区分参数缺失、连接失败、认证拒绝或超时、平台断开、连接丢失、正常退出。连接时长不等于实际开播时长。 |
| health | 每 60 秒及断开前汇总。fps 为帧数除以墙钟秒数，min_fps 为最长帧耗时的倒数，slow_frames 为超过 50 ms 的帧数。fps_delta 相对第一个完整窗口，growth_mb 相对连接成功时 Unity 已分配内存。含队列与场上羊数峰值。requests、duplicates、rejected 覆盖平台互动命令，含评论和点赞。 |
| errors | Unity Error、Assert、Exception 次数，视频错误或停滞次数，礼物预加载失败重试次数。只传计数。 |
| difficulty_change | 记录实际变更的 previous、difficulty 和入口 source（setup 开局设置、pause 暂停设置）。暂停时切换难度立即应用于当前局，并保存为下局默认值。 |
| settings / round_start / round_end | difficulty 为 Easy、Normal 或 Hard。settings 记录已保存的选择，开局和结算记录本局实际难度。统计各档开局占比按 round_start 计数，排除缺少 difficulty 的旧版本。 |
| round_start / round_end | 开局身份，胜利 Cleared、失败 Failed、主动结束 Ended 或中断 interrupted，净得分、双方礼物积分、身份切换次数 switches。reversals 按双方累计压力领先方换边计算，平局不计。hunter_s 和 prey_s 排除暂停状态，包含 Playing 下的演出时间。 |
| gift | 每种有变化的礼物在每分钟、对局边界及断连时汇总。按份数统计首次收到 received、入队 queued、派发 dispatched、实际开始 started、完成 finished、拒绝或执行失败 failed、中断 interrupted、超时 overdue。duplicates 按重复请求次数计。pending、active 是尚未开始及正在执行的存量，只看最新值。 |

实际开始以场上效果、入场、加分动画或小游戏启动为准。命名、锤击按效果提交时完成。送羊到家在每只羊送达时记录开始和完成。Blue Lightning 每份 3 张，生成时记录开始，最后一张移除时结算。容量不足时优先覆盖最早未触发的皮，gift.replaced_peels 按被覆盖的单张数累计，受覆盖的整份收尾计 interrupted。积分字段 points 对推条、骰子、音乐盒是带方向的压力变化，对吸尘器是羊数变化，对抓娃娃是抓取结果，不跨类型相加。其他礼物以生效和完成份数评估。

max_wait_ms 取队列派发等待峰值，max_handler_ms 是同步调用耗时。max_start_wait_ms 按同类礼物先入先出、秒级分桶估计最久等待时间。多份合并或重排时只能按类型排查。超过 60 秒未生效累计一次 overdue，不会撤销该礼物。未完成的礼物可以跨局继续。中途关闭分享会清除未发送统计。未就绪时客户端最多暂存 256 条，长期离线和进程被杀都可能丢失记录。不能据此逐笔核对平台账单。

### 第二版行为分析和完整性

1. 先运行 [LiveIntegrity.sql](../Tools/LiveIntegrity.sql)。客户端在最后一个 session_end 附预计行数、总份数和配置金币。audit 检查请求减拒绝、入队、终态、队列溢出及序列化错误。Dashboard 复核序号连续性、重复行、缺首尾、逐礼物汇总与金额。平台重试单列，不重复计费。open_or_missing_end 包括尚未结束、查询边界截断和强杀。按需用 SELECT * FROM checked WHERE status <> 'ok' 替换最后一段定位连接。完全没上传的整场无法由客户端自证，金额只做游戏内对账。
2. 再运行 [GiftBehaviour.sql](../Tools/GiftBehaviour.sql)，默认七天内序号完整且本地对账通过的新版正式连接。以下查询分别替换最后的 SELECT。分析行继续使用 gift_analysis，除完成和连接级汇总外，部分指标在每局结束时输出。换礼物的方向按送礼时的 TT 名展示。
3. [HostRetention.sql](../Tools/HostRetention.sql) 使用北京时间已结束的自然日，按观察窗内首次连接、首次开局分别建组。账号和平台 play_id 各自去重，不能相加。仅首次日期加 N 已过去才纳入第 N 日留存。round_start 行中 reconnect_pct1 要求次日新认证并开局，pct1 也包含跨午夜连接内开新局。未核实跨场稳定性的 play_proxy 只作回访参考。

#### 礼物完成、未生效与消费变化

- delivery 以每个观众首次同款独立订单为基准。单次多份以及两秒内连击的所有份数必须正常完成，完成后再独立送同款才算复购。observed 和 repeat60 使用满 60 秒的统一观察期。完成指游戏逻辑完成，无法证明观众实际看完。分发使用该款入队顺序，并发效果在可用时按实例匹配。狼用退场、骰子用最后一只羊跑完、转盘用结算、香蕉皮用最后一个实体消失。切换礼物不会把同款后续复购记成连击。
- 总份数等于 finished + failed + cancelled + overwritten + pending + active。结束时未开始、开始后仍未完成、运行失败、被覆盖和中断分开。香蕉皮部分覆盖也标记该份被覆盖，旧 replaced_peels 数的是单个实体。完成后直接羊数变化为零的份数是 unchanged。它不代表视觉无效。合并播放且有羊数变化的多份礼物计 grouped，不按每份猜测效果。昼夜、场景类不按加减羊判断。计分以实际变化为准。
- follow 对已知观众的独立订单首次触发做前后各 10 秒比较。开局前十秒不选样，后窗不重叠，同一时刻只选首个触发，排除触发者与匿名观众，提前结束的窗口单列。对比的是其他观众配置金币，不能直接解释为因果增量。
- counter 取每个反制窗口内第一笔有效反向订单，忽略同一人及续送。rank 取加羊榜和减羊榜前三被超越后 30 秒内该观众的第一笔独立购买。同一榜上再次被超越会截断前一窗口。分母排除提前结束的观察。

```sql
SELECT gift,x:reply::STRING counter_gift,SUM(x:n::INT) first_replies
FROM items WHERE metric='counter' GROUP BY 1,2 ORDER BY 3 DESC
```

```sql
SELECT gift,x:board::INT board,SUM(IFF(x:outcome::STRING='replied',x:n::INT,0)) responses,
       SUM(IFF(x:outcome::STRING='censored',0,x:n::INT)) eligible,
       ROUND(100*responses/NULLIF(eligible,0),2) response_pct
FROM items WHERE metric='rank' GROUP BY 1,2
```

#### 评论到付费

首次有效互动口令为 CATCH、RUN、ADD，分别对应 1、-1、0。仅含首次评论前未送过礼、身份可识别的观众。分组可按首购礼物名查看。去掉 gift 分组可算口令整体转化。

```sql
SELECT a.side,b.gift,a.eligible,COALESCE(b.buyers,0) buyers,
       ROUND(100*COALESCE(b.buyers,0)/NULLIF(a.eligible,0),2) conversion_pct
FROM (
 SELECT 1 side,SUM(x:catchEligible::INT) eligible FROM items WHERE metric='commenters'
 UNION ALL SELECT -1,SUM(x:runEligible::INT) FROM items WHERE metric='commenters'
 UNION ALL SELECT 0,SUM(x:addEligible::INT) FROM items WHERE metric='commenters'
) a LEFT JOIN (
 SELECT x:side::INT side,gift,SUM(x:users::INT) buyers FROM items WHERE metric='conversion' GROUP BY 1,2
) b ON a.side=b.side ORDER BY 1,2
```

#### 不同时长的收入、无礼退出和倒计时

pace 每局按扣除暂停后的分钟数分段，左闭右开，分界为 0、5、10、20、30、45、60、90。分母包括零付费时间。买家在每局、每档、每款、每个打断档内去重，不能直接跨档累加人数。breaks 记录倒计时回升或未通关跌破目标的次数，持续阻塞在满倒计时时不重复计，分档 3 表示至少三次。round_exit 保留精确次数、首次打断后时长和收入。查看退出结果时按 reason 和后续是否重开分层。

```sql
SELECT d.gift,t.minute_from,t.duration_s,COALESCE(p.coins,0) coins_in_band,
       ROUND(60*COALESCE(p.coins,0)/NULLIF(t.duration_s,0),2) coins_per_minute
FROM delivery d CROSS JOIN pace_time t LEFT JOIN pace p ON p.gift=d.gift AND p.minute_from=t.minute_from
ORDER BY 1,2
```

```sql
SELECT LEAST(3,x:breaks::INT) interruptions,x:result::STRING result,COUNT(*) rounds,
       SUM(x:after_break_coins::INT) after_coins,SUM(x:after_break_s::FLOAT) after_seconds,
       ROUND(60*after_coins/NULLIF(after_seconds,0),2) after_coins_per_minute
FROM items WHERE metric='round_exit' GROUP BY 1,2
```

connection_gap 从认证或最后一次收礼算到下一次送礼或连接结束，单位为秒。分界为 0、30、60、120、300、600。每条间隔只有一个终点。以下是该档结束的间隔中以退出终止的比例，不能直接当作等满该时长的所有主播退出风险。silence 为局内版本，排除暂停，区分下一次购买和本局结束。

```sql
SELECT x:band::INT lower_s,SUM(x:gifts::INT) next_gifts,SUM(x:exits::INT) ended,
       SUM(IFF(reason='quit',x:exits::INT,0)) app_quits,
       ROUND(100*app_quits/NULLIF(ended+next_gifts,0),2) quit_pct
FROM items WHERE metric='connection_gap' GROUP BY 1 ORDER BY 1
```

#### 开局漏斗

认证 connected → 主菜单 enter_setup → 设置页开始 start_click → 地图确认 map_confirm → 场景就绪 scene_loaded → 开局 started。另记 map_back、abandoned、missing_scene、start_failed。page 记录页面切换和停留时间。click_s 含选图时间，load_s 从地图确认到开局。观察中途接入或重开可能没有前序点击，单独看缺少 load_s 的开局。查看流失时保留未开局连接。

```sql
SELECT IFF(k='connected','connected',d:stage::STRING) stage,COUNT(DISTINCT sid) sessions,
       COUNT(*) events,MEDIAN(d:load_s::FLOAT) median_load_s,
       PERCENTILE_CONT(0.9) WITHIN GROUP (ORDER BY d:load_s::FLOAT) p90_load_s
FROM v JOIN valid USING(sid) WHERE k IN ('connected','funnel') GROUP BY 1
```

### 按 TT 礼物名分析收入、复购和实际效果

在 Unity Analytics SQL Data Explorer 使用 [GiftAnalytics.sql](../Tools/GiftAnalytics.sql)。默认按 TT 礼物名汇总最近七天首尾齐全、序号完整且包含新字段的正式连接。旧版本、跨边界或中途强杀的场次不计入，可能低估异常退出。房间数只对提供 room_key 的连接去重。金额为送礼成功入队时的配置金币，未扣平台分成。观众按连接去重，同一人跨连接会重复计入。所有新增记录复用 live_metrics，kind 为 gift_analysis，data.items 为分批数组，按 metric 区分。客户端不上传观众 ID、头像、昵称或原始互动编号到这些分析行。

- time 按实际对局时间记录难度、开局穿戴皮肤编号、昼夜、目标和胜利倒计时。切换维度时结算上一段。day 为 Catch，night 为 Chase，视频和小游戏沿用当时的昼夜。暂停 paused 与局外 outside 的送礼单列，不计入游玩时长和每小时收入。倒计时与昼夜重叠。income 按相同维度和收到请求时的实际羊数聚合，每个组保留请求数、份数、金币。目标达成后进度可超过 100%。
- effect 的 gained 和 lost 为实际加羊、减羊的正数，hits 为尝试变更次数，zero_delta 为尝试但实际为零的次数。用上下限裁剪后的直接变化，不把玩家后来捉羊、受袭或间接场景影响计入。不同效果可以并行，同一份礼物可以多次改变羊数，也可能一次都没有。旧 points 字段保留兼容。
- 反制按同款队列中每笔独立购买第一份的 Started 信号开窗，十秒内另一名可识别观众独立送出相反方向的礼物算一次 responded。加羊对减羊，白天对黑夜，其他中性礼物不参与。同一回击可能覆盖多个重叠窗口，每个窗口最多命中一次。未命中且观察满十秒计 unanswered，提前结束计 censored 并从分母排除。统计的是时间关联，无法推断回击意图。
- request 按平台单次推送份数统计请求数量，含匿名。order 按识别的同款连送总份数和请求数统计独立购买数，首份也计入该笔。可跨分钟和对局，换款或超过 2 秒结束。缺失观众标识的请求不参与连送与买家分析。
- concentration、tier、interval 和 wait 在连接结束汇总。Top1 和 Top3 为每连接每款的前三位已识别送礼者中第一位及前三位合计份数。总表按已识别份数加权，不跨连接追踪个人。未知份数另列。消费档位按该观众整次连接全部礼物的配置金币合计划分，1–9、10–99、100–499、500–999、1000–2999、3000 以上，零价另列。
- interval 从第一次独立入队到第二次同款独立入队。wait 从第一次入队到首份 Started，沿用每款礼物现有信号和同款 FIFO 估计，未开始为 not_started。时长分档单位秒，左闭右开。before_start 表示首次复购发生在展示前，after_start 表示展示后又复购过，两者可重叠。repeat_60 仅统计展示后有完整 60 秒观察时间的观众中，60 秒内再次独立送出同款的人数。不同等待组的观众构成可能不同，不能直接解释为因果。

下面各段可分别替换 GiftAnalytics.sql 最后的 SELECT，保留全部 WITH 定义。

按难度、皮肤、昼夜和倒计时比较。无送礼时间也计入分母，同一维度下所有礼物共享时长。不要跨维度累加收入。

```sql
SELECT * FROM rates ORDER BY dimension,label,coins DESC
```

送礼时的羊数和进度。

```sql
SELECT gift,x:period::STRING daypart,x:countdown::BOOLEAN in_countdown,
       x:sheep::INT sheep,x:goal::INT goal,ROUND(100*x:sheep::INT/NULLIF(x:goal::INT,0),2) progress_pct,
       SUM(x:requests::INT) requests,SUM(x:units::INT) units,SUM(x:coins::INT) coins
FROM items WHERE metric='income' GROUP BY 1,2,3,4,5,6 ORDER BY 1,6
```

观众消费档位。每档的金币仅计该款贡献。

```sql
SELECT gift,x:tier::STRING tier,SUM(x:buyers::INT) buyers,SUM(x:orders::INT) orders,
       SUM(x:units::INT) units,SUM(x:coins::INT) coins,SUM(x:repeats::INT) repeat_buyers
FROM items WHERE metric='tier' GROUP BY 1,2 ORDER BY 1,2
```

单次赠送份数和连送组合。request 行显示每种份数出现的次数，order 行同时显示每笔包含的请求数。

```sql
SELECT gift,metric,x:units::INT units_per_group,IFF(metric='order',x:requests::INT,1) requests_per_group,
       SUM(IFF(metric='order',x:orders::INT,x:requests::INT)) groups_count
FROM items WHERE metric IN ('request','order') GROUP BY 1,2,3,4 ORDER BY 1,2,3,4
```

首购至首次复购间隔分布及分档平均秒数。

```sql
SELECT gift,x:band::STRING band,SUM(x:buyers::INT) repeat_buyers,
       SUM(x:seconds::FLOAT)/NULLIF(SUM(x:buyers::INT),0) mean_seconds
FROM items WHERE metric='interval' GROUP BY 1,2
```

等待与复购。推荐同时查看固定观察期分母和比率。

```sql
SELECT gift,x:band::STRING band,SUM(x:buyers::INT) buyers,SUM(x:repeats::INT) repeats,
       SUM(x:before_start::INT) before_start,SUM(x:after_start::INT) after_start,
       SUM(x:eligible_60::INT) eligible,SUM(x:repeat_60::INT) within_60,
       ROUND(100*SUM(x:repeat_60::INT)/NULLIF(SUM(x:eligible_60::INT),0),2) repeat_60_pct
FROM items WHERE metric='wait' GROUP BY 1,2
```

### 分礼物首购、复购和换款

复用 live_metrics，客户端按连接记录成功入队且经互动编号去重的付费请求。按每分钟、对局边界、连接结束输出增量，跨窗口求和。身份只在连接内存中去重，换局不清零，重连或重新开启统计会重新计算。观众标识和订单编号均不写入新事件。缺失标识不按昵称拼接。没有平台连击结束标志，按客户端收到命令的时间估算，不能当平台结算订单。即使效果未完成，已成功入队的购买也会保留。

gift_purchase 每款一行，gift_name 为 TT 名称，key 兼容旧指令。Health Potion（加羊转盘）和 Pull Rod（减羊转盘）独立计数。

|字段|增量含义|
|---|---|
|first_buyers / entry_buyers|观众首次送这款 / 观众本连接的第一款，前者是同款复购率分母。原 first_gift 只记整次连接首礼|
|repeat_buyers / repeat_orders|第二次独立送该款时人数加一，后续每次独立送该款都增加次数。A→B→A 的返回同时是 A 的复购和 B→A 换款|
|combo_seconds / combo_requests|同一观众上一笔同款且间隔不超过 2 秒（含）归为续送。以最后一笔滚动，其他观众不打断。换款立即结束原连击|
|combo_buyers / combo_extra_copies / multi_requests|发生单笔多份或续送的人数、连击额外份数、单笔多份请求数。首笔 3 份再续送 2 份为首购 1、连击额外 4、复购 0|
|switch_out / switch_in / switch_buyers|从该款切出次数、切入次数、曾从该款切出的观众数。与复购可重叠|
|unknown_requests / unknown_copies|无观众标识请求数和份数，仅计总量。按款核对 queued = first_buyers + repeat_orders + combo_extra_copies + unknown_copies|

gift_switch 按有向礼物对输出 from_name、to_name、from_key、to_key 和 transitions。按方向求和为切换次数，同一个人可多次切换。以 TT 名显示，没有 TT 名的历史隐藏款回退到效果显示名。两个转盘以前的单人样本仅有 5 和 4 次，不能拿零次重复当总体复购率。

以下只保留最近七天内观测到首尾且序号完整的连接，避免只计入复购漏掉首购。分母按观众与连接组合去重，不跨场追踪。零送礼的款没有分母。旧版缺数据不填零。

```sql
WITH raw AS (
  SELECT event_json:report_id::STRING AS sid,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events WHERE event_name='live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
), v AS (
  SELECT sid,m:seq::INT AS n,m:kind::STRING AS k,m:data AS d
  FROM raw WHERE m:is_test::BOOLEAN=FALSE
  QUALIFY ROW_NUMBER() OVER (PARTITION BY sid,m:seq::INT ORDER BY m:kind::STRING)=1
), complete AS (
  SELECT sid FROM v GROUP BY sid
  HAVING COUNT_IF(k='connected')=1 AND COUNT_IF(k='session_end')=1
     AND MIN(n)=1 AND COUNT(*)=MAX(n)
)
SELECT d:gift_name::STRING AS gift,
       SUM(d:entry_buyers::INT) AS entry_buyers,
       SUM(d:first_buyers::INT) AS buyers,
       SUM(d:combo_buyers::INT) AS combo_buyers,
       SUM(d:combo_extra_copies::INT) AS combo_extra,
       SUM(d:repeat_buyers::INT) AS repeat_buyers,
       SUM(d:repeat_orders::INT) AS repeats,
       ROUND(100*SUM(d:repeat_buyers::INT)/NULLIF(SUM(d:first_buyers::INT),0),2) AS repeat_pct,
       SUM(d:switch_buyers::INT) AS switched_away,
       SUM(d:unknown_copies::INT) AS unattributed
FROM v JOIN complete USING(sid) WHERE k='gift_purchase'
GROUP BY 1 ORDER BY buyers DESC
```

统计超时构成时沿用上面的 WITH 部分，替换最后的 SELECT。按同一礼物 FIFO 匹配首次达到 60 秒的未开始份数（沿用约 1 秒分桶）。overdue_combo 仅包含连击追加的份数，overdue_unknown 是观众标识缺失的份数。可观察哪些礼物在排队，无法据此证明哪笔请求导致拥堵。旧版本缺少字段的行排除。

```sql
SELECT d:gift_name::STRING AS gift, SUM(d:overdue::INT) AS delayed,
       SUM(d:overdue_combo::INT) AS delayed_combo,
       SUM(d:overdue_unknown::INT) AS delayed_unknown,
       ROUND(100*SUM(d:overdue_combo::INT)/NULLIF(SUM(d:overdue::INT),0),2) AS combo_pct
FROM v JOIN complete USING(sid)
WHERE k='gift' AND d:overdue_combo IS NOT NULL
GROUP BY 1 ORDER BY delayed DESC
```

重开分析按 sid 和 round 顺序关联。round_end.trigger 区分 end_round、settlement、return_menu、return_setup、reload_game、scene_change、round_reset、round_replaced 和连接关闭来源。round_start 记录 previous_trigger、via_setup、replay_s、difficulty_changed、goal_changed、map_changed。地图可能随机切换。只对有上一局的记录比较配置。实际游玩时间用 hunter_s + prey_s，暂停另计。短时重开不能证明试播。

session_end 保留 reason，trigger 进一步区分 quit_button（游戏内确认）、application_quit（其他应用退出回调）、platform_disconnect（附数值 platform_code）、connection_lost 和 destroyed 等。last_trigger 和 after_round_s 关联最后一局。平台断开不一定代表下播，强杀也可能缺少结束事件。

查询换款流向时沿用上面的 WITH 部分，替换最后的 SELECT。

```sql
SELECT COALESCE(d:from_name::STRING,d:from_key::STRING) AS source_gift,
       COALESCE(d:to_name::STRING,d:to_key::STRING) AS target_gift,
       SUM(d:transitions::INT) AS switches
FROM v JOIN complete USING(sid) WHERE k='gift_switch'
GROUP BY 1,2 ORDER BY switches DESC
```

### 查询最近七天的直播记录

```sql
WITH live AS (
  SELECT event_timestamp, event_json:report_id::STRING AS session_key,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events
  WHERE event_name = 'live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
)
SELECT event_timestamp, session_key, m:seq::INT AS seq,
       m:round::INT AS round_no, m:kind::STRING AS kind, m:data AS details
FROM live
WHERE m:is_test::BOOLEAN = FALSE
ORDER BY event_timestamp DESC, session_key, seq DESC
LIMIT 1000
```

### 主播行为和互动指标

以下字段复用 live_metrics 的 metrics_json。关联键为 report_id，连接内按 seq 排序。分析新版本时先检查 connected 的 version 是否存在。关闭分享不再采集，重新开启会从当时重新计时。开局或礼物可能发生在认证之前，因此这里衡量的是可观测区间内的首次行为。

| kind | 口径 |
| --- | --- |
| connected / settings | version 为游戏版本，language 为游戏当前界面语言，不能推断国籍。settings 在认证后记录初值，设置变动后合并上报，开局和关闭前补报。quality 为画质序号，goal 为目标羊数，outfit 为已装备的牧羊女服装编号，master、music、effects 为百分比。 |
| round_start | 第 1 局的 launch_s、connected_s 分别从连接流程开始、认证成功计时。后续局 previous_result 和 replay_s 记录上一局结果与两局之间的秒数。source 为 next_round 表示直接点击下一局，start 表示常规开局，observed 表示开始统计时已在局内。统计首次开局耗时要剔除 observed，统计直接续局率只计 next_round，分母为有结果且未中断的对局。 |
| guide / controls | 每局开场目标提示记 start，自然播完记 completed，演出、结算等提前结束记 interrupted。没有主动跳过按钮。操作说明面板若打开或关闭，记录 opened。不可将其视为完成互动教程。 |
| first_gift | 本连接第一笔通过校验并入队的付费指令。key 为礼物，connected_s 从认证成功计时，round_s 从本局开始计时，局外为空。计算首礼时间时同时报告有礼连接占比。 |
| audience | 每分钟及结束时的**连接累计值**，只取最后一条。gift_copies 为已入队份数，gift_senders 为去重送礼人数，gift_coins 为按配置折算的金币，unpriced_copies 为缺价份数。catch_count、run_count、add_count 按通过校验且接收成功的口令数量累计，catch_users、run_users、add_users 按口令去重，command_users 为三个口令合并去重人数。likes 为点赞数量。观众标识只在内存中去重。标识缺失的数量分别计入 missing_sender_copies、missing_commenter_count，不进入人数。 |
| gift | coins 和 unpriced 是本窗口已入队金币及缺价份数，可按 key 求和。价格来自游戏礼物配置，没有平台实际钻石或结算收入。samples 统计同局内单份开始、正常结束且同类没有重叠的样本。平均羊数变化为 SUM(score_after_sum - score_before_sum) / SUM(samples)。side_changes 为起止身份不同的样本数。期间可能存在其他礼物、自然得失和玩家操作，不能据此推断因果。 |
| session_end | screen 为最后观察到的界面，phase 为最后观察到的游戏阶段。结合 reason 区分主动退出和连接中断。进程被杀可能没有结束事件。 |

### 按连接查看互动与首局转化

下例只统计已认证且有完整结束记录的连接。用同一批连接的金币合计乘 3600 再除以连接秒数合计，得到每连接小时的配置金币。缺失 audience 应保留为空。按主播汇总时，同一个观众可能出现在不同连接中，人数不可跨连接直接相加当作独立人数。

```sql
WITH live AS (
  SELECT event_json:report_id::STRING AS sid,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events WHERE event_name = 'live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
), valid AS (
  SELECT sid, m:seq::INT AS seq, m:kind::STRING AS kind, m:data AS d, m:round::INT AS rnd
  FROM live WHERE m:is_test::BOOLEAN = FALSE
), audience AS (
  SELECT sid, d FROM valid WHERE kind='audience'
  QUALIFY ROW_NUMBER() OVER (PARTITION BY sid ORDER BY seq DESC)=1
), summary AS (
  SELECT sid, MAX(IFF(kind='connected',d:host_key::STRING,NULL)) AS host_key,
    MAX(IFF(kind='connected',d:version::STRING,NULL)) AS version,
    MAX(IFF(kind='connected',d:language::STRING,NULL)) AS lang,
    MAX(IFF(kind='session_end',d:connected_s::FLOAT,NULL)) AS seconds_connected,
    MAX(IFF(kind='round_start' AND rnd=1 AND d:source::STRING!='observed',d:connected_s::FLOAT,NULL)) AS first_round_s,
    MAX(IFF(kind='first_gift',d:connected_s::FLOAT,NULL)) AS first_gift_s,
    COUNT(DISTINCT IFF(kind='round_start',rnd,NULL)) AS rounds_started
  FROM valid GROUP BY sid
)
SELECT s.*, a.d:gift_senders::INT AS senders, a.d:gift_coins::INT AS coins,
       a.d:command_users::INT AS command_users, a.d:likes::INT AS likes
FROM summary s LEFT JOIN audience a ON s.sid=a.sid
WHERE s.version IS NOT NULL AND s.seconds_connected > 0
```

### 按主播统计有开局的连接

先用同一主播两次独立开播、再换主播开播，确认前两次 host_key 相同且第三次不同。若 play_id 随场变化，只能按平台标识统计。历史版本、缺失 connected 和测试数据不进入分母。重连、重新打开分享都可能产生新连接。

```sql
WITH live AS (
  SELECT event_json:report_id::STRING AS sid,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events WHERE event_name = 'live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
), sessions AS (
  SELECT sid, MAX(IFF(m:kind::STRING='connected',m:data:host_key::STRING,NULL)) AS host_key,
         COUNT(DISTINCT IFF(m:kind::STRING='round_start',m:round::INT,NULL)) AS rounds
  FROM live WHERE m:is_test::BOOLEAN = FALSE GROUP BY sid
)
SELECT host_key, COUNT(*) AS connections, SUM(IFF(rounds>0,1,0)) AS played_connections,
       SUM(rounds) AS rounds_started
FROM sessions WHERE host_key IS NOT NULL GROUP BY host_key ORDER BY rounds_started DESC
```

### 主播资料与跨日开局

认证成功时从 `payload.user_info` 读取 nickname、avatar_url、region。分享开启时 connected.data 增加 host_info_present（资料对象存在）、host_has_avatar（有非空头像地址）、host_region（两位大写地区码，缺失或格式不符为空）、host_nickname（去除首尾空白后的主播昵称，缺失或空白时为 null）。没有资料仍可认证。旧版缺失这些列，不计作确认没有资料。

`host_avatar_url` 只取认证响应中的主播头像 HTTPS 链接，去掉查询参数和片段，拒绝带用户凭据或缺少路径的地址。缺失或不符合条件时为 null。依赖签名的链接可能无法打开。该字段不包含图片文件，也不使用送礼观众的 trigger_avatar_url。主播头像链接与昵称一样可识别个人，需纳入发布前的隐私审查。

在 SQL Data Explorer 解析 metrics_json 后，用 `m:data:host_nickname::STRING` 读取昵称。旧记录无法回填。新增三个字段如下。

| connected.data | 来源 |
| --- | --- |
| game_id | 本次成功认证所用的游戏 ID，按字符串保存。 |
| host_user_key | 优先读取 payload.user_info.user_id，其次 payload.user_id。使用游戏 ID 与 user 域生成摘要。 |
| room_key | 依次读取 payload.room_id、payload.room_info.room_id、payload.user_info.room_id。使用游戏 ID 与 room 域生成摘要。 |

两个标识也兼容 userId、roomId，支持字符串和整数。上述路径尚需实机验证。没有明确标识则返回 null，不从昵称、头像、观众信息、play_id 或 session_id 推断。host_key 仍沿用 play_id 的旧口径。摘要仍可关联。先在同主播重连、同主播再次开播和更换主播三个场景核实标识稳定性。不要将直播间数量直接视作开播次数。

用以下查询检查新版各字段的覆盖率。

```sql
WITH live AS (
  SELECT TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m FROM events
  WHERE event_name='live_metrics' AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
)
SELECT m:data:game_id::STRING AS game_id, COUNT(*) AS connections,
       COUNT(m:data:host_user_key::STRING) AS with_user,
       COUNT(m:data:room_key::STRING) AS with_room,
       COUNT(m:data:host_nickname::STRING) AS with_name,
       COUNT(m:data:host_region::STRING) AS with_region,
       COUNT(m:data:host_avatar_url::STRING) AS with_avatar
FROM live WHERE m:is_test::BOOLEAN=FALSE AND m:kind::STRING='connected'
  AND m:data:game_id::STRING IS NOT NULL GROUP BY 1
```

以下用北京时间最近 30 个完整自然日，按实际开局日去重。每个标识的次日再开率为次日也开局的天数除以已有完整次日可观察的开局天数。排除 observed，避免关闭后重开分享时把进行中的局计为新局。跨日开局只代表游戏使用，同一次长直播可能跨午夜。没有真实开播边界和稳定账号验证前，不能认定为平台复播率。下方分组阈值仅用于初步分析。

```sql
WITH bounds AS (
  SELECT TO_DATE(CONVERT_TIMEZONE('Asia/Shanghai',CURRENT_TIMESTAMP())) AS today
), raw AS (
  SELECT event_json:report_id::STRING AS sid,
         event_timestamp AS ts,TO_DATE(DATEADD(hour,8,event_timestamp)) AS dt,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events CROSS JOIN bounds
  WHERE event_name='live_metrics'
    AND event_timestamp >= DATEADD(hour,-8,DATEADD(day,-31,today)::TIMESTAMP_NTZ)
    AND event_timestamp < DATEADD(hour,-8,today::TIMESTAMP_NTZ)
), valid AS (
  SELECT sid,ts,dt,m:kind::STRING AS kind,m:data AS d,m:round::INT AS rnd
  FROM raw WHERE m:is_test::BOOLEAN=FALSE
), hosts AS (
  SELECT sid,ts,d:host_key::STRING AS hk,d:host_region::STRING AS region,
         d:host_nickname::STRING AS nickname,d:host_avatar_url::STRING AS avatar_url
  FROM valid WHERE kind='connected' AND d:host_key::STRING IS NOT NULL
  QUALIFY ROW_NUMBER() OVER (PARTITION BY sid ORDER BY ts DESC)=1
), latest AS (
  SELECT hk,nickname,region,avatar_url FROM hosts
  QUALIFY ROW_NUMBER() OVER (PARTITION BY hk ORDER BY ts DESC,sid)=1
), gifts AS (
  SELECT sid,rnd,SUM(d:queued::INT) AS copies
  FROM valid WHERE kind='gift' GROUP BY sid,rnd
), daily AS (
  SELECT hk,dt,COUNT(DISTINCT sid,rnd) AS games,
         MAX(IFF(copies>0,1,0)) AS gifted
  FROM valid JOIN hosts USING(sid) LEFT JOIN gifts USING(sid,rnd) CROSS JOIN bounds
  WHERE kind='round_start' AND d:source::STRING IN ('start','next_round')
    AND dt>=DATEADD(day,-30,today)
  GROUP BY hk,dt
), activity AS (
  SELECT *,LEAD(dt) OVER(PARTITION BY hk ORDER BY dt) AS next_dt FROM daily
)
SELECT hk,MAX(nickname) AS host_nickname,MAX(region) AS latest_region,COUNT(*) AS active_days,SUM(games) AS games,
       MAX(avatar_url) AS host_avatar_url,
       SUM(gifted) AS days_with_gifted_rounds,
       CASE WHEN COUNT(*)=1 THEN 'single_day' WHEN COUNT(*)<7 THEN 'occasional'
            ELSE 'frequent' END AS activity_type,
       SUM(IFF(dt<DATEADD(day,-1,today),1,0)) AS eligible_days,
       SUM(IFF(next_dt=DATEADD(day,1,dt),1,0)) AS returning_days,
       ROUND(100.0*returning_days/NULLIF(eligible_days,0),1) AS next_day_pct
FROM activity JOIN latest USING(hk) CROSS JOIN bounds GROUP BY hk ORDER BY active_days DESC,games DESC
```

### 排查集中送礼与骰子堵塞

沿用 live_metrics 的 gift 行。按连接、礼物和上报窗口统计，每分钟、对局边界和断开时刷新。旧版缺字段保留为空。以下字段只描述本机收到的命令，无法还原平台连击编号或区分平台合并推送。

| 字段 | 口径 |
| --- | --- |
| request_count / max_combo | 去重后成功入队的付费请求数 / 最大单笔份数。跨窗口分别求和、取最大。 |
| peak_1s / peak_10s | 同种礼物在任意连续 1 秒 / 10 秒内的最大入队份数。按每次入队向前回看，左开右闭，允许跨窗口。峰值归在最后一笔所在窗口，不能相加。 |
| unique_senders / max_sender_copies | 窗口内该礼物的去重送礼人数 / 单个观众累计最多份数。观众标识只在内存中统计，缺失标识的请求只进入请求数、份数和峰值。跨窗口不能直接相加。 |
| blocked_seconds | 有待派发份数时，因场地、控制效果冲突、独占预约或礼物视频等阻挡的估计秒数。排除暂停、结算、资源加载及普通队列限额。 |
| dice_full_seconds | 骰子同侧两个播放位都被占用导致等待的估计秒数。与 blocked_seconds 分开，每种礼物每帧最多计一次，重试期间沿用最近检查结果。 |

优先看超时行之前的入队峰值和待派发量。若 max_combo 小而 max_sender_copies 大，说明同一观众分多次送礼。若峰值大、参与观众多，需再看单人份数占比。不能仅凭超时证明连送。

```sql
WITH live AS (
  SELECT event_timestamp AS ts,event_json:report_id::STRING AS sid,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events WHERE event_name='live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
), dice AS (
  SELECT sid,ts,m:seq::INT AS seq,m:data AS d,m:data:key::STRING AS gift
  FROM live WHERE m:is_test::BOOLEAN=FALSE AND m:kind::STRING='gift'
    AND m:data:key::STRING IN ('LightDice','DarkDice')
    AND m:data:request_count IS NOT NULL
)
SELECT sid,ts,seq,gift,d:queued::INT AS queued,d:request_count::INT AS requests,
       d:max_combo::INT AS max_combo,d:peak_1s::INT AS peak_1s,d:peak_10s::INT AS peak_10s,
       d:unique_senders::INT AS senders,d:max_sender_copies::INT AS top_sender_copies,
       d:blocked_seconds::FLOAT AS blocked_s,d:dice_full_seconds::FLOAT AS full_s,
       d:started::INT AS started,d:pending::INT AS pending,d:overdue::INT AS overdue
FROM dice
QUALIFY MAX(d:overdue::INT) OVER (PARTITION BY sid,gift)>0
ORDER BY sid,gift,seq
```

### 找出收到后未完整生效的礼物

```sql
WITH live AS (
  SELECT event_json:report_id::STRING AS session_key,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) AS m
  FROM events
  WHERE event_name = 'live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
)
SELECT session_key, m:data:key::STRING AS gift,
       SUM(m:data:received::NUMBER) AS received,
       SUM(m:data:started::NUMBER) AS started,
       SUM(m:data:finished::NUMBER) AS finished,
       SUM(m:data:failed::NUMBER) AS failed,
       SUM(m:data:interrupted::NUMBER) AS interrupted,
       SUM(m:data:overdue::NUMBER) AS overdue,
       SUM(m:data:duplicates::NUMBER) AS retries,
       MAX(m:data:max_wait_ms::FLOAT) AS max_wait_ms
FROM live
WHERE m:is_test::BOOLEAN = FALSE AND m:kind::STRING = 'gift'
GROUP BY 1,2
HAVING received <> finished OR failed > 0 OR overdue > 0 OR retries > 0
ORDER BY overdue DESC, failed DESC
```

最近七天内仍在线的场次及跨日期边界的场次会有未结算差额。用 session_end 确认是否已经断开。测试时将 FALSE 改为 TRUE。隔离工程把 Tools/LiveMetricsCheck.cs 放在 Assets 下，执行 -executeMethod LiveMetricsCheck.Run 可离线验证，默认不发送数据。
