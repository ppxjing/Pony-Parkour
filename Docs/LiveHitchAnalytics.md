# Hunter or Prey 直播卡顿

[事件管理器](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/events) · [SQL Data Explorer](https://cloud.unity.com/organizations/33264422658385/projects/554f7e69-5bfd-440a-97e4-dd00b0409ee3/environments/8a51b7d0-a69b-4e24-b820-1f265baa2491/analytics/v2/sql-data-explorer)

项目按儿童应用创建。从 LIVE Studio 启动时默认分享连接诊断，认证成功后记录性能和玩法，可在首页设置关闭。拒绝后不启动诊断。自定义事件只用预设礼物名、枚举和数值，不传观众昵称、头像、账号、聊天、鉴权信息。Unity SDK 自带会话、设备和匿名用户数据，发布前应核对目标地区的告知和同意要求。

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
| connected / session_end | 认证耗时、连接持续时间和结束原因。区分参数缺失、连接失败、认证拒绝或超时、平台断开、连接丢失、正常退出。连接时长不等于实际开播时长。 |
| health | 每 60 秒及断开前汇总。fps 为帧数除以墙钟秒数，min_fps 为最长帧耗时的倒数，slow_frames 为超过 50 ms 的帧数。fps_delta 相对第一个完整窗口，growth_mb 相对连接成功时 Unity 已分配内存。含队列与场上羊数峰值。requests、duplicates、rejected 覆盖平台互动命令，含评论和点赞。 |
| errors | Unity Error、Assert、Exception 次数，视频错误或停滞次数，礼物预加载失败重试次数。只传计数。 |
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
