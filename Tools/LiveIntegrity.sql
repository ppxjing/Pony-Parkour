-- Snowflake / Unity SQL Data Explorer. Scan 8 days for boundary diagnostics.
-- Do not drop incomplete sessions before this check. Rows near either edge may still be in flight.
WITH raw AS (
  SELECT event_json:report_id::STRING sid, TRY_PARSE_JSON(event_json:metrics_json::STRING) m, event_timestamp ts
  FROM events WHERE event_name='live_metrics' AND event_timestamp>=DATEADD(day,-8,CURRENT_TIMESTAMP())
), v AS (
  SELECT sid,ts,m:seq::INT n,m:kind::STRING k,m:data d,
         ROW_NUMBER() OVER(PARTITION BY sid,m:seq::INT ORDER BY ts) rn
  FROM raw WHERE COALESCE(m:is_test::BOOLEAN,FALSE)=FALSE
), packets AS (
  SELECT sid,MIN(ts) first_seen,MAX(ts) last_seen,MAX(n) last_seq,COUNT(DISTINCT n) received,
         COUNT_IF(rn>1) duplicate_rows,COUNT_IF(n IS NULL OR k IS NULL) malformed,
         COUNT_IF(k='connected') auth_rows,COUNT_IF(k='session_end') end_rows,
         MAX(IFF(k='connected',d:analysis_version::INT,NULL)) schema_version,
         MAX(IFF(k='session_end',d:expected_rows::INT,NULL)) expected,
         MAX(IFF(k='session_end',d:total_copies::INT,NULL)) copies,
         MAX(IFF(k='session_end',d:total_coins::INT,NULL)) coins,
         SUM(IFF(k='gift' AND rn=1,d:queued::INT,0)) queued,
         SUM(IFF(k='gift' AND rn=1,d:coins::INT,0)) gift_coins,
         MAX(IFF(k='audience',d:gift_coins::INT,NULL)) audience_coins
  FROM v GROUP BY sid
), a AS (
  SELECT sid,f.value x,f.value:metric::STRING metric
  FROM v, LATERAL FLATTEN(input=>d:items) f WHERE k='gift_analysis' AND rn=1
), totals AS (
  SELECT sid,COUNT_IF(metric='audit') audits,
         SUM(IFF(metric='income',x:coins::INT,0)) income_coins,
         SUM(IFF(metric='income',x:units::INT,0)) income_units,
         SUM(IFF(metric='delivery',x:units::INT,0)) delivery_units,
         SUM(IFF(metric='concentration',x:units::INT*x:price::INT,0)) catalog_coins,
         MAX(IFF(metric='audit',x:request_units::INT-x:rejected_units::INT,NULL)) accepted,
         MAX(IFF(metric='audit',x:checkCoins::INT,NULL)) check_coins,
         MAX(IFF(metric='audit',x:checkUnits::INT,NULL)) check_units,
         MAX(IFF(metric='audit',x:dropped::INT+x:serialization_errors::INT,NULL)) client_errors,
         MAX(IFF(metric='audit',x:unbalanced::INT,NULL)) unbalanced,
         MAX(IFF(metric='audit',x:duplicate_requests::INT,NULL)) platform_retries,
         MAX(IFF(metric='audit',x:unpriced::INT,NULL)) unpriced,
         MAX(IFF(metric='audit',x:missingSender::INT,NULL)) anonymous_units
  FROM a GROUP BY sid
), checked AS (
  SELECT p.*,t.audits,t.income_coins,t.income_units,t.delivery_units,t.catalog_coins,t.accepted,
         t.check_coins,t.check_units,t.client_errors,t.unbalanced,t.platform_retries,t.unpriced,t.anonymous_units,
         COALESCE(expected,last_seq)-received missing_rows,
         CASE WHEN malformed>0 THEN 'malformed'
              WHEN duplicate_rows>0 THEN 'duplicate_rows'
              WHEN COALESCE(expected,last_seq)<>received OR expected<>last_seq THEN 'sequence_gap'
              WHEN auth_rows=0 THEN 'no_auth_or_missing_start'
              WHEN end_rows=0 THEN 'open_or_missing_end'
              WHEN schema_version IS NULL THEN 'legacy'
              WHEN COALESCE(audits,0)<>1 OR expected IS NULL THEN 'missing_audit'
              WHEN client_errors>0 THEN 'client_error'
              WHEN unbalanced>0 OR copies<>queued OR copies<>accepted OR copies<>delivery_units
                   OR copies<>check_units OR copies<>income_units THEN 'copy_mismatch'
              WHEN coins<>gift_coins OR coins<>check_coins OR coins<>catalog_coins
                   OR coins<>income_coins OR coins<>audience_coins THEN 'coin_mismatch'
              WHEN unpriced>0 THEN 'missing_price' ELSE 'ok' END status
  FROM packets p LEFT JOIN totals t ON p.sid=t.sid
)
SELECT status,COUNT(*) sessions,SUM(missing_rows) missing_rows,SUM(duplicate_rows) duplicate_rows,
       SUM(platform_retries) platform_retries,SUM(anonymous_units) anonymous_units,
       SUM(copies) copies,SUM(coins) coins,SUM(income_coins) income_coins
FROM checked GROUP BY 1 ORDER BY 2 DESC
