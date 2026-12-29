using System;
using System.Collections.Generic;
using System.Text;

namespace WuKong_Saved_Backup_Recover
{
    // Search only. The route IDs below refer to the unchanged 1.11 RouteOrder table.
    // A shared word can point to several IDs. Do not traverse the graph transitively.
    internal static class AliasSearch
    {
        sealed class Key
        {
            internal readonly string Text;
            internal readonly List<int> Ids = new List<int>();
            internal Key(string text) { Text = text; }
        }

        static readonly Dictionary<string, Key> ByWord = new Dictionary<string, Key>(StringComparer.Ordinal);
        static readonly Dictionary<char, List<Key>> ByFirst = new Dictionary<char, List<Key>>();
        static readonly int[] Empty = new int[0];
        static int maxId;

        static AliasSearch()
        {
            RegisterCatalog();
            foreach (var group in ByFirst.Values)
                group.Sort((x, y) => y.Text.Length.CompareTo(x.Text.Length));
        }

        // Normalize only name separators. Do not interpret wildcards, regexes or file metadata.
        static string Fold(string value)
        {
            if (value.IndexOf('（') >= 0)
                value = value.Replace("（合称）", "").Replace("（攻略异名）", "").Replace("（剧情解读）", "")
                    .Replace("（剧情推断）", "").Replace("（头目）", "").Replace("（民间传说）", "");
            var s = new StringBuilder(value.Length);
            foreach (char c in value)
            {
                if (Char.IsWhiteSpace(c) || "·•・-—_+＋（）()".IndexOf(c) >= 0) continue;
                if (c >= '０' && c <= '９') s.Append((char)(c - '０' + '0'));
                else if (c >= '①' && c <= '④') s.Append((char)(c - '①' + '1'));
                else s.Append(c);
            }
            return s.ToString();
        }

        static void Add(int id, string name, string words)
        {
            maxId = Math.Max(maxId, id);
            foreach (string word in (name + "|" + words).Split('|'))
            {
                string text = Fold(word);
                if (text.Length == 0) continue;
                Key key;
                if (!ByWord.TryGetValue(text, out key))
                {
                    ByWord[text] = key = new Key(text);
                    List<Key> group;
                    if (!ByFirst.TryGetValue(text[0], out group))
                        ByFirst[text[0]] = group = new List<Key>();
                    group.Add(key);
                }
                if (!key.Ids.Contains(id)) key.Ids.Add(id);
            }
        }

        static bool[] Include(bool[] hits, Key key)
        {
            if (hits == null) hits = new bool[maxId + 1];
            foreach (int id in key.Ids) hits[id] = true;
            return hits;
        }

        // Returns null for plain queries. Exact nicknames outrank fragments of other names.
        internal static bool[] ForQuery(string term)
        {
            if (String.IsNullOrEmpty(term)) return null;
            string q = Fold(term);
            // Pasted cells may include a source qualifier or the individual-use marker.
            if (q.StartsWith("※", StringComparison.Ordinal)) q = q.Substring(1);
            Key exact;
            if (ByWord.TryGetValue(q, out exact)) return Include(null, exact);
            if (q.Length > 2 && (q[0] == '“' || q[0] == '「' || q[0] == '‘' || q[0] == '"') &&
                ("”」’".IndexOf(q[q.Length - 1]) >= 0 || q[q.Length - 1] == '"'))
            {
                q = q.Substring(1, q.Length - 2);
                if (q == "虎先锋") q = "老虎先锋";
                if (ByWord.TryGetValue(q, out exact)) return Include(null, exact);
            }
            if (q.Length > 2)
            {
                if (q.StartsWith("精魄", StringComparison.Ordinal) || q.StartsWith("精魂", StringComparison.Ordinal))
                    q = q.Substring(2);
                else if (q.EndsWith("精魄", StringComparison.Ordinal) || q.EndsWith("精魂", StringComparison.Ordinal))
                    q = q.Substring(0, q.Length - 2);
                if (ByWord.TryGetValue(q, out exact)) return Include(null, exact);
            }
            // Unregistered single characters and punctuation retain literal-only search.
            if (q.Length < 2 || q == "精魄" || q == "精魂") return null;
            foreach (char c in q) if (c < '\u3400' || c > '\u9fff') return null;
            bool[] hits = null;
            foreach (var key in ByWord.Values)
                if (key.Text.IndexOf(q, StringComparison.Ordinal) >= 0)
                    hits = Include(hits, key);
            return hits;
        }

