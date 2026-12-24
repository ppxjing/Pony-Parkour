-- Unity SQL Data Explorer. Use only complete, non-test sessions with stage telemetry.
-- Pool actual seconds, including stages without gifts. Both sides share that denominator.
WITH raw AS (
  SELECT event_json:report_id::STRING sid, TRY_PARSE_JSON(event_json:metrics_json::STRING) m
  FROM events WHERE event_name='live_metrics' AND event_timestamp>=DATEADD(day,-7,CURRENT_TIMESTAMP())
), v AS (
  SELECT sid,m:seq::INT n,m:round::INT rnd,m:kind::STRING k,m:data d
  FROM raw WHERE m:is_test::BOOLEAN=FALSE
  QUALIFY ROW_NUMBER() OVER(PARTITION BY sid,m:seq::INT ORDER BY m:kind::STRING)=1
), complete AS (
  SELECT sid FROM v GROUP BY sid
  HAVING COUNT_IF(k='connected')=1 AND COUNT_IF(k='session_end')=1
    AND MIN(n)=1 AND COUNT(*)=MAX(n)
), items AS (
  SELECT sid,rnd,f.value x,f.value:metric::STRING metric,f.value:stage::STRING stage
  FROM v JOIN complete USING(sid), LATERAL FLATTEN(input=>v.d:items) f
  WHERE k='gift_analysis' AND rnd>0
), per_stage AS (
  SELECT sid,rnd,stage,
    SUM(IFF(metric='time',x:seconds::FLOAT,0)) secs,
    SUM(IFF(metric='income',x:units::INT,0)) units,
    SUM(IFF(metric='income',x:coins::INT,0)) coins,
    SUM(IFF(metric='income' AND x:direction::INT=1,x:coins::INT,0)) add_coins,
    SUM(IFF(metric='income' AND x:direction::INT=-1,x:coins::INT,0)) remove_coins
  FROM items WHERE stage IN ('normal','visible','held','recovery')
  GROUP BY 1,2,3
), paired AS (
  SELECT sid,rnd FROM per_stage GROUP BY 1,2
  HAVING COUNT_IF(stage='normal' AND secs>0)>0 AND COUNT_IF(stage='visible' AND secs>0)>0
)
SELECT stage,COUNT(*) rounds,ROUND(SUM(secs),2) seconds_observed,
  SUM(units) copies,SUM(coins) catalog_coins,
  ROUND(60*SUM(units)/NULLIF(SUM(secs),0),2) copies_per_minute,
  ROUND(60*SUM(coins)/NULLIF(SUM(secs),0),2) coins_per_minute,
  SUM(add_coins) gain_coins,SUM(remove_coins) loss_coins
FROM per_stage JOIN paired USING(sid,rnd) GROUP BY 1 ORDER BY 1

-- To inspect all attempts including interrupted rounds, replace the final SELECT with
-- SELECT sid,rnd,x:attempt::INT attempt,x:round_s::FLOAT t,x:action::STRING action_name,
--   x:sheep::INT sheep,x:goal::INT goal,x:previous_s::FLOAT old_seconds,
--   x:remaining_s::FLOAT remaining,x:gift_name::STRING gift
-- FROM items WHERE metric='goal_clock' ORDER BY sid,rnd,t
