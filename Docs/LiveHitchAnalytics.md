# Hunter or Prey 直播卡顿

[事件管理器](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/events) · [SQL Data Explorer](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/sql-data-explorer)

项目按儿童应用创建。从 LIVE Studio 启动时默认分享连接诊断，认证成功后记录主播资料、性能和玩法。拒绝后不启动诊断。自定义事件不传观众昵称、头像地址、账号、聊天、鉴权信息。Unity SDK 自带会话、设备和用户标识。发布前应核对分享开关是否可用、目标地区的告知和同意要求。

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

实际开始以场上效果、入场、加分动画或小游戏启动为准。命名、锤击按效果提交时完成。星星叠加在加速结束时一起完成。香蕉生成后等待踩中，未踩中清场计中断。积分字段 points 对推条、骰子、音乐盒是带方向的压力变化，对吸尘器是羊数变化，对抓娃娃是抓取结果，不跨类型相加。其他礼物以生效和完成份数评估。

max_wait_ms 取队列派发等待峰值，max_handler_ms 是同步调用耗时。max_start_wait_ms 按同类礼物先入先出、秒级分桶估计最久等待时间。多份合并或重排时只能按类型排查。超过 60 秒未生效累计一次 overdue，不会撤销该礼物。未完成的礼物可以跨局继续。中途关闭分享会清除未发送统计。未就绪时客户端最多暂存 256 条，长期离线和进程被杀都可能丢失记录。不能据此逐笔核对平台账单。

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

认证成功时从 `payload.user_info` 读取 nickname、avatar_url、region。分享开启时 connected.data 增加 host_info_present（资料对象存在）、host_has_avatar（有非空头像地址）、host_region（两位大写地区码，缺失或格式不符为空）、host_nickname（去除首尾空白后的主播昵称，缺失或空白时为 null）。头像地址只在连接内存中使用。没有资料仍可认证。旧版缺失这些列，不计作确认没有资料。

在 SQL Data Explorer 解析 metrics_json 后，用 `m:data:host_nickname::STRING` 读取昵称。昵称可能变化或重复，仍按 host_key 分组。旧记录无法回填昵称。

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
         d:host_nickname::STRING AS nickname
  FROM valid WHERE kind='connected' AND d:host_key::STRING IS NOT NULL
  QUALIFY ROW_NUMBER() OVER (PARTITION BY sid ORDER BY ts DESC)=1
), latest AS (
  SELECT hk,nickname,region FROM hosts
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
       SUM(gifted) AS days_with_gifted_rounds,
       CASE WHEN COUNT(*)=1 THEN 'single_day' WHEN COUNT(*)<7 THEN 'occasional'
            ELSE 'frequent' END AS activity_type,
       SUM(IFF(dt<DATEADD(day,-1,today),1,0)) AS eligible_days,
       SUM(IFF(next_dt=DATEADD(day,1,dt),1,0)) AS returning_days,
       ROUND(100.0*returning_days/NULLIF(eligible_days,0),1) AS next_day_pct
FROM activity JOIN latest USING(hk) CROSS JOIN bounds GROUP BY hk ORDER BY active_days DESC,games DESC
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