        static bool Ignore(string s, string key, int start, int end)
        {
            // Standalone names that also occur in common notes or location labels.
            if (key == "不能" && end < s.Length && "删动用覆还恢读丢错跳".IndexOf(s[end]) >= 0) return true;
            if (key == "土地" && end < s.Length && s[end] == '庙') return true;
            if (key == "鹿" && ((start > 0 && s[start - 1] == '见') ||
                (end < s.Length && s[end] == '林'))) return true;
            return false;
        }

        // Use the existing interpretation of a repeated canonical name when the note
        // supplies an encounter. For a shared nickname keep every direct candidate.
        static int Specific(Key key, string note, string text, int start, int end)
        {
            if (key.Ids.Count == 1) return key.Ids[0];
            if (key.Text == "虎先锋")
            {
                // The leading character of a longer name (e.g. 初代虎先锋) was handled first.
                if (text.Contains("斯哈里") || text.Contains("斯哈哩") || text.Contains("沙门关") ||
                    text.Contains("上一代") || text.Contains("隐藏虎先锋") ||
                    (start > 0 && end < text.Length && "「‘\"“".IndexOf(text[start-1]) >= 0 &&
                     "」’\"”".IndexOf(text[end]) >= 0)) return 30;
                return RouteOrder.Rank(note) == 30 ? 30 : 27;
            }
            switch (key.Text)
            {
                case "二郎显圣真君": case "赤尻马猴": case "不白": case "黄眉":
                case "黑手道人": case "猪八戒": case "王灵官": case "毒统领":
                case "兴烘掀掀烘兴": case "掀烘兴兴烘掀":
                    int rank = RouteOrder.Rank(note);
                    if (key.Ids.Contains(rank) && (rank != key.Ids[0] ||
                        key.Text == "二郎显圣真君")) return rank;
                    break;
            }
            return 0;
        }

        // Scan all opponents, consuming the longest name at each position. For example
        // 沙二郎 is never re-read as 二郎, and 金大头 is never re-read as 大头.
        internal static int[] InNote(string note)
        {
            string text = Fold(note);
            List<int> ids = null;
            for (int i = 0; i < text.Length; ++i)
            {
                List<Key> group;
                if (!ByFirst.TryGetValue(text[i], out group)) continue;
                foreach (var key in group)
                {
                    int end = i + key.Text.Length;
                    if (end > text.Length ||
                        String.CompareOrdinal(text, i, key.Text, 0, key.Text.Length) != 0) continue;
                    if (!Ignore(text, key.Text, i, end))
                    {
                        if (ids == null) ids = new List<int>();
                        int specific = Specific(key, note, text, i, end);
                        if (specific > 0) ids.Add(specific);
                        else ids.AddRange(key.Ids);
                    }
                    i = end - 1;
                    break;
                }
            }
            return ids == null ? Empty : ids.ToArray();
        }

