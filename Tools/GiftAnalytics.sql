-- Unity Analytics SQL Data Explorer. Only complete connections with the new schema.
-- Each SELECT below can replace the last SELECT. Money is catalog coins.
WITH raw AS (
  SELECT event_json:report_id::STRING sid, TRY_PARSE_JSON(event_json:metrics_json::STRING) m
  FROM events WHERE event_name='live_metrics'
    AND event_timestamp >= DATEADD(day,-7,CURRENT_TIMESTAMP())
), v AS (
  SELECT sid,m:seq::INT n,m:kind::STRING k,m:data d
  FROM raw WHERE m:is_test::BOOLEAN=FALSE
  QUALIFY ROW_NUMBER() OVER (PARTITION BY sid,m:seq::INT ORDER BY m:kind::STRING)=1
), complete AS (
  SELECT sid,MAX(IFF(k='connected',d:room_key::STRING,NULL)) room_key
  FROM v GROUP BY sid
  HAVING COUNT_IF(k='connected')=1 AND COUNT_IF(k='session_end')=1
    AND COUNT_IF(k='gift_analysis')>0 AND MIN(n)=1 AND COUNT(*)=MAX(n)
), items AS (
  SELECT v.sid,c.room_key,f.value x,f.value:metric::STRING metric,f.value:gift_name::STRING gift
  FROM v JOIN complete c ON c.sid=v.sid, LATERAL FLATTEN(input=>v.d:items) f
  WHERE k='gift_analysis'
), purchase AS (
  SELECT d:gift_name::STRING gift,SUM(d:entry_buyers::INT) entry_buyers,
         SUM(d:first_buyers::INT) buyers,SUM(d:repeat_buyers::INT) repeats,
         SUM(d:combo_buyers::INT) combo_buyers,SUM(d:switch_buyers::INT) switched
  FROM v JOIN complete USING(sid) WHERE k='gift_purchase' GROUP BY 1
), summary AS (
  SELECT gift,COUNT(DISTINCT room_key) rooms,COUNT(*) sessions,
         SUM(x:units::INT) units,SUM(x:units::INT*x:price::INT) coins,
         SUM(x:unknown::INT) unknown_units,
         ROUND(100*SUM(x:top1::INT)/NULLIF(SUM(x:units::INT-x:unknown::INT),0),2) top1_pct,
         ROUND(100*SUM(x:top3::INT)/NULLIF(SUM(x:units::INT-x:unknown::INT),0),2) top3_pct
  FROM items WHERE metric='concentration' GROUP BY 1
), effects AS (
  SELECT gift,SUM(x:gained::INT) gained,SUM(x:lost::INT) lost,
         SUM(x:responded::INT+x:unanswered::INT) observed,SUM(x:censored::INT) censored,
         ROUND(100*SUM(x:responded::INT)/NULLIF(SUM(x:responded::INT+x:unanswered::INT),0),2) counter_pct
  FROM items WHERE metric='effect' GROUP BY 1
), dimensions AS (
  SELECT gift,metric,x:seconds::FLOAT elapsed,x:coins::INT coins,
         x:difficulty::STRING difficulty,x:outfit::STRING outfit,x:period::STRING daypart,
         IFF(x:countdown::BOOLEAN,'countdown','normal') stage
  FROM items WHERE metric IN ('income','time') AND x:period::STRING IN ('day','night')
), segments AS (
  SELECT gift,metric,elapsed,coins,'difficulty' dimension,difficulty label FROM dimensions
  UNION ALL SELECT gift,metric,elapsed,coins,'outfit',outfit FROM dimensions
  UNION ALL SELECT gift,metric,elapsed,coins,'daypart',daypart FROM dimensions
  UNION ALL SELECT gift,metric,elapsed,coins,'stage',stage FROM dimensions
), durations AS (
  SELECT dimension,label,SUM(elapsed) seconds_played FROM segments WHERE metric='time' GROUP BY 1,2
), income AS (
  SELECT dimension,label,gift,SUM(coins) coins FROM segments WHERE metric='income' GROUP BY 1,2,3
), rates AS (
  SELECT s.gift,t.dimension,t.label,t.seconds_played,COALESCE(i.coins,0) coins,
         ROUND(3600*COALESCE(i.coins,0)/NULLIF(t.seconds_played,0),2) coins_hour,
         ROUND(60*COALESCE(i.coins,0)/NULLIF(t.seconds_played,0),2) coins_minute
  FROM durations t CROSS JOIN summary s
  LEFT JOIN income i ON i.gift=s.gift AND i.dimension=t.dimension AND i.label=t.label
)
SELECT s.gift,s.units,s.coins,s.rooms,s.sessions,p.entry_buyers,p.buyers,p.repeats,
       ROUND(100*p.repeats/NULLIF(p.buyers,0),2) repeat_pct,
       p.combo_buyers,p.switched,s.top1_pct,s.top3_pct,s.unknown_units,
       COALESCE(e.gained,0) sheep_added,COALESCE(e.lost,0) sheep_removed,
       e.observed,e.censored,e.counter_pct
FROM summary s LEFT JOIN purchase p ON s.gift=p.gift LEFT JOIN effects e ON s.gift=e.gift
ORDER BY s.coins DESC
