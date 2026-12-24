-- Run after LiveIntegrity.sql. Complete connections only. Replace the last SELECT for detail views.
WITH raw AS (
 SELECT event_json:report_id::STRING sid,TRY_PARSE_JSON(event_json:metrics_json::STRING) m
 FROM events WHERE event_name='live_metrics' AND event_timestamp>=DATEADD(day,-7,CURRENT_TIMESTAMP())
), v AS (
 SELECT sid,m:seq::INT n,m:round::INT rnd,m:kind::STRING k,m:data d FROM raw WHERE m:is_test::BOOLEAN=FALSE
), complete AS (
 SELECT sid,MAX(IFF(k='session_end',d:reason::STRING,NULL)) reason
 FROM v GROUP BY sid HAVING COUNT_IF(k='connected' AND d:analysis_version::INT=2)=1
 AND COUNT_IF(k='session_end')=1 AND MIN(n)=1 AND COUNT(*)=COUNT(DISTINCT n)
 AND COUNT(*)=MAX(n) AND COUNT(*)=MAX(IFF(k='session_end',d:expected_rows::INT,NULL))
), rows_expanded AS (
 SELECT v.sid,v.rnd,c.reason,f.value x,f.value:metric::STRING metric,f.value:gift_name::STRING gift
 FROM v JOIN complete c ON c.sid=v.sid,LATERAL FLATTEN(input=>v.d:items) f WHERE k='gift_analysis'
), valid AS (
 SELECT sid FROM rows_expanded WHERE metric='audit' AND x:unbalanced::INT=0 AND x:dropped::INT=0
 AND x:serialization_errors::INT=0 AND x:copies::INT=x:request_units::INT-x:rejected_units::INT
 AND x:coins::INT=x:checkCoins::INT AND x:copies::INT=x:checkUnits::INT
), items AS (
 SELECT * FROM rows_expanded JOIN valid USING(sid)
), delivery AS (
 SELECT gift,SUM(x:units::INT) units,SUM(x:doneBuyers::INT) completed_buyers,
        SUM(x:repurchased::INT) buyers_again,SUM(x:observed::INT) eligible60,SUM(x:repeat60::INT) again60,
        SUM(x:changed::INT) changed,SUM(x:unchanged::INT) no_change,SUM(x:grouped::INT) grouped_units,
        SUM(x:other::INT) non_score,SUM(x:failed::INT) failed,SUM(x:overwritten::INT) overwritten,
        SUM(x:cancelled::INT) interrupted,SUM(x:pending::INT) pending,SUM(x:active::INT) active
 FROM items WHERE metric='delivery' GROUP BY 1
), follow_stats AS (
 SELECT gift,SUM(x:windows::INT) samples,SUM(x:before::INT) prior_coins,SUM(x:after::INT) later_coins,
        SUM(x:positive::INT) followed,SUM(x:censored::INT) truncated_windows
 FROM items WHERE metric='follow' GROUP BY 1
), pace_time AS (
 SELECT x:minute::INT minute_from,SUM(x:seconds::FLOAT) duration_s FROM items WHERE metric='pace_time' GROUP BY 1
), pace AS (
 SELECT gift,x:minute::INT minute_from,SUM(x:coins::INT) coins FROM items WHERE metric='pace' GROUP BY 1,2
)
SELECT d.gift,units,completed_buyers,buyers_again,ROUND(100*buyers_again/NULLIF(completed_buyers,0),2) repeat_pct,
       eligible60,again60,ROUND(100*again60/NULLIF(eligible60,0),2) repeat60_pct,
       changed,no_change,ROUND(100*no_change/NULLIF(changed+no_change,0),2) no_change_pct,
       grouped_units,non_score,failed,overwritten,interrupted,pending,active,
       ROUND(100*overwritten/NULLIF(units,0),2) overwritten_pct,
       ROUND(100*interrupted/NULLIF(units,0),2) interrupted_pct,
       ROUND(100*(failed+pending)/NULLIF(units,0),2) never_started_pct,
       samples,prior_coins,later_coins,ROUND((later_coins-prior_coins)/NULLIF(samples,0),2) delta_per_window,
       ROUND(100*followed/NULLIF(samples,0),2) follow_pct,truncated_windows
FROM delivery d LEFT JOIN follow_stats f ON f.gift=d.gift ORDER BY units DESC
