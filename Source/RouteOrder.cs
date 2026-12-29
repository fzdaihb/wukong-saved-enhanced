using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WuKong_Saved_Backup_Recover
{
    // 节点顺序取自《黑神话：悟空 全 BOSS 与 54 种精魄顺序清单》。
    // 右栏精魄号只作说明，排序统一使用左栏的总序号。
    public static class RouteOrder
    {
        sealed class Node
        {
            internal readonly string Name;
            internal readonly int Spirit;
            internal Node(string name, int spirit = 0) { Name = name; Spirit = spirit; }
        }

        static readonly Node[] Route = {
            null, // one-based PDF positions
            /* 001 */ new Node("二郎显圣真君"),
            /* 002 */ new Node("牯护院"),
            /* 003 */ new Node("广智"),
            /* 004 */ new Node("幽魂", 1),
            /* 005 */ new Node("灵虚子"),
            /* 006 */ new Node("波里个浪", 2),
            /* 007 */ new Node("广谋", 3),
            /* 008 */ new Node("白衣秀士"),
            /* 009 */ new Node("金池长老"),
            /* 010 */ new Node("黑风大王"),
            /* 011 */ new Node("狼刺客", 4),
            /* 012 */ new Node("黑熊精"),
            /* 013 */ new Node("浪里个波"),
            /* 014 */ new Node("地狼", 5),
            /* 015 */ new Node("鼠弩手", 6),
            /* 016 */ new Node("沙国王＋沙二郎", 7),
            /* 017 */ new Node("石双双", 8),
            /* 018 */ new Node("石母"),
            /* 019 */ new Node("石中人"),
            /* 020 */ new Node("骨悚然", 9),
            /* 021 */ new Node("石先锋"),
            /* 022 */ new Node("石敢当"),
            /* 023 */ new Node("鼠司空", 10),
            /* 024 */ new Node("百目真人", 11),
            /* 025 */ new Node("沙大郎"),
            /* 026 */ new Node("疾蝠", 12),
            /* 027 */ new Node("虎先锋"),
            /* 028 */ new Node("狸侍长", 13),
            /* 029 */ new Node("黄袍员外"),
            /* 030 */ new Node("“虎先锋”"),
            /* 031 */ new Node("蝜蝂"),
            /* 032 */ new Node("小骊龙"),
            /* 033 */ new Node("赤髯龙"),
            /* 034 */ new Node("鼠禁卫", 14),
            /* 035 */ new Node("虎伥", 15),
            /* 036 */ new Node("疯虎", 16),
            /* 037 */ new Node("黄风大圣"),
            /* 038 */ new Node("赤尻马猴（一）"),
            /* 039 */ new Node("巡山鬼", 17),
            /* 040 */ new Node("亢金龙"),
            /* 041 */ new Node("魔将·莲眼"),
            /* 042 */ new Node("鼠都尉"),
            /* 043 */ new Node("夜叉奴", 18),
            /* 044 */ new Node("菇男", 19),
            /* 045 */ new Node("戒刀僧", 20),
            /* 046 */ new Node("魔将·妙音"),
            /* 047 */ new Node("隼居士", 21),
            /* 048 */ new Node("赤尻马猴（二）"),
            /* 049 */ new Node("亢金星君"),
            /* 050 */ new Node("青背龙"),
            /* 051 */ new Node("无量蝠", 22),
            /* 052 */ new Node("辰龙"),
            /* 053 */ new Node("寅虎"),
            /* 054 */ new Node("赤发鬼", 23),
            /* 055 */ new Node("不白（一）"),
            /* 056 */ new Node("不白（二）", 24),
            /* 057 */ new Node("浪里个浪"),
            /* 058 */ new Node("老人参精", 25),
            /* 059 */ new Node("不能", 26),
            /* 060 */ new Node("鸦香客", 27),
            /* 061 */ new Node("翠笠武师"),
            /* 062 */ new Node("魔将·妄相"),
            /* 063 */ new Node("魔将·劫波"),
            /* 064 */ new Node("海上僧"),
            /* 065 */ new Node("泥塑金刚", 28),
            /* 066 */ new Node("不空", 29),
            /* 067 */ new Node("不净", 30),
            /* 068 */ new Node("黄眉（一）"),
            /* 069 */ new Node("赤尻马猴（三）"),
            /* 070 */ new Node("黄眉（二）"),
            /* 071 */ new Node("二姐"),
            /* 072 */ new Node("幽灯鬼", 31),
            /* 073 */ new Node("怪茧"),
            /* 074 */ new Node("黑手道人（一）"),
            /* 075 */ new Node("虫校尉", 32),
            /* 076 */ new Node("琴螂仙", 33),
            /* 077 */ new Node("蝎太子", 34),
            /* 078 */ new Node("傀蛛士", 35),
            /* 079 */ new Node("百足虫", 36),
            /* 080 */ new Node("右手虫"),
            /* 081 */ new Node("小黄龙"),
            /* 082 */ new Node("儡蜱士", 37),
            /* 083 */ new Node("波里个波"),
            /* 084 */ new Node("猪八戒（一）"),
            /* 085 */ new Node("猪八戒（二）"),
            /* 086 */ new Node("蜻蜓精", 38),
            /* 087 */ new Node("紫蛛儿"),
            /* 088 */ new Node("虫总兵", 39),
            /* 089 */ new Node("蛇捕头", 40),
            /* 090 */ new Node("王灵官（初遇）"),
            /* 091 */ new Node("蘑女", 41),
            /* 092 */ new Node("黑手道人（二）"),
            /* 093 */ new Node("青冉冉", 42),
            /* 094 */ new Node("毒敌大王"),
            /* 095 */ new Node("蛇司药", 43),
            /* 096 */ new Node("靡道人"),
            /* 097 */ new Node("晦月魔君"),
            /* 098 */ new Node("百眼魔君"),
            /* 099 */ new Node("皓斧力士"),
            /* 100 */ new Node("褐铁战车"),
            /* 101 */ new Node("石父", 44),
            /* 102 */ new Node("黑脸鬼", 45),
            /* 103 */ new Node("灰铜战车"),
            /* 104 */ new Node("急如火＋快如风"),
            /* 105 */ new Node("鳖宝", 46),
            /* 106 */ new Node("燧统领", 47),
            /* 107 */ new Node("损坏的五行战车"),
            /* 108 */ new Node("地罗刹", 48),
            /* 109 */ new Node("雾里云＋云里雾", 49),
            /* 110 */ new Node("火焰山土地"),
            /* 111 */ new Node("阴阳鱼"),
            /* 112 */ new Node("红银战车"),
            /* 113 */ new Node("九叶灵芝精", 50),
            /* 114 */ new Node("兴烘掀·掀烘兴", 51),
            /* 115 */ new Node("燧先锋", 52),
            /* 116 */ new Node("火灵元母", 53),
            /* 117 */ new Node("赤金战车"),
            /* 118 */ new Node("波浪浪"),
            /* 119 */ new Node("兴烘掀＋掀烘兴"),
            /* 120 */ new Node("牯都督", 54),
            /* 121 */ new Node("璧水金睛兽"),
            /* 122 */ new Node("红孩儿"),
            /* 123 */ new Node("夜叉王"),
            /* 124 */ new Node("王灵官（决战）"),
            /* 125 */ new Node("跳浪蛟"),
            /* 126 */ new Node("毒统领（一）"),
            /* 127 */ new Node("毒统领（二）"),
            /* 128 */ new Node("金甲犀"),
            /* 129 */ new Node("浪波波"),
            /* 130 */ new Node("步云鹿"),
            /* 131 */ new Node("毒统领（三）"),
            /* 132 */ new Node("毒统领（四）"),
            /* 133 */ new Node("水木兽"),
            /* 134 */ new Node("凤翅将军"),
            /* 135 */ new Node("碧臂螂"),
            /* 136 */ new Node("石子"),
            /* 137 */ new Node("大石敢当"),
            /* 138 */ new Node("二郎显圣真君"),
            /* 139 */ new Node("四大天王"),
            /* 140 */ new Node("二郎神"),
            /* 141 */ new Node("石猿"),
            /* 142 */ new Node("大圣残躯"),
        };

        internal static string Describe(int rank)
        {
            if (rank < 1 || rank >= Route.Length) return "名称未匹配清单，按备份时间插入同档进度。";
            Node node = Route[rank];
            string context = rank == 1 ? "（开场）" : rank == 138 ? "（梅山）" : "";
            return "清单 " + rank.ToString("000", CultureInfo.InvariantCulture) + " · " + node.Name + context +
                (node.Spirit == 0 ? "" : " · 精魄 " + node.Spirit.ToString("00", CultureInfo.InvariantCulture));
        }

        // Match only the note. Ignore spaces, separators and variations in digit width.
        // Keep the original title separately for quoted names and the two different duo entries.
        static string Compact(string value)
        {
            var s = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (c >= '０' && c <= '９') s.Append((char)(c - '０' + '0'));
                else if (c >= '①' && c <= '④') s.Append((char)(c - '①' + '1'));
                else if (Char.IsLetterOrDigit(c)) s.Append(c);
            }
            return s.ToString();
        }

        sealed class MatchKey
        {
            internal readonly string Text;
            internal readonly int First;
            internal MatchKey(string text, int first) { Text = text; First = first; }
        }

        static readonly Dictionary<char, List<MatchKey>> Index = BuildIndex();

        static void Register(Dictionary<char, List<MatchKey>> index, int rank, params string[] names)
        {
            foreach (string name in names)
            {
                string key = Compact(name);
                List<MatchKey> group;
                if (!index.TryGetValue(key[0], out group)) index[key[0]] = group = new List<MatchKey>();
                if (!group.Exists(k => k.Text == key)) group.Add(new MatchKey(key, rank));
            }
        }

        static Dictionary<char, List<MatchKey>> BuildIndex()
        {
            var index = new Dictionary<char, List<MatchKey>>();
            for (int rank = 1; rank < Route.Length; ++rank)
            {
                string name = Route[rank].Name;
                int suffix = name.IndexOf('（');
                Register(index, rank, suffix < 0 ? name : name.Substring(0, suffix));
            }
            // Combined battles can be named after either participant. The earliest occurrence
            // owns each base name; Resolve selects a later encounter when the note identifies it.
            Register(index, 4, "大头");
            Register(index, 6, "波波浪浪");
            Register(index, 16, "沙国王", "沙二郎");
            Register(index, 29, "醉猪");
            Register(index, 41, "莲眼");
            Register(index, 46, "妙音");
            Register(index, 61, "斗笠和尚");
            Register(index, 62, "妄相");
            Register(index, 63, "劫波");
            Register(index, 77, "蝎驸马");
            Register(index, 104, "急如火", "快如风");
            Register(index, 109, "雾里云", "云里雾");
            Register(index, 114, "兴烘掀", "掀烘兴");
            Register(index, 139, "持国天王", "增长天王", "广目天王", "多闻天王");
            foreach (var group in index.Values) group.Sort((x, y) => y.Text.Length.CompareTo(x.Text.Length));
            return index;
        }

        static bool Has(string s, params string[] hints)
        {
            foreach (var hint in hints)
                if (s.IndexOf(hint, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static readonly Regex Duo = new Regex(@"(?:兴烘掀\s*[+＋]\s*掀烘兴|掀烘兴\s*[+＋]\s*兴烘掀)", RegexOptions.CultureInvariant);
        // Accept （二）, 2, 第2次, 二战 etc. A date or a chapter number is not a visit number.
        static readonly Regex Visit = new Regex(
            @"^(?:第)?([一二三四1-4])(?![0-9一二三四五六七八九十回章周档])", RegexOptions.CultureInvariant);
        static int Encounter(string before, string after)
        {
            Match visit = Visit.Match(after);
            if (visit.Success)
            {
                int pos = "一二三四1234".IndexOf(visit.Groups[1].Value[0]);
                return pos % 4 + 1;
            }
            if (Has(before, "第四次", "第4次", "四战")) return 4;
            if (Has(before, "第三次", "第3次", "三战")) return 3;
            if (Has(before, "第二次", "第2次", "二战")) return 2;
            if (Has(before, "第一次", "第1次", "初战")) return 1;
            return 0;
        }

        // Repeated names default to their first appearance, never to an inferred save time.
        static int Resolve(int rank, string raw, string s, int start, int end)
        {
            switch (rank)
            {
                case 1: case 27: case 38: case 55: case 68: case 74:
                case 84: case 90: case 114: case 126: break;
                default: return rank;
            }

            int n = Encounter(s.Substring(0, start), s.Substring(end));
            // Explicit first-visit labels have priority over incidental location or item names.
            if (n == 1) return rank;
            bool again = n == 2 || Has(s, "再战", "二战", "第二次", "第2次", "决战", "终战");
            switch (rank)
            {
                case 1:
                    if (Has(s, "开场", "序章")) return 1;
                    return again || Has(s, "梅山", "隐藏", "第六回", "第6回", "138二郎显圣真君") ? 138 : 1;
                case 27:
                    return again || Has(raw, "“虎先锋”", "「虎先锋」", "‘虎先锋’", "\"虎先锋\"") ||
                        Has(s, "斯哈里", "沙门关", "上一代", "老虎先锋", "隐藏", "030虎先锋") ? 30 : 27;
                case 38:
                    if (n == 3 || Has(s, "人种袋", "三战", "第三次", "第3次", "069赤尻马猴")) return 69;
                    return again || Has(s, "安身寺", "浮屠界", "048赤尻马猴") ? 48 : 38;
                case 55:
                    return again || Has(s, "精魄", "蒲团", "山路尽头", "056不白") ? 56 : 55;
                case 68:
                    return again || Has(s, "最终", "第二阶段", "第2阶段", "070黄眉") ? 70 : 68;
                case 74:
                    return again || Has(s, "黄花观", "紫云山", "壁画", "092黑手道人") ? 92 : 74;
                case 84:
                    return again || Has(s, "泥潭", "泥地", "085猪八戒") ? 85 : 84;
                case 90:
                    if (Has(s, "初遇", "金光苑", "天王殿")) return 90;
                    return again || Has(s, "青嶂道", "花果山", "第六回", "第6回", "124王灵官") ? 124 : 90;
                case 114:
                    if (Has(s, "精魄", "翠云殿", "铁球", "拾取")) return 114;
                    return Duo.IsMatch(raw) ||
                        Has(s, "璧水洞", "炼魔坑", "双人", "119兴烘掀") ? 119 : 114;
                case 126:
                    if (n == 4 || Has(s, "132毒统领", "第四次", "第4次")) return 132;
                    if (n == 3 || Has(s, "131毒统领", "第三次", "第3次")) return 131;
                    if (n == 2 || Has(s, "127毒统领")) return 127;
                    if (Has(s, "见鹿林")) return Has(s, "右") ? 132 : 131;
                    return Has(s, "青嶂道") && Has(s, "左") ? 127 : 126;
                default: return rank;
            }
        }

        // The first named opponent in the title wins. At the same position take the longest name.
        public static int Rank(string title)
        {
            if (String.IsNullOrWhiteSpace(title)) return Int32.MaxValue;
            string s = Compact(title);
            for (int i = 0; i < s.Length; ++i)
            {
                List<MatchKey> group;
                if (!Index.TryGetValue(s[i], out group)) continue;
                foreach (var key in group)
                {
                    int end = i + key.Text.Length;
                    if (end > s.Length || String.CompareOrdinal(s, i, key.Text, 0, key.Text.Length) != 0) continue;
                    // Avoid treating ordinary warnings such as “这个档不能删除” as the spirit 不能.
                    if (key.First == 59 && end < s.Length && "删动用覆还恢读丢错跳".IndexOf(s[end]) >= 0) continue;
                    return Resolve(key.First, title, s, i, end);
                }
            }
            return Int32.MaxValue;
        }
    }
}
