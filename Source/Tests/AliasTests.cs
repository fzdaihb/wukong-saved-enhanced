// C# 5 / .NET 4.0. Run with SearchNames.tsv as the first argument.
// Query the released DLL surface through BackupList. No game directory is needed.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using WuKong_Saved_Backup_Recover;

class AliasTests
{
    static int counter;
    static int failures;
    static BackupSet Item(string note, string kind = "Manual")
    {
        var result = new BackupSet();
        string name = (kind == "Legacy" ? "" : "第2档_") + note + "_2026-12-28_19-10-00";
        var fields = new Dictionary<string,string> {
            {"Name",name}, {"Path","mock/" + kind + "/" + (++counter)}, {"Kind",kind} };
        foreach (var k in fields)
            typeof(BackupSet).GetProperty(k.Key).GetSetMethod(true).Invoke(result, new object[] {k.Value});
        return result;
    }

    static void Check(bool ok, string message)
    {
        if (ok) return;
        if (++failures < 18) Console.WriteLine("FAIL " + message);
    }

    static void Expect(string query, string yes, string no)
    {
        var wanted = yes.Split('|').Select(x => Item(x)).ToArray();
        var others = no.Split('|').Select(x => Item(x)).ToArray();
        foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
        {
            var all = wanted.Concat(others).ToArray();
            var rows = BackupList.Arrange(all, "", order, query);
            var expected = BackupList.Arrange(all, "", order).Where(x => wanted.Contains(x));
            Check(rows.SequenceEqual(expected), query + " / " + order + " / " +
                String.Join(", ", rows.Select(BackupList.Title)));
        }
    }

    static void Table(string path)
    {
        var lines = File.ReadAllLines(path).Skip(1).Select(x => x.Split('\t')).ToArray();
        Check(lines.Length == 142 && lines.Count(x => x[2].Length > 0 && x[3].Length > 0) == 54, "table size");
        var titles = new List<BackupSet>();
        var links = new Dictionary<string, List<BackupSet>>(StringComparer.Ordinal);
        int forward = 0, reverse = 0, spirit = 0;
        for (int i = 0; i < lines.Length; ++i)
        {
            string[] row = lines[i];
            int id = i + 1;
            string name = (id == 138 ? "梅山" : "") + row[1];
            string note = "练习_" + name + "_战前";
            Check(int.Parse(row[0]) == id && RouteOrder.Rank(note) == id, "mismatched ID " + row[0]);
            var primary = Item(note);
            titles.Add(primary);
            var terms = new[] {row[1], row[2], row[3]}.Concat(row[4].Split('|'))
                .Where(x => x.Length != 0).Distinct().ToList();
            foreach (string term in terms)
            {
                List<BackupSet> sets;
                if (!links.TryGetValue(term, out sets)) links[term] = sets = new List<BackupSet>();
                sets.Add(primary);
                // An unquoted bare title means the first tiger, not the hidden father.
                if (id == 30 && term == "虎先锋") continue;
                var nickname = Item("练习_" + term + "_战前");
                var found = BackupList.Arrange(new[] { nickname }, "User", BackupOrder.Newest, row[1]);
                Check(found.Count == 1 && found[0] == nickname, "reverse " + term + " => " + row[1]);
                reverse++;
            }
            if (row[2].Length > 0)
            {
                var holder = Item("精魄·" + row[2]);
                var found = BackupList.Arrange(new[] {holder}, "", BackupOrder.Route, row[3]);
                Check(found.Count == 1 && found[0] == holder, "spirit skill " + row[2] + " / " + row[3]);
                spirit++;
            }
        }
        foreach (var pair in links)
        {
            var rows = BackupList.Arrange(titles, "", BackupOrder.Route, pair.Key);
            foreach (var need in pair.Value)
            {
                Check(rows.Contains(need), "forward " + pair.Key + " => " + BackupList.Title(need));
                ++forward;
            }
            Check(rows.Distinct().Count() == rows.Count, "duplicate row " + pair.Key);
        }
        Console.WriteLine("Checked {0} distinct terms, {1} forward links, {2} reverse links, {3} skill-to-spirit links.",
            links.Count, forward, reverse, spirit);
    }

