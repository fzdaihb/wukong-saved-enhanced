using System;
using System.Threading;
using System.Windows.Forms;

namespace WuKong_Saved_Backup_Recover
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var single = new Mutex(true, @"Local\WukongSingle_6198B052_1_3", out first))
            {
                if (!first)
                {
                    MessageBox.Show("单档增强版已在运行，请使用已打开的窗口。", "存档工具");
                    return;
                }
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new Main());
                }
                catch (Exception err) { MessageBox.Show(err.Message, "存档工具启动或运行出错"); }
                finally { single.ReleaseMutex(); }
            }
        }
    }
}
