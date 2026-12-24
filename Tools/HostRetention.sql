-- Beijing complete calendar days. Keep identity domains separate. host_key is an unverified proxy.
WITH raw AS (
  SELECT DATEADD(hour,8,event_timestamp)::DATE dt,event_json:report_id::STRING sid,
         TRY_PARSE_JSON(event_json:metrics_json::STRING) m
  FROM events WHERE event_name='live_metrics' AND event_timestamp>=DATEADD(day,-60,CURRENT_TIMESTAMP())
    AND DATEADD(hour,8,event_timestamp)::DATE<DATEADD(hour,8,SYSDATE())::DATE
), v AS (
  SELECT dt,sid,m:kind::STRING k,m:data d FROM raw WHERE m:is_test::BOOLEAN=FALSE
), ids AS (
  SELECT sid,dt connected_day,'account' identity_type,d:host_user_key::STRING id FROM v WHERE k='connected'
  UNION ALL
  SELECT sid,dt,'play_proxy',d:host_key::STRING FROM v WHERE k='connected'
), activity AS (
  SELECT i.identity_type,i.id,v.k,v.sid,v.dt,i.connected_day,MIN(v.dt) OVER(PARTITION BY i.identity_type,i.id,v.k) d0
  FROM v JOIN ids i ON i.sid=v.sid WHERE v.k IN ('connected','round_start') AND i.id IS NOT NULL
), per_host AS (
  SELECT identity_type,k,id,d0,MAX(IFF(dt=d0+1 AND connected_day=dt,1,0)) new_d1,
         MAX(IFF(dt=d0+1,1,0)) d1,MAX(IFF(dt=d0+3,1,0)) d3,
         MAX(IFF(dt=d0+7,1,0)) d7 FROM activity GROUP BY 1,2,3,4
), h AS (
  SELECT *,DATEDIFF(day,d0,DATEADD(hour,8,SYSDATE())::DATE) age_days FROM per_host
)
SELECT identity_type,k,MIN(d0) earliest,COUNT(*) hosts,
       COUNT_IF(age_days>1) eligible1,SUM(new_d1) reconnect_d1,
       ROUND(100*SUM(new_d1)/NULLIF(COUNT_IF(age_days>1),0),2) reconnect_pct1,SUM(d1) returned1,ROUND(100*SUM(d1)/NULLIF(COUNT_IF(age_days>1),0),2) pct1,
       COUNT_IF(age_days>3) eligible3,SUM(d3) returned3,ROUND(100*SUM(d3)/NULLIF(COUNT_IF(age_days>3),0),2) pct3,
       COUNT_IF(age_days>7) eligible7,SUM(d7) returned7,ROUND(100*SUM(d7)/NULLIF(COUNT_IF(age_days>7),0),2) pct7
FROM h GROUP BY 1,2 ORDER BY 1,2