    static void Examples()
    {
        Expect("虎哥","卧虎寺虎先锋|虎先锋|虎大郎|虎先锋战前","斯哈里国虎先锋|“虎先锋”|虎爹|疯虎|老虎先锋|「虎先锋」");
        Expect("虎爹","“虎先锋”|斯哈里国虎先锋|斯哈哩国虎先锋|老虎先锋|「虎先锋」|虎爸爸","虎先锋|虎哥|虎伥|虎大郎|虎弟");
        Expect("虎弟","井底疯虎|虎二郎|疯虎","虎哥|虎爹|虎伥");
        Expect("杨戬","序章二郎显圣真君|梅山二郎显圣真君|二郎神|三眼仔","沙二郎|虎二郎|虎伥|沙国王＋沙二郎");
        Expect("猴哥","大圣残躯|齐天大圣|美猴王","黄风大圣|赤尻马猴|石猿");
        Expect("金大头","金池长老|金色大头和尚|大头和尚","幽魂|蓝大头|铁头功|灭霸幽魂");
        Expect("幽魂","大头|蓝大头|铁头功|禅击|大头宝宝|大头和尚","金池长老|金大头|金色大头和尚");
        Expect(" 大头和尚 ","幽魂|金池长老","广智|狼刺客");
        Expect("蝎驸马","蝎太子|毒敌大王之子|倒马毒","毒敌大王|蝎子王");
        Expect("蝎子精","蝎太子|毒敌大王|倒马毒","百眼魔君");
        Expect("双马尾","海上僧|触手怪|皓霜","无量蝠|不能");
        Expect("二师兄","不能|猪八戒（一）|猪八戒（二）|天蓬元帅","这个备份不能删除|不能覆盖|不能用|不白");
        Expect("小西天拳王","不能|老拳|二师兄","猪八戒|虎先锋|不能删除");
        Expect("火刀狼","广智|赤潮|刀狼教头|幽魂和广智","广谋|广智的师弟|灵虚子");
        Expect("毒石头人","毒统领（一）|毒统领（二）|毒统领（三）|毒统领（四）","石先锋|石敢当|石父|燧先锋");
        Expect("红屁股猴","赤尻马猴（一）|赤尻马猴（二）|赤尻马猴（三）","石猴|猴哥");
        Expect("硬骨","不白（二）|不白精魄|不白","不白（一）|不能");
        Expect("举火","云里雾＋雾里云|雾里云·云里雾|云里雾|雾里云","兴烘掀·掀烘兴");
        Expect("铁球","兴烘掀·掀烘兴|兴烘掀＋掀烘兴|掀烘兴","雾里云＋云里雾");
        Expect("波波浪浪","波里个浪|巧舌","浪里个波|浪里个浪|波里个波|波浪浪|浪波波");
        Expect("灵虚子","白狼|萨摩耶","凌虚子|大头");
        Expect("铁头功","幽魂|大头|第2回·寅虎、幽魂|幽魂与金池长老","金大头|金池长老");
        Expect("钓鱼","青背龙|钓鱼佬","赤髯龙|小黄龙");
        Expect("精魄·蝎驸马","蝎太子精魄|蝎太子","毒敌大王");
        Expect("虎头妖","蛇捕头|虎啸","蛇司药|虎先锋|寅虎");
        Expect("鹿精","步云鹿|鹿","见鹿林右侧毒统领|见鹿林");
        Expect("土地公","火焰山土地|烧炉童子","土地庙|黄风岭土地");
        Expect("梅山二郎","梅山二郎显圣真君|隐梅山二郎显圣真君","序章二郎显圣真君|二郎显圣真君|沙二郎");
        Expect("五行车","褐铁战车|灰铜战车|红银战车|赤金战车|损坏的五行战车","皓斧力士");
        Expect("蘑菇精","菇男|蘑女","老参|九叶灵芝精");
        Expect("西北锤王","小骊龙|双锤龙","赤髯龙|小黄龙");
        Expect("石先锋","石头人|石先锋练习","毒石头人|拍手的石头人|火石头");
        Expect("刀狼教头","大头、广智|广智_幽魂|赤潮+大头","狼刺客");
        Expect("黄风大圣","黄风怪|黄毛貂鼠","大圣残躯|大圣爷");
        Expect("精魄","精魄·幽魂|沙二郎精魄","不白|不白（二）|广智|蓝大头|蝎太子");
        Expect("※西北锤王","小骊龙","广智|大头");
        Expect("地窖五剑圣（合称）","狸侍长","虎先锋|狼刺客");
        Expect("幽魂","金池长老和大头娃娃|幽魂蓝大头|第2回铁头功","金色大头|牙签灭霸");
        Expect("禅击","大头_战前|幽魂|头槌","金大头|金池长老");
    }

    static void Sources()
    {
        var input = new[] {Item("大头战前"), Item("幽魂精魄","Legacy"), Item("头槌","Auto"),
            Item("广智_幽魂"), Item("铁头功"),Item("虎伥","Auto"),Item("无关备注")};
        foreach (BackupOrder order in Enum.GetValues(typeof(BackupOrder)))
        foreach (var k in new[]{"","Auto","Manual","Legacy","User"})
        {
            var actual = BackupList.Arrange(input, k, order, "禅击");
            var expected = BackupList.Arrange(input, k, order).Where(row => input.Take(5).Contains(row));
            Check(actual.SequenceEqual(expected), "source/order " + k + order);
            Check(actual.All(row => BackupList.FindIndex(actual, row.Path) == actual.IndexOf(row)), "identity");
        }
    }

    static int Main(string[] args)
    {
        Table(args.Length == 0 ? "../SearchNames.tsv" : args[0]);
        Examples();
        Sources();
        Console.WriteLine(failures == 0 ? "PASS alias table, reverse search, ambiguous names, filters and all six orders." : "Failures: " + failures);
        return failures == 0 ? 0 : 1;
    }
}
