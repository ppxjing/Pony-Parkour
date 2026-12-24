# 达标倒计时与送礼

在 Unity SQL Data Explorer 运行 [CountdownAnalytics.sql](../Tools/CountdownAnalytics.sql)。沿用 live_metrics 的 gift_analysis.items。只统计已开启分享、序号完整且已结束的连接，不要求对局通关。以 sid、round、attempt 关联同一局的第几次达标。历史版本缺少 stage，无法回填。

## 比较方法

同一局必须同时有普通游玩和可见倒计时时间，避免只筛最终通关的局。按阶段分别汇总 income.units 和 income.coins，除以 time.seconds 的合计再乘 60。没有礼物的时间也计入。结果是按时间加权的速率，10 秒内送 1 份相当于每分钟 6 份。金币取配置值，连击按份数统计。

|stage|含义|
|---|---|
|normal|本局首次观测到达标前|
|held|已达标但界面暂未展示倒计时，例如演出、礼物队列阻塞|
|visible|HUD 满足倒计时显示条件，含收到礼物后到本帧界面更新前的时间|
|recovery|曾达标后跌回目标以下，尚未再次达标|
|paused / outside|暂停或局外，默认查询排除|

收入按付费请求入队时归类，触发达标的礼物可能在达标前就已入队。direction 为 1 加羊、-1 减羊、2 白天、-2 黑夜、0 其他，沿用游戏配置方向。比较双方时共用同一段时长。按款分析使用 gift_name，不要把时间行与多款礼物直接连接再累加秒数。

## 还原过程

goal_clock 的 round_s 是从本局开始观测起的秒数（含暂停）。同一时刻的记录按事件 seq 和数组下标排序。sheep 和 goal 为记录时的羊数和目标，remaining_s 是当时剩余秒数。

- reach 首次或再次达标，attempt 加一。observed 表示开始观测时已经在倒计时中，无法确认实际首次达标时间。
- show / hide 表示达标期间显示条件的变化。一次达标允许反复展示。drop、clear 和 stop 直接结束该次达标，不要求额外的 hide。
- reset 记录计时器从较低值回满，previous_s 为重置前剩余时间。只有付费礼物入队直接导致重置时才填 gift_name。阻塞连续维持满秒不重复计数。礼物数量和金币只从 income 统计。
- drop 为羊数跌破目标，clear 为通关，stop 为达标期间其他结束。具体退出原因见 round_end.trigger。原有 pace.breaks 是按采样比较的汇总值，不要与 reset 或 drop 再次相加。

屏幕显示条件不能证明观众实际看到画面。倒计时会被送礼本身改变，速率差异不能单独证明倒计时导致消费增加。

隔离工程内将 Tools/CountdownMetricsCheck.cs 和 Tools/LiveMetricsCheck.cs 放入 Assets，运行 Unity 6000.3.23f1 的 -batchmode -executeMethod CountdownMetricsCheck.Run -quit。模拟事件仅发送给内存回调。
