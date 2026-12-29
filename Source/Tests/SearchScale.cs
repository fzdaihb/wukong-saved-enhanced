using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using WuKong_Saved_Backup_Recover;
class SearchScale {
    static void Set(BackupSet item, string prop, string value) {
        typeof(BackupSet).GetProperty(prop).GetSetMethod(true).Invoke(item, new object[]{value});
    }
    static void Main() {
        const int n=10000;
        var items=new List<BackupSet>();
        var titles=new Dictionary<BackupSet,string>();
        for (int i=0; i<n; ++i) {
            string group=new []{"Manual","Legacy","Auto"}[i%3];
            string title="第"+i+"回_"+(i%7==0?"黄风大圣战前":"黄眉战后")+(i%5==0?"_Boss":"_new");
            var item=new BackupSet();
            Set(item,"Path","mock/"+group+"/"+i);
            Set(item,"Name",(group=="Legacy"?"":"第2档_")+title+"_2026-12-27_11-00-"+(i%60).ToString("00"));
            Set(item,"Kind",group);
            items.Add(item);
            titles[item]=title;
        }
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var sort=typeof(BackupList).GetMethod("OrderedRows",flags);
        var filter=typeof(BackupList).GetMethod("FilterRows",flags);
        var field=typeof(BackupList).GetNestedType("Row",BindingFlags.NonPublic).GetField("Set",BindingFlags.Instance|BindingFlags.NonPublic);
        int loops=0;
        var sw=new Stopwatch();
        foreach(BackupOrder order in Enum.GetValues(typeof(BackupOrder))) {
            var sorted=(IList)sort.Invoke(null,new object[]{items,order});
            var baseOrder=new List<BackupSet>();
            foreach(var row in sorted)baseOrder.Add((BackupSet)field.GetValue(row));
            if(baseOrder.Count!=n||new HashSet<BackupSet>(baseOrder).Count!=n)throw new Exception("catalog length");
            foreach(string kind in new[]{"","Manual","Legacy","Auto","User"}) {
                foreach(string query in new[]{"黄","黄风","黄风大","黄风大圣","黄风大圣战前","黄风大圣战前_","黄风大圣战前_bOSS","XYZ","", " 战后 ", "第123回","","黄风怪","黄毛貂鼠","黄眉老祖","黄眉老佛","猴哥","火刀狼"}) {
                    sw.Start();
                    var found=(IList)filter.Invoke(null,new object[]{sorted,kind,query});
                    sw.Stop();
                    int ix=0;
                    foreach(var item in baseOrder) {
                        if(kind=="User" ? item.Kind=="Auto" : kind!="" && item.Kind!=kind)continue;
                        string expected = query == "黄风怪" || query == "黄毛貂鼠" ? "黄风大圣" :
                            query == "黄眉老祖" || query == "黄眉老佛" ? "黄眉" : query.Trim();
                        if(!titles[item].ToUpperInvariant().Contains(expected.ToUpperInvariant()))continue;
                        if(ix>=found.Count||!Object.ReferenceEquals(item,field.GetValue(found[ix++])))throw new Exception("incorrect item or order");
                    }
                    if(found.Count!=ix)throw new Exception("count");
                    ++loops;
                }
            }
        }
        Console.WriteLine("PASS {0} ordered filter checks on {1} simulated backup titles, with aliases, incremental input, no matches, clearing, merged manual category, original filters and six orders (in memory, no GUI).",loops,n);
        Console.WriteLine("Timing {0} ms total filter only",sw.ElapsedMilliseconds);
    }
}
