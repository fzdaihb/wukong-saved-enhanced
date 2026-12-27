using System;
using System.IO;
using System.Drawing;
using System.Media;
using System.Collections.Generic;
using System.Windows.Forms;

namespace WuKong_Saved_Backup_Recover.Properties
{
    // Original assets are stored verbatim as manifest resources, with no sidecar dependencies.
    internal static class Resources
    {
        static readonly Dictionary<string, Bitmap> Images = new Dictionary<string, Bitmap>();
        static SoundPlayer player;
        static Icon icon;
        static Stream Resource(string name)
        {
            var stream = typeof(Resources).Assembly.GetManifestResourceStream("SBR." + name);
            if (stream == null) throw new FileNotFoundException("未找到资源 " + name);
            return stream;
        }

        static Bitmap Image(string id)
        {
            Bitmap image;
            if (!Images.TryGetValue(id, out image))
            {
                using (var source = Resource(id + ".png"))
                using (var loaded = new Bitmap(source)) image = new Bitmap(loaded);
                Images.Add(id, image);
            }
            return image;
        }

        internal static void PlayOpen()
        {
            if (player == null) player = new SoundPlayer(Resource("open.wav"));
            player.Play();
        }

        internal static Icon AppIcon
        {
            get
            {
                if (icon == null)
                {
                    try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                    catch (Exception) { icon = SystemIcons.Application; }
                }
                return icon ?? SystemIcons.Application;
            }
        }

        internal const string ModifierContact = "老戴  ·  fzdaihb@163.com";
        internal const string ModifierCredit = "增强版修改者  " + ModifierContact;

        internal static string About
        {
            get
            {
                using (var text = new StreamReader(Resource("LICENSE")))
                    return "《黑神话：悟空》存档工具 · 单档增强版 1.10\r\n"
                        + "基于 ZJHCOFI 的开源版本 v1.2 独立修改，非原作者发布。\r\n"
                        + "https://github.com/ZJHCOFI/wukong-saved\r\n"
                        + ModifierCredit + "\r\n\r\n"
                        + "Ctrl+F11  选择单个档位，或将当前账号的全部编号存档备份为一份。\r\n"
                        + "备份时按修改时间从新到旧排列，最新档位标为“当前”。并列最新时请核对档号。\r\n"
                        + "Ctrl+F12  选择一个档位，或选择“全部档位”还原当前账号在本备份中的全部编号存档。\r\n"
                        + "在“搜索名称”中输入部分文字即可筛选，点击“清空”可恢复当前分类的列表。\r\n"
                        + "点击“备份名称”或“备份时间”表头可排序，再次点击可反向排列。\r\n"
                        + "新旧手动备份均可改名和移除，操作范围为整份备份，包含其中的所有账号。\r\n"
                        + "每个被覆盖的档位分别保存在“还原前”。可勾选多份或全选当前结果，再点“批量删除”。\r\n"
                        + "批量删除不进入回收站。若希望保留文件，可单独使用“移除”。\r\n"
                        + "备份前请等游戏保存结束。请退回游戏标题界面，等自动保存结束后即可还原。\r\n\r\n"
                        + text.ReadToEnd();
            }
        }

        internal const string Paths =
            @"在 Steam 库右键点击游戏，选择“管理” → “浏览本地文件”。" + "\r\n\r\n" +
            @"点击主界面的“选择路径”，选择 BlackMythWukong\b1\Saved，也可以选择游戏安装目录。" + "\r\n\r\n" +
            @"在主界面勾选一个账号。工具仅识别 SaveGames\账号\ArchiveSaveFile.编号.sav。" + "\r\n\r\n" +
            @"SBR_SaveGamesBackup  手动备份，可改名、还原或移除" + "\r\n" +
            @"SBR_SingleSlot\Manual  单档或多档备份，可改名、还原或移除" + "\r\n" +
            @"SBR_SingleSlot\Auto  还原前的进度，可移除或永久删除" + "\r\n" +
            @"SBR_SingleSlot\Removed  可找回的已移除备份" + "\r\n\r\n" +
            @"移除后，把对应备份的整个文件夹移回原目录即可找回。" + "\r\n" +
            @"Removed → Manual，Removed\Legacy → SBR_SaveGamesBackup，Removed\Auto → Auto。" + "\r\n" +
            @"请勿覆盖已有备份。永久删除的自动副本不会进入 Removed。";
        internal static Bitmap logo_2 { get { return Image("logo_2"); } }
        internal static Bitmap logo_2_light { get { return Image("logo_2_light"); } }
        internal static Bitmap minimized_btn { get { return Image("minimized_btn"); } }
        internal static Bitmap minimized_btn_light { get { return Image("minimized_btn_light"); } }
        internal static Bitmap quit_btn { get { return Image("quit_btn"); } }
        internal static Bitmap quit_btn_light { get { return Image("quit_btn_light"); } }
        internal static Bitmap wukong_bg { get { return Image("wukong_bg"); } }
        internal static Bitmap wukong_heishenhua { get { return Image("wukong_heishenhua"); } }
        internal static Bitmap wukong_monkey { get { return Image("wukong_monkey"); } }
        internal static Bitmap wukong_monkey_light { get { return Image("wukong_monkey_light"); } }
        internal static Bitmap wukong_title { get { return Image("wukong_title"); } }
        internal static Bitmap wukong_title_en { get { return Image("wukong_title_en"); } }
        internal static Bitmap wukong_title_light { get { return Image("wukong_title_light"); } }
        internal static Bitmap wukong_title_light_en { get { return Image("wukong_title_light_en"); } }
    }
}
