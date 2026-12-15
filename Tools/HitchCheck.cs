#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using ToyDash;

public static class HitchCheck
{
    public static void Run()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(LiveHitchAnalytics);
        foreach (bool severe in new[] { false, true })
        {
            var go = new GameObject("HitchCheck");
            try
            {
                var r = go.AddComponent<LiveHitchAnalytics>();
                type.GetField("instance", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null,r);
                void Set(string key, object value) => type.GetField(key, flags).SetValue(r, value);
                void Frame(double t, float ms) => type.GetMethod("Observe",flags).Invoke(r,new object[]{t,ms,3,2});
                Set("test",true);
                Set("collecting",true);
                Set("severeTest",severe);
                var q = new ToyGiftQueue();
                q.Dispatched = (slot,n,wait,elapsed) => LiveHitchAnalytics.Mark("gift_dispatch","game",ToyGiftQueue.Commands[slot],n,wait);
                if (!q.Enqueue("BounceBubble",13,"PRIVATE","PRIVATE","PRIVATE")) throw new Exception("enqueue");
                q.DispatchViewer(1,null,(n,name,url)=>{});
                LiveHitchAnalytics.Snapshot(q.Pending,300,new SheepRound(),false,false);
                double now = Time.realtimeSinceStartupAsDouble;
                Frame(now,16);
                Frame(now+3,16);
                Frame(now+4,severe ? 1100 : 101);
                LiveHitchAnalytics.Mark("after","game");
                Frame(now+15,16);
                var rows = (List<Dictionary<string,object>>)type.GetField("rows",flags).GetValue(r);
                var first = rows[0];
                if ((int)first["gift_queue_count"] != 3 || (int)first["active_entity_count"] != 300 ||
                    (string)first["gift_key"] != "BounceBubble" || !rows.Exists(x=>x.ContainsValue("after")) ||
                    rows.Exists(x=>x.ContainsValue("severe_hitch")) != severe ||
                    rows.Exists(x=>x.ContainsValue("PRIVATE") || !Equals(first["report_id"],x["report_id"])))
                    throw new Exception("Invalid hitch report");
                Debug.Log("HITCH PASS severe="+severe+" rows="+rows.Count);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
#endif