        // Display names, community names, reference terms and spirit techniques.
        // SearchNames.tsv is a readable copy for users and the regression tests.
        static void RegisterCatalog()
        {
            Add(1, "二郎显圣真君", "二郎神|杨戬|二郎|杨二郎|真君|三眼仔|二郎真君|显圣真君|清源妙道真君|开场二郎显圣真君|序章二郎显圣真君|开场二郎|序章二郎");
            Add(2, "牯护院", "青牛怪|青牛巨妖|山门使|青牛");
            Add(3, "广智", "火刀狼|刀狼|广智师兄|救命恩人|刀狼教头|广智救我|赤潮");
            Add(4, "幽魂", "大头|蓝大头|大头和尚|蓝皮大头|大头娃娃|大头宝宝|大头佛|大头儿子|灭霸幽魂|青色大头和尚|大头娃|蓝色大头|头槌|头锤|铁头功|磕头|禅击");
            Add(5, "灵虚子", "白狼|大狗|后院大狗|萨摩耶灵虚子|苍狼精|萨摩耶");
            Add(6, "波里个浪", "青蛙|蛤蟆|巨型呱呱|波波浪浪|绿皮青蛙|绿皮大青蛙|呱呱|巧舌");
            Add(7, "广谋", "头包广谋|广智的师弟|召毒蛇的和尚|袖蛇");
            Add(8, "白衣秀士", "白衣|蛇精|蛇妖|梅山兄弟之一|梅山兄弟");
            Add(9, "金池长老", "金池|金大头|金色大头|大头和尚|金色大头和尚|牙签灭霸|观音禅院老住持|金色大头佛");
            Add(10, "黑风大王", "黑熊|黑熊精|黑风怪|熊罴怪|黑大王");
            Add(11, "狼刺客", "掷飞刀的狼妖|飞刀狼|追魂");
            Add(12, "黑熊精", "黑熊|大黑熊|黑风怪|熊罴怪|黑风大王");
            Add(13, "浪里个波", "雷蛙|电蛙|雷电蛙");
            Add(14, "地狼", "细犬|猎犬|头上长灵芝的猎犬|快意");
            Add(15, "鼠弩手", "弩手|四羽军弩手|四羽军|强弩");
            Add(16, "沙国王＋沙二郎", "沙国王父子|沙二郎又叫二王子|沙国王|沙二郎|二王子|沙王父子|敲山");
            Add(17, "石双双", "石头怪|石女|石精|窝心脚");
            Add(18, "石母", "石精|黄风岭山神|石子之母");
            Add(19, "石中人", "石头人|奸商|黄风岭土地|碧尘");
            Add(20, "骨悚然", "开路将军|定风庄大巫|大巫|退鬼");
            Add(21, "石先锋", "石头人");
            Add(22, "石敢当", "石头人|佛头石怪");
            Add(23, "鼠司空", "鼠法师|雷杖法师|鼠妖法师|奉祭");
            Add(24, "百目真人", "立杖放红光的道士|沸血");
            Add(25, "沙大郎", "大郎|大王子|英武将军|沙国王的长子");
            Add(26, "疾蝠", "蝙蝠|蝠妖|抖翅");
            Add(27, "虎先锋", "虎哥|虎兄|血池虎先锋|虎大郎|大猫猫|第二代虎先锋|虎神|卧虎寺虎先锋|新虎先锋|二代虎先锋|现任虎先锋|虎哥哥");
            Add(28, "狸侍长", "地窖五剑圣|五剑圣|双刀狸妖|剖心");
            Add(29, "黄袍员外", "醉猪|醉酒猪|猪哥|野猪精|梅山兄弟之一|喝醉的猪|梅山兄弟");
            Add(30, "“虎先锋”", "虎先锋|老虎先锋|虎爹|虎爸爸|虎爸|初代虎先锋|虎父|斯哈里国虎先锋|斯哈哩国虎先锋|上一代虎先锋|第一代虎先锋|隐藏虎先锋|虎先锋爸爸|虎先锋父亲");
            Add(31, "蝜蝂", "大甲虫|大虫子|巨虫|黄金国大虫子|负版|黄金国大甲虫");
            Add(32, "小骊龙", "西北锤王|济渎龙王|泾河龙王次子|双锤龙|四渎龙王|四渎龙神");
            Add(33, "赤髯龙", "红胡子龙|河渎龙王|泾河龙王四子|四渎龙王|四渎龙神");
            Add(34, "鼠禁卫", "黄风大圣的暗卫|红袍鼠卫|暗卫|剐肉");
            Add(35, "虎伥", "刀客|虎怅|石桥刀客|快刀");
            Add(36, "疯虎", "虎弟|井底疯虎|虎二郎|卧虎寺虎先锋之弟|井底老虎|虎弟弟|拔山");
            Add(37, "黄风大圣", "黄风怪|黄风大王|黄鼠狼|黄毛貂鼠|国师");
            Add(38, "赤尻马猴（一）", "赤尻马猴|马猴|红屁股猴|红屁股吗喽|影神图诗称马流|马流|玄渊");
            Add(39, "巡山鬼", "夜叉族|巡山小妖|迅跃");
            Add(40, "亢金龙", "白龙|冰湖白龙|亢金星君的龙形|冰湖小白龙母|冰湖小白龙|龙形亢金星君");
            Add(41, "魔将·莲眼", "莲眼|神魂·四将|四将|四魔将");
            Add(42, "鼠都尉", "双头鼠|自爆鼠|灰蛰");
            Add(43, "夜叉奴", "丑奴|摧伤");
            Add(44, "菇男", "蘑菇精|男菇怪|转团");
            Add(45, "戒刀僧", "剃度的夜叉|开刀");
            Add(46, "魔将·妙音", "妙音|神魂·一将|一将|四足巨兽|四魔将");
            Add(47, "隼居士", "华隼居士|海东青|扇阴风");
            Add(48, "赤尻马猴（二）", "赤尻马猴|马猴|红屁股猴|红屁股吗喽|影神图诗称马流|马流|玄渊");
            Add(49, "亢金星君", "亢金|龙女|星君|亢金龙的人形|白衣龙女|人形亢金龙");
            Add(50, "青背龙", "钓鱼佬|钓鱼龙|钓鱼的龙|江渎龙王|泾河龙王三子|四渎龙王|四渎龙神");
            Add(51, "无量蝠", "蝙蝠精|大蝙蝠|霜刀");
            Add(52, "辰龙", "老龙|种地的老龙|老登|六六村药农|药农|种药的龙");
            Add(53, "寅虎", "铁匠|寅虎老师|寅虎师傅|虎师傅|六六村铁匠|乌川|虎铁匠");
            Add(54, "赤发鬼", "夜叉族|红发弓手|阴箭");
            Add(55, "不白（一）", "不白|白脸小丑|戏班丑角|黄眉弟子|丑角");
            Add(56, "不白（二）", "不白|白脸小丑|戏班丑角|黄眉弟子|丑角|不白精魄|精魄不白|硬骨");
            Add(57, "浪里个浪", "冰蛙|冰青蛙");
            Add(58, "老人参精", "人参精|老人参|根生");
            Add(59, "不能", "小西天拳王|拳王|黄眉门下二师兄|二师兄|黄眉二师兄|老拳");
            Add(60, "鸦香客", "卦师|寒香");
            Add(61, "翠笠武师", "斗笠和尚|斗笠男|斗笠人|梅山兄弟之一|瓜田斗笠和尚|梅山兄弟");
            Add(62, "魔将·妄相", "妄相|魔将·妄想|神魂·三将|三将|妄想|四魔将");
            Add(63, "魔将·劫波", "劫波|神魂·二将|二将|四魔将");
            Add(64, "海上僧", "双马尾|双马尾哥|触手怪|何罗鱼怪|皓霜|何罗鱼");
            Add(65, "泥塑金刚", "四足塑像|喷火金刚|劫火");
            Add(66, "不空", "书生|杀狐书生|黄眉门下大师兄|大师兄|黄眉大师兄|瞬身");
            Add(67, "不净", "胖和尚|黄眉门下三师兄|三师兄|黄眉三师兄|持戒");
            Add(68, "黄眉（一）", "黄眉|黄眉老祖|黄眉怪|黄眉大王|黄眉老佛|黄眉爷爷|弥勒座前司磬童子|司磬童子");
            Add(69, "赤尻马猴（三）", "赤尻马猴|马猴|红屁股猴|黑翼马猴|影神图诗称马流|马流|玄渊|红屁股吗喽");
            Add(70, "黄眉（二）", "黄眉|黄眉老祖|黄眉怪|黄眉大王|黄眉老佛|黄眉爷爷|弥勒座前司磬童子|司磬童子");
            Add(71, "二姐", "蜘蛛二姐|蜘蛛精二姐|紫蛛儿的二女儿");
            Add(72, "幽灯鬼", "青面夜叉|提灯夜叉|点鬼火");
            Add(73, "怪茧", "大茧|巨茧|大虫茧");
            Add(74, "黑手道人（一）", "黑手道人|多手怪|黑手|梅山兄弟之一|梅山兄弟");
            Add(75, "虫校尉", "甲虫校尉|飞蛰");
            Add(76, "琴螂仙", "琴螂原体|宝箱房后的巨虫|仙秽");
            Add(77, "蝎太子", "蝎子精|蝎驸马|毒敌大王之子|倒马毒");
            Add(78, "傀蛛士", "蜘蛛操纵的傀儡|毒搔");
            Add(79, "百足虫", "西瓜虫|大号西瓜虫|蜷身");
            Add(80, "右手虫", "大手|蜂形巨虫");
            Add(81, "小黄龙", "小黄|黄老师|淮渎龙王|泾河龙王长子|金岚|四渎龙神之首|小黄龙老师|四渎龙王|四渎龙神");
            Add(82, "儡蜱士", "驼背拄杖|鸣虫");
            Add(83, "波里个波", "毒蛙|毒蛤蟆");
            Add(84, "猪八戒（一）", "猪八戒|八戒|老猪|二师兄|猪悟能|猪刚鬣|天蓬元帅|净坛使者");
            Add(85, "猪八戒（二）", "猪八戒|八戒|老猪|二师兄|猪悟能|猪刚鬣|天蓬元帅|净坛使者");
            Add(86, "蜻蜓精", "弓箭手|乱箭");
            Add(87, "紫蛛儿", "蜘蛛夫人|老蜘蛛|老蜘蛛精|紫衣仙女|盘丝洞六姐妹的母亲");
            Add(88, "虫总兵", "甲虫总兵|屠暴");
            Add(89, "蛇捕头", "虎头妖|虎妖|虎头长颈|虎啸");
            Add(90, "王灵官（初遇）", "王灵官|灵官|纠察灵官|都天纠察大灵官|太乙雷声应化尊|王恶|王善|都天大灵官");
            Add(91, "蘑女", "蘑菇精|菇女|飘蓬");
            Add(92, "黑手道人（二）", "黑手道人|黑手|多手怪|梅山兄弟之一|梅山兄弟");
            Add(93, "青冉冉", "树精|树妖|柏树精|翠立");
            Add(94, "毒敌大王", "蝎子王|蝎子精|大蝎子|毒蝎大王|蝎太子之父");
            Add(95, "蛇司药", "蛇妖|洒药");
            Add(96, "靡道人", "面具道士|糜道人|藕雹");
            Add(97, "晦月魔君", "鸡哥|大公鸡|昴日星官|昴日鸡");
            Add(98, "百眼魔君", "多目怪|蜈蚣精|大蜈蚣|百目魔君|黄花观主");
            Add(99, "皓斧力士", "牛哥|牛牛|牛头人|牛魔王部下|梅山兄弟");
            Add(100, "褐铁战车", "五行车|战车|五行战车");
            Add(101, "石父", "石头人|山神|石子之父|夯力");
            Add(102, "黑脸鬼", "阴兵·黑脸鬼|枉死城鬼差|炼刃");
            Add(103, "灰铜战车", "五行车|战车|五行战车");
            Add(104, "急如火＋快如风", "光头脑壳|牛头脑壳|急如火|快如风|快如风＋急如火");
            Add(105, "鳖宝", "倒骑火药锤的小妖|冲天");
            Add(106, "燧统领", "石头人|磐立");
            Add(107, "损坏的五行战车", "坏战车|马哥那辆车|五行战车|马哥|马天霸|黯雷|损毁战车|坏车|五行车|战车");
            Add(108, "地罗刹", "盾牌怪|重盾");
            Add(109, "雾里云＋云里雾", "云里雾·雾里云|云里雾|雾里云|雾里云·云里雾|举火");
            Add(110, "火焰山土地", "土地|土地公|舔狗|烧炉童子|铁扇公主的师弟");
            Add(111, "阴阳鱼", "大鱼|大鲶鱼|黑鲶鱼|黑阴鱼|白阳鱼");
            Add(112, "红银战车", "五行车|战车|五行战车");
            Add(113, "九叶灵芝精", "灵芝精|大灵芝|九叶红灵芝|群生");
            Add(114, "兴烘掀·掀烘兴", "大铁球|钉刺球|铁球|兴烘掀|掀烘兴|掀烘兴·兴烘掀|合体");
            Add(115, "燧先锋", "火石头|石头人|烽燧");
            Add(116, "火灵元母", "四只手的骨头怪|4个手的骨头怪|四个手的骨头怪|虫后");
            Add(117, "赤金战车", "五行车|战车|五行战车");
            Add(118, "波浪浪", "火蛙|火青蛙");
            Add(119, "兴烘掀＋掀烘兴", "大铁球|钉刺球|铁球|兴烘掀|掀烘兴|掀烘兴＋兴烘掀");
            Add(120, "牯都督", "牛头怪|牛妖|牯都尉|老牯|犇犇");
            Add(121, "璧水金睛兽", "金睛兽|避水金睛兽|碧水金睛兽|壁水金睛兽|牛魔王的坐骑");
            Add(122, "红孩儿", "圣婴|牛圣婴|圣婴大王|善财童子");
            Add(123, "夜叉王", "红孩儿二阶段|夜叉王子转世|红孩儿第二阶段|夜叉王子");
            Add(124, "王灵官（决战）", "王灵官|灵官|纠察灵官|都天纠察大灵官|太乙雷声应化尊|王恶|王善|都天大灵官");
            Add(125, "跳浪蛟", "蛟龙");
            Add(126, "毒统领（一）", "毒统领|毒石头人");
            Add(127, "毒统领（二）", "毒统领|毒石头人");
            Add(128, "金甲犀", "犀牛|犀牛精|金甲犀牛");
            Add(129, "浪波波", "石蛙|石蛤蟆|红蛤蟆");
            Add(130, "步云鹿", "鹿|鹿精");
            Add(131, "毒统领（三）", "毒统领|毒石头人");
            Add(132, "毒统领（四）", "毒统领|毒石头人");
            Add(133, "水木兽", "河马|大河马|木头河马");
            Add(134, "凤翅将军", "大蚂蚱|蚂蚱|蚱蜢|大蝗虫|蛐蛐");
            Add(135, "碧臂螂", "螳螂|螳螂精|大螳螂|碧螳螂");
            Add(136, "石子", "拍手的石头人|发光石头人|石父和石母的孩子|拍手石头人");
            Add(137, "大石敢当", "巨型石怪");
            Add(138, "二郎显圣真君", "二郎神|杨戬|二郎|杨二郎|真君|梅山二郎|三眼仔|二郎真君|显圣真君|清源妙道真君|梅山二郎显圣真君|隐梅山二郎显圣真君|梅山二郎神|隐藏二郎");
            Add(139, "四大天王", "四大金刚|持国天王|增长天王|广目天王|多闻天王");
            Add(140, "二郎神", "杨戬|二郎|狮子形态|青狮形态|三眼仔|二郎显圣真君|青面獠牙兽|二郎神法天象地|青狮");
            Add(141, "石猿", "石猴|青穹");
            Add(142, "大圣残躯", "大圣|猴哥|大圣爷|残躯|孙悟空|齐天大圣|美猴王");
        }
    }
}
