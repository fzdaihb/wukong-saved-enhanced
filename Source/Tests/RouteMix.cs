// Tests for WukongSingle V1.17. No real or temporary saves are required.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Globalization;
using WuKong_Saved_Backup_Recover;

class RouteMix
{
    static readonly int[][] Slots = { new[]{1},new[]{2},new[]{10},new[]{1,2},new[]{1,2,4},new[]{1,10},new[]{2,4},new int[0] };
    static readonly string[] Boss = {"", "牯护院","广智","幽魂","灵虚子","石敢当","黄风大圣","青背龙","小黄龙","夜叉王","大圣残躯"};
    static readonly Random Rng = new Random(4817);
    class Entry
    {
        public int Group, Rank, Stamp;
        public BackupSet Item;
        public Entry(int group, int rank, int when, int serial)
        {
            Group = group; Rank = rank; Stamp = when;
            string date = new DateTime(2026,1,1).AddSeconds(when).ToString("_yyyy-MM-dd_HH-mm-ss",CultureInfo.InvariantCulture);
            Item = new BackupSet();
            string kind = new[]{"Manual","Legacy","Auto"}[Rng.Next(3)];
            string name = (rank == 0 ? "日常探索" : Boss[rank]) + date;
            foreach (var p in new Dictionary<string,string>{{"Kind",kind},{"Name",name},{"Path",group+"/mock/"+serial.ToString("D7")}})
                typeof(BackupSet).GetProperty(p.Key).GetSetMethod(true).Invoke(Item,new object[]{p.Value});
            typeof(BackupSet).GetField("SlotNumbers", BindingFlags.Instance|BindingFlags.NonPublic).SetValue(Item,Slots[group]);
        }
    }

    // Independent oracle. Inspect each rank's interval directly, without
    // using the active set or the moving progress marker from BackupList.
    static IEnumerable<BackupSet> Expected(List<Entry> input)
    {
        foreach (var group in input.GroupBy(x=>x.Group).OrderBy(g=>g.Key))
        {
            var ranges = group.Where(x=>x.Rank>0).GroupBy(x=>x.Rank)
                .Select(g=>new { Rank=g.Key, First=g.Min(e=>e.Stamp), Last=g.Max(e=>e.Stamp) })
                .OrderByDescending(x=>x.Rank).ToArray();
            var buckets=Enumerable.Range(0,Boss.Length).Select(i=>new List<Entry>()).ToList();
            foreach (var e in group)
            {
                int rank=e.Rank;
                if (rank==0)
                {
                    var hit=ranges.FirstOrDefault(x=>x.First<=e.Stamp && e.Stamp<=x.Last)
                        ?? ranges.FirstOrDefault(x=>x.First<=e.Stamp);
                    if(hit!=null) rank=hit.Rank;
                }
                buckets[rank].Add(e);
            }
            foreach (var bucket in buckets)
                foreach (var e in bucket.OrderBy(x=>x.Stamp).ThenByDescending(x=>x.Rank)
                    .ThenBy(x=>x.Item.Path,StringComparer.Ordinal))
                    yield return e.Item;
        }
    }

    static void Main()
    {
        int count = 0;
        for (int round=0; round<=100; ++round)
        {
            int size=round==100 ? 10000 : round*2;
            var input=new List<Entry>();
            for(int i=0;i<size;++i)
            {
                int rank=Rng.Next(100)<round%6*20 ? 0 : Rng.Next(1,Boss.Length);
                input.Add(new Entry(Rng.Next(Slots.Length),rank,Rng.Next(round==100 ? 3600 : 18),i));
            }
            var expected=Expected(input).ToList();
            var data=input.Select(x=>x.Item).ToList();
            var found=BackupList.Arrange(data,"",BackupOrder.Route);
            if (expected.Count!=size || !expected.SequenceEqual(found)) throw new Exception("mix order "+round);
            data.Reverse();
            if (!expected.SequenceEqual(BackupList.Arrange(data,"",BackupOrder.Route))) throw new Exception("enumeration order "+round);
            if (!expected.Where(x=>x.IsUserBackup && x.Name.StartsWith("日常探索", StringComparison.Ordinal)).SequenceEqual(
                    BackupList.Arrange(data, "User", BackupOrder.Route,"探索"))) throw new Exception("filter subset "+round);
            count+=size;
        }
        Console.WriteLine("PASS 101 mixed route catalogs, "+count+" rows, eight slot combinations, three sources, reversed inputs and filtered subsets; largest catalog 10000 rows.");
    }
}
