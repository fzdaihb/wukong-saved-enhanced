using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using WuKong_Saved_Backup_Recover.Properties;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace WuKong_Saved_Backup_Recover
{
    public partial class Main : Form
    {
        // 编写时间：2024.08.25
        // 更新时间：2024.08.27 18:00
        // Edit by ZJHCOFI
        // 博客Blog：https://zjhcofi.com
        // Github：https://github.com/zjhcofi
        // 功能：《黑神话：悟空》存档快速备份及还原工具
        // 单档增强版 1.3：保留原窗体，快捷键改为 Windows 原生 API，无外置插件。
        // 开源协议：BSD 3-Clause “New” or “Revised” License (https://choosealicense.com/licenses/bsd-3-clause/)
        // 原项目（增强版独立维护）：https://github.com/zjhcofi/wukong-saved
        // =====更新日志=====
        // 2024.08.25 10:00
        // 1、第一个版本发布
        // 2024.08.26 21:00
        // 1、优化了界面
        // 2、新增了<删除>存档备份的功能
        // 3、修复了一个致命漏洞
        // 2024.08.27 18:00
        // 1、优化了判断逻辑
        // 2、新增了<重命名>存档备份的功能
        // 3、新增了存档(重)命名时去除非法字符的功能
        // ==================

        public Main()
        {
            InitializeComponent();
        }

        //窗体移动相关的变量声明及赋值
        private bool bool_Moving = false;
        private Point oldMousePosition;

        //判断变量声明
        private bool bool_ConfigStatus = false; //配置文件或游戏存档路径状态

        const string str_SoftwareVersion = "1.18";
        BackupOrder backupOrder = BackupOrder.Route;
        GamePaths.Location activePath;
        string lookupHint = ""; // Keep unresolved evidence even when the displayed field is blank.

        //事件：窗体加载
        private void Main_Load(object sender, EventArgs e)
        {
            //事件委托
            pictureBox_Btn_Quit.MouseMove += new MouseEventHandler(pictrueBox_MouseMove);
            pictureBox_Btn_Minimized.MouseMove += new MouseEventHandler(pictrueBox_MouseMove);
            pictureBox_WuKong_Monkey.MouseMove += new MouseEventHandler(pictrueBox_MouseMove);
            pictureBox_WuKong_Text.MouseMove += new MouseEventHandler(pictrueBox_MouseMove);
            pictureBox_SBR_Logo.MouseMove += new MouseEventHandler(pictrueBox_MouseMove);
            label_SBR_creditor.MouseMove += new MouseEventHandler(label_MouseMove);
            label_SBR_version.MouseMove += new MouseEventHandler(label_MouseMove);
            //图片加载相关
            pictureBox_WuKong_bg.Controls.Add(label_SBR_title_GameName);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_title_SBRName);
            pictureBox_WuKong_bg.Controls.Add(label_SplitLine_1);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_list_KuaiJieJian);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_list_GongNengLieBiao);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_list_F11);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_list_F11_Info);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_list_F12);
            pictureBox_WuKong_bg.Controls.Add(label_SBR_list_F12_Info);
            pictureBox_WuKong_bg.Controls.Add(pictureBox_WuKong_Monkey);
            pictureBox_WuKong_bg.Controls.Add(pictureBox_WuKong_HeiShenHua);
            pictureBox_WuKong_bg.Controls.Add(pictureBox_WuKong_Text);
            pictureBox_WuKong_bg.Controls.Add(pictureBox_SBR_Logo);
            pictureBox_WuKong_bg.Controls.Add(button_SBR_switch_F11);
            pictureBox_WuKong_bg.Controls.Add(button_SBR_switch_F12);
            pictureBox_Btn_Quit.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox_Btn_Minimized.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox_WuKong_bg.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox_WuKong_Monkey.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox_WuKong_Text.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox_WuKong_HeiShenHua.SizeMode = PictureBoxSizeMode.StretchImage;
            pictureBox_SBR_Logo.SizeMode = PictureBoxSizeMode.StretchImage;
            //鼠标停留初始提示
            toolTip_info.SetToolTip(pictureBox_Btn_Quit, "退出");
            toolTip_info.SetToolTip(pictureBox_Btn_Minimized, "最小化");
            // Only the two application shortcuts are used. No third-party input hook.
            label_SBR_version.Text = "单档增强版 1.18  •  基于 v1.2";
            checkedListBox_SBR_Default_SaveUser.ItemCheck += AccountChecked;
            SetAvailability(false);
            if (!LoadOptions(ConfigPath) &&
                !LoadOptions(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SBR.xml")))
                DisplayPath(GamePaths.Locate(String.Empty), null);
            RegisterShortcuts();
        }

        // Keep the original combinations. F12 is reserved for debuggers by Windows,
        // so only Ctrl+F11 is registered. Check the F12 chord without installing a hook.
        const int WmHotkey = 0x0312;
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int key);

        bool busy, changingAccount, registered11, previous12;
        readonly Timer chordTimer = new Timer { Interval = 30 };

        static bool Down(Keys key) { return GetAsyncKeyState((int)key) < 0; }

        void RegisterShortcuts()
        {
            const uint controlNoRepeat = 0x0002 | 0x4000;
            registered11 = RegisterHotKey(Handle, 11, controlNoRepeat, (uint)Keys.F11);
            chordTimer.Tick += delegate
            {
                bool pressed = Down(Keys.F12);
                bool initial = pressed && !previous12;
                previous12 = pressed;
                if (initial && Down(Keys.ControlKey) && !Down(Keys.Menu) && !Down(Keys.ShiftKey)
                    && !Down(Keys.LWin) && !Down(Keys.RWin) && !busy && Enabled && !IsDisposed)
                    ShowSlots(false);
            };
            chordTimer.Start();
            if (!registered11)
                MessageBox.Show(this, "Ctrl+F11 已被占用。请关闭原版或占用快捷键的程序，再重启增强版。\r\n仍可在本窗口使用 Ctrl+F11 或点击“应用”。", "快捷键提示");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey && m.WParam == (IntPtr)11)
            {
                if (Enabled && !busy && !IsDisposed)
                    BeginInvoke((Action)delegate { if (Enabled && !busy && !IsDisposed) ShowSlots(true); });
                return;
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message m, Keys data)
        {
            // In the main form, handle even very short Ctrl+F12 keystrokes.
            if (data == (Keys.Control | Keys.F12))
            {
                if (!previous12)
                {
                    previous12 = true;
                    ShowSlots(false);
                }
                return true;
            }
            if (data == (Keys.Control | Keys.F11))
            {
                if (!registered11) ShowSlots(true);
                return true;
            }
            return base.ProcessCmdKey(ref m, data);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            chordTimer.Stop();
            chordTimer.Dispose();
            if (registered11) UnregisterHotKey(Handle, 11);
            base.OnFormClosed(e);
        }

        static string ConfigPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WukongSingle", "Options.xml"); }
        }

        void SetAvailability(bool ready)
        {
            bool_ConfigStatus = ready;
            PathHint();
            label_SBR_Default_info.Visible = !ready;
            button_SBR_switch_F11.Enabled = button_SBR_switch_F12.Enabled = ready;
            button_SBR_switch_F11.Text = button_SBR_switch_F12.Text =
                ready ? (radioButton_en.Checked ? "APPLY" : radioButton_tc.Checked ? "應用" : "应用")
                      : (radioButton_en.Checked ? "N/A" : "不可用");
        }

        bool LoadOptions(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                var settings = new System.Xml.XmlReaderSettings();
                settings.DtdProcessing = System.Xml.DtdProcessing.Prohibit;
                settings.XmlResolver = null;
                settings.MaxCharactersInDocument = 65536;
                using (var reader = System.Xml.XmlReader.Create(path, settings))
                {
                    XElement root = XElement.Load(reader);
                    string folder = (string)root.Element("Path");
                    var users = root.Element("Users");
                    string preferred = users == null || users.Elements().Count() != 1 ?
                        null : users.Elements().First().Value;
                    // The ordering preference remains valid even when a game has moved.
                    var order = root.Element("BackupOrder");
                    if (order != null && (string)order.Attribute("schema") == "2")
                        backupOrder = BackupList.ParseOrder(order.Value);
                    var marker = root.Element("ConfirmedFolder");
                    GamePaths.Location chosen = null;
                    if (path == ConfigPath && marker != null)
                        chosen = GamePaths.Recall(folder, marker.Value, (string)marker.Attribute("binding"));
                    lookupHint = folder ?? "";
                    var location = chosen ?? GamePaths.Locate(lookupHint);
                    if (!String.Equals(location.Folder, GamePaths.ResolveSelection(folder), StringComparison.OrdinalIgnoreCase))
                        preferred = null;
                    DisplayPath(location, preferred);
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        void SaveOptions()
        {
            if (changingAccount || IsDisposed || activePath == null || !activePath.Usable ||
                !Directory.Exists(activePath.Folder)) return;
            try
            {
                XElement users = new XElement("Users");
                if (checkedListBox_SBR_Default_SaveUser.CheckedItems.Count == 1)
                    users.Add(new XElement("name0", checkedListBox_SBR_Default_SaveUser.CheckedItems[0].ToString()));
                var config = new XElement("SBR_Default", new XElement("Path", activePath.Folder), users,
                    new XElement("BackupOrder", new XAttribute("schema", "2"), backupOrder.ToString()));
                if (activePath.Kind == GamePaths.Source.Manual)
                    config.Add(new XElement("ConfirmedFolder", new XAttribute("binding", activePath.Binding), activePath.Folder));
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                config.Save(ConfigPath);
            }
            catch (Exception err)
            {
                MessageBox.Show(this, "路径和账号仍可用，但无法保存偏好设置。\r\n" + err.Message, "设置");
            }
        }

        void AccountChecked(object sender, ItemCheckEventArgs e)
        {
            if (changingAccount) return;
            changingAccount = true;
            try
            {
                if (e.NewValue == CheckState.Checked)
                    for (int i = 0; i < checkedListBox_SBR_Default_SaveUser.Items.Count; i++)
                        if (i != e.Index && checkedListBox_SBR_Default_SaveUser.GetItemChecked(i))
                            checkedListBox_SBR_Default_SaveUser.SetItemChecked(i, false);
            }
            finally { changingAccount = false; }
            BeginInvoke((Action)SaveOptions);
        }

        void PathHint()
        {
            bool en = radioButton_en.Checked, tc = radioButton_tc.Checked;
            var kind = activePath == null ? GamePaths.Source.Missing : activePath.Kind;
            if (kind == GamePaths.Source.Ambiguous)
                label_SBR_Default_info.Text = en ? "Multiple installs. Click Choose Path." :
                    tc ? "找到多處安裝，請點「選擇路徑」指定。" : "找到多处安装，请点“选择路径”指定。";
            else if (kind == GamePaths.Source.Suggestion)
                label_SBR_Default_info.Text = en ? "Click Choose Path to verify this folder." :
                    tc ? "請點「選擇路徑」確認這是遊戲目錄。" : "请点“选择路径”确认这是游戏目录。";
            else if (kind == GamePaths.Source.Missing)
                label_SBR_Default_info.Text = en ? "Click Choose Path to select the game." :
                    tc ? "未能確認遊戲目錄，請點「選擇路徑」。" : "未能确认游戏目录，请点“选择路径”。";
            else
                label_SBR_Default_info.Text = en ? "No account. Save in game and reselect." :
                    tc ? "已找到 Saved，暫無帳號。請先在遊戲中存檔。" : "已找到 Saved，暂无账号。请先在游戏中存档。";
        }

        void DisplayPath(GamePaths.Location location, string preferred)
        {
            string folder = location.Folder;
            string[] accounts;
            try { accounts = location.Usable ? GamePaths.Accounts(folder) : new string[0]; }
            catch (UnauthorizedAccessException) { accounts = new string[0]; }
            catch (IOException) { accounts = new string[0]; }
            changingAccount = true;
            try
            {
                activePath = location;
                if (folder.Length != 0) lookupHint = folder;
                textBox_SBR_Default_SavePath.Text = folder;
                toolTip_info.SetToolTip(textBox_SBR_Default_SavePath, folder);
                checkedListBox_SBR_Default_SaveUser.Items.Clear();
                foreach (string account in accounts)
                    checkedListBox_SBR_Default_SaveUser.Items.Add(account, account == preferred || accounts.Length == 1);
                SetAvailability(accounts.Length != 0);
            }
            finally { changingAccount = false; }
        }

        // A changed target must not be used for the operation the user just requested.
        // Revalidation itself never saves settings or confirms a suggested directory.
        bool RefreshPath()
        {
            var old = activePath;
            var next = old.Kind == GamePaths.Source.Manual ?
                GamePaths.Recall(old.Folder, old.Folder, old.Binding) : null;
            if (next == null) next = GamePaths.Locate(lookupHint);
            if (next.Kind == old.Kind &&
                String.Equals(next.Folder, old.Folder, StringComparison.OrdinalIgnoreCase)) return true;
            DisplayPath(next, null);
            return false;
        }

        private void button_SBR_Default_SavePath_Click(object sender, EventArgs e)
        {
            RefreshPath();
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.ShowNewFolderButton = false;
                dialog.SelectedPath = activePath.Folder;
                dialog.Description = activePath.Kind == GamePaths.Source.Ambiguous
                    ? @"找到多个游戏目录。请通过启动平台核对，选择实际游戏的 b1\Saved。"
                    : activePath.Kind == GamePaths.Source.Suggestion
                    ? "此位置未经平台确认。请核对盘符，确保不是备份，再点“确定”。\r\n" + activePath.Folder
                    : activePath.Folder.Length > 0
                    ? "请核对游戏安装位置和盘符，确认后会记住此目录。\r\n" + activePath.Folder
                    : @"请选择游戏安装目录或其下的 b1\Saved。不要选择备份副本。";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string selected = GamePaths.ResolveSelection(dialog.SelectedPath);
                    if (selected.Length == 0) throw new IOException(@"请选择游戏安装目录或其下的 b1\Saved。");
                    bool same = String.Equals(selected, activePath.Folder, StringComparison.OrdinalIgnoreCase);
                    var detected = GamePaths.Locate(selected);
                    var chosen = GamePaths.Confirm(selected, detected);
                    bool mismatch = detected.RegisteredRoots.Length != 0 && chosen.Binding != "installed";
                    bool unchanged = same && activePath.Kind == GamePaths.Source.Manual &&
                        chosen.Binding == activePath.Binding;
                    if (!unchanged && (mismatch || chosen.Binding == "custom"))
                    {
                        string reason = mismatch ? "所选位置与平台登记的游戏目录不符。\r\n" +
                            String.Join("\r\n", detected.RegisteredRoots) :
                            "所选位置未检测到游戏程序，可能是存档副本。";
                        if (MessageBox.Show(this, reason + "\r\n\r\n您选择的目录为\r\n" + selected +
                            "\r\n\r\n备份与还原将使用您选择的目录。仍要使用并记住它吗？", "请核对存档目录",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                            return;
                    }
                    string account = same && checkedListBox_SBR_Default_SaveUser.CheckedItems.Count == 1
                        ? checkedListBox_SBR_Default_SaveUser.CheckedItems[0].ToString() : null;
                    DisplayPath(chosen, account);
                    SaveOptions();
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "未更改存档路径"); }
            }
        }

        void ShowSlots(bool backup)
        {
            if (busy || !Enabled) return;
            busy = true;
            try
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate();
                if (!RefreshPath())
                {
                    MessageBox.Show(this, "游戏安装位置或目录状态已变化，本次操作已取消。请核对游戏存档路径和账号。");
                    return;
                }
                if (!bool_ConfigStatus || !activePath.Usable)
                {
                    MessageBox.Show(this, !activePath.Usable ?
                        @"请点“选择路径”，确认游戏安装目录下的 b1\Saved 文件夹。" : "当前目录下暂无可用账号。请先在游戏中保存一次，再点“选择路径”确认。");
                    return;
                }
                if (checkedListBox_SBR_Default_SaveUser.CheckedItems.Count != 1)
                {
                    MessageBox.Show(this, "请先勾选一个游戏账号。");
                    return;
                }
                var store = new SlotStore(activePath.Folder,
                    checkedListBox_SBR_Default_SaveUser.CheckedItems[0].ToString());
                try { Resources.PlayOpen(); } catch (Exception) { /* The sound is optional. */ }
                if (backup)
                {
                    using (var form = new Saved_Backup(store)) form.ShowDialog(this);
                }
                else
                {
                    using (var form = new Saved_Recover(store, backupOrder))
                    {
                        form.ManualOrderSelected += delegate
                        {
                            if (backupOrder == BackupOrder.Manual) return;
                            backupOrder = BackupOrder.Manual;
                            SaveOptions();
                        };
                        form.ShowDialog(this);
                        if (backupOrder != form.CurrentOrder)
                        {
                            backupOrder = form.CurrentOrder;
                            SaveOptions();
                        }
                    }
                }
            }
            catch (Exception err)
            {
                MessageBox.Show(this, err.Message, "无法执行操作", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { busy = false; }
        }

        void F11_PressDownOrClick() { ShowSlots(true); }
        void F12_PressDownOrClick() { ShowSlots(false); }

        //事件： Ctrl+F11按钮点击
        private void button_SBR_switch_F11_Click(object sender, EventArgs e)
        {
            F11_PressDownOrClick();
        }

        //事件： Ctrl+F12按钮点击
        private void button_SBR_switch_F12_Click(object sender, EventArgs e)
        {
            F12_PressDownOrClick();
        }

        //事件：PictureBox点击事件
        private void pictrueBox_Click(object sender, EventArgs e)
        {
            switch (((PictureBox)sender).Name.ToString())
            {
                case "pictureBox_Btn_Quit":
                    Close();
                    break;
                case "pictureBox_Btn_Minimized":
                    if (WindowState != FormWindowState.Minimized)
                    {
                        WindowState = FormWindowState.Minimized;
                    }
                    break;
                case "pictureBox_WuKong_Monkey":
                    F11_PressDownOrClick();
                    break;
                case "pictureBox_SBR_Logo":
                    About_Software about_Software = new About_Software();
                    using (about_Software) about_Software.ShowDialog(this);
                    break;
                case "pictureBox_WuKong_Text":
                    Process.Start("https://heishenhua.com");
                    break;
                default:
                    break;
            }
        }

        //事件：PictureBox鼠标经过事件
        private void pictrueBox_MouseMove(object sender, EventArgs e)
        {
            switch (((PictureBox)sender).Name.ToString())
            {
                case "pictureBox_Btn_Quit":
                    pictureBox_Btn_Quit.Image = Resources.quit_btn_light;
                    pictureBox_Btn_Quit.Cursor = Cursors.Hand;
                    break;
                case "pictureBox_Btn_Minimized":
                    pictureBox_Btn_Minimized.Image = Resources.minimized_btn_light;
                    pictureBox_Btn_Minimized.Cursor = Cursors.Hand;
                    break;
                case "pictureBox_WuKong_Monkey":
                    pictureBox_WuKong_Monkey.Image = Resources.wukong_monkey_light;
                    label_info_SavedBackup.Visible = true;
                    pictureBox_WuKong_Monkey.Cursor = Cursors.Hand;
                    break;
                case "pictureBox_SBR_Logo":
                    pictureBox_SBR_Logo.Image = Resources.logo_2_light;
                    label_info_SBR.Visible = true;
                    pictureBox_SBR_Logo.Cursor = Cursors.Hand;
                    break;
                case "pictureBox_WuKong_Text":
                    if (radioButton_en.Checked == true)
                    {
                        pictureBox_WuKong_Text.Image = Resources.wukong_title_light_en;
                        label_info_WuKongWebsite.Visible = true;
                        pictureBox_WuKong_Text.Cursor = Cursors.Hand;
                    }
                    else
                    {
                        pictureBox_WuKong_Text.Image = Resources.wukong_title_light;
                        label_info_WuKongWebsite.Visible = true;
                        pictureBox_WuKong_Text.Cursor = Cursors.Hand;
                    }
                    break;
                default:
                    break;
            }
        }

        //事件：PictureBox鼠标离开事件
        private void pictrueBox_MouseLeave(object sender, EventArgs e)
        {
            switch (((PictureBox)sender).Name.ToString())
            {
                case "pictureBox_Btn_Quit":
                    pictureBox_Btn_Quit.Image = Resources.quit_btn;
                    pictureBox_Btn_Quit.Cursor = Cursors.Default;
                    break;
                case "pictureBox_Btn_Minimized":
                    pictureBox_Btn_Minimized.Image = Resources.minimized_btn;
                    pictureBox_Btn_Minimized.Cursor = Cursors.Default;
                    break;
                case "pictureBox_WuKong_Monkey":
                    pictureBox_WuKong_Monkey.Image = Resources.wukong_monkey;
                    label_info_SavedBackup.Visible = false;
                    pictureBox_WuKong_Monkey.Cursor = Cursors.Default;
                    break;
                case "pictureBox_SBR_Logo":
                    pictureBox_SBR_Logo.Image = Resources.logo_2;
                    label_info_SBR.Visible = false;
                    pictureBox_SBR_Logo.Cursor = Cursors.Default;
                    break;
                case "pictureBox_WuKong_Text":
                    if (radioButton_en.Checked == true)
                    {
                        pictureBox_WuKong_Text.Image = Resources.wukong_title_en;
                        label_info_WuKongWebsite.Visible = false;
                        pictureBox_WuKong_Text.Cursor = Cursors.Default;
                    }
                    else
                    {
                        pictureBox_WuKong_Text.Image = Resources.wukong_title;
                        label_info_WuKongWebsite.Visible = false;
                        pictureBox_WuKong_Text.Cursor = Cursors.Default;
                    }
                    break;
                default:
                    break;
            }
        }

        //事件：界面语言单选按钮选中事件
        private void radioBtn_CheckedChange(object sender, EventArgs e)
        {
            if (!((RadioButton)sender).Checked)
            {
                return;
            }
            switch (((RadioButton)sender).Text.ToString())
            {
                case "简体":
                    //控件变化
                    radioButton_cn.ForeColor = Color.FromArgb(255, 128, 0);
                    radioButton_tc.ForeColor = Color.White;
                    radioButton_en.ForeColor = Color.White;
                    button_SBR_switch_F11.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    button_SBR_switch_F12.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    button_SBR_Default_SavePath.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_info.Font = new Font("微软雅黑", 11F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_SavePath.Font = new Font("微软雅黑", 11F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_SaveUser.Font = new Font("微软雅黑", 11F, FontStyle.Bold, GraphicsUnit.Point);
                    if(bool_ConfigStatus == false)
                    {
                        button_SBR_switch_F11.Text = "不可用";
                        button_SBR_switch_F12.Text = "不可用";
                    }
                    else
                    {
                        button_SBR_switch_F11.Text = "应用";
                        button_SBR_switch_F12.Text = "应用";
                    }
                    button_SBR_Default_SavePath.Text = "选择路径";
                    PathHint();
                    label_SBR_Default_SavePath.Text = "游戏存档路径：";
                    label_SBR_Default_SaveUser.Text = "请选择一个游戏账号：";
                    linkLabel_SBR_Default_SavePath.Text = "点击此处查看游戏存档路径说明";
                    toolTip_info.SetToolTip(pictureBox_Btn_Quit, "退出");
                    toolTip_info.SetToolTip(pictureBox_Btn_Minimized, "最小化");
                    label_info_SavedBackup.Font = new Font("微软雅黑", 36F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_SavedBackup.Text = "备份存档";
                    label_info_WuKongWebsite.Font = new Font("微软雅黑", 36F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_WuKongWebsite.Text = "游戏官网";
                    label_info_SBR.Font = new Font("微软雅黑", 36F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_SBR.Text = "关于工具";
                    label_SBR_title_GameName.Text = "《黑神话：悟空》";
                    label_SBR_title_SBRName.Text = "存档快速备份及还原工具";
                    pictureBox_WuKong_HeiShenHua.Visible = true;
                    pictureBox_WuKong_Text.Image = Resources.wukong_title;
                    //工具功能文字变化
                    label_SBR_list_KuaiJieJian.Text = "快捷键";
                    label_SBR_list_GongNengLieBiao.Text = "功能列表";
                    label_SBR_list_F11_Info.Text = "备份存档";
                    label_SBR_list_F12_Info.Text = "还原存档/存档管理";
                    //工具信息文字变化
                    label_SBR_creditor.Text = "原作者：ZJHCOFI | zjhcofi.com";
                    label_SBR_version.Text = "单档增强版 " + str_SoftwareVersion;
                    label_SBR_modifier.Text = Resources.ModifierCredit;
                    break;
                case "繁體":
                    //控件变化
                    radioButton_cn.ForeColor = Color.White;
                    radioButton_tc.ForeColor = Color.FromArgb(255, 128, 0);
                    radioButton_en.ForeColor = Color.White;
                    button_SBR_switch_F11.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    button_SBR_switch_F12.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    button_SBR_Default_SavePath.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_info.Font = new Font("微软雅黑", 11F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_SavePath.Font = new Font("微软雅黑", 11F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_SaveUser.Font = new Font("微软雅黑", 11F, FontStyle.Bold, GraphicsUnit.Point);
                    if (bool_ConfigStatus == false)
                    {
                        button_SBR_switch_F11.Text = "不可用";
                        button_SBR_switch_F12.Text = "不可用";
                    }
                    else
                    {
                        button_SBR_switch_F11.Text = "應用";
                        button_SBR_switch_F12.Text = "應用";
                    }
                    button_SBR_Default_SavePath.Text = "選擇路徑";
                    PathHint();
                    label_SBR_Default_SavePath.Text = "遊戲存檔路徑：";
                    label_SBR_Default_SaveUser.Text = "請選擇一個遊戲帳號：";
                    linkLabel_SBR_Default_SavePath.Text = "點擊此處查看遊戲存檔路徑說明";
                    toolTip_info.SetToolTip(pictureBox_Btn_Quit, "關閉");
                    toolTip_info.SetToolTip(pictureBox_Btn_Minimized, "最小化");
                    label_info_SavedBackup.Font = new Font("微软雅黑", 36F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_SavedBackup.Text = "備份存檔";
                    label_info_WuKongWebsite.Font = new Font("微软雅黑", 36F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_WuKongWebsite.Text = "游戲官網";
                    label_info_SBR.Font = new Font("微软雅黑", 36F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_SBR.Text = "關於軟體";
                    label_SBR_title_GameName.Text = "《黑神話：悟空》";
                    label_SBR_title_SBRName.Text = "存檔快速備份及還原工具";
                    pictureBox_WuKong_HeiShenHua.Visible = true;
                    pictureBox_WuKong_Text.Image = Resources.wukong_title;
                    //工具功能文字变化
                    label_SBR_list_KuaiJieJian.Text = "快捷鍵";
                    label_SBR_list_GongNengLieBiao.Text = "功能列表";
                    label_SBR_list_F11_Info.Text = "備份存檔";
                    label_SBR_list_F12_Info.Text = "還原存檔/存檔管理";
                    //工具信息文字变化
                    label_SBR_creditor.Text = "原作者：ZJHCOFI | zjhcofi.com";
                    label_SBR_version.Text = "單檔增強版 " + str_SoftwareVersion;
                    label_SBR_modifier.Text = "增強版修改者  " + Resources.ModifierContact;
                    break;
                case "English":
                    //控件变化
                    radioButton_cn.ForeColor = Color.White;
                    radioButton_tc.ForeColor = Color.White;
                    radioButton_en.ForeColor = Color.FromArgb(255, 128, 0);
                    button_SBR_switch_F11.Font = new Font("微软雅黑", 7.5F, FontStyle.Bold, GraphicsUnit.Point);
                    button_SBR_switch_F12.Font = new Font("微软雅黑", 7.5F, FontStyle.Bold, GraphicsUnit.Point);
                    button_SBR_Default_SavePath.Font = new Font("微软雅黑", 7.5F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_info.Font = new Font("微软雅黑", 8F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_SavePath.Font = new Font("微软雅黑", 9F, FontStyle.Bold, GraphicsUnit.Point);
                    label_SBR_Default_SaveUser.Font = new Font("微软雅黑", 8F, FontStyle.Bold, GraphicsUnit.Point);
                    if (bool_ConfigStatus == false)
                    {
                        button_SBR_switch_F11.Text = "N/A";
                        button_SBR_switch_F12.Text = "N/A";
                    }
                    else
                    {
                        button_SBR_switch_F11.Text = "APPLY";
                        button_SBR_switch_F12.Text = "APPLY";
                    }
                    button_SBR_Default_SavePath.Text = "Choose Path";
                    PathHint();
                    label_SBR_Default_SavePath.Text = "Game save path:";
                    label_SBR_Default_SaveUser.Text = "Select one account:";
                    linkLabel_SBR_Default_SavePath.Text = "Game save path explanation";
                    toolTip_info.SetToolTip(pictureBox_Btn_Quit, "Quit");
                    toolTip_info.SetToolTip(pictureBox_Btn_Minimized, "Minimized");
                    label_info_SavedBackup.Font = new Font("微软雅黑", 24F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_SavedBackup.Text = "Saved Backup";
                    label_info_WuKongWebsite.Font = new Font("微软雅黑", 15F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_WuKongWebsite.Text = "About\nBLACK MYTH WUKONG";
                    label_info_SBR.Font = new Font("微软雅黑", 20F, FontStyle.Bold, GraphicsUnit.Point);
                    label_info_SBR.Text = "About Software";
                    label_SBR_title_GameName.Text = " BLACK MYTH WUKONG";
                    label_SBR_title_SBRName.Text = "Saved Backup and Recover Tool";
                    pictureBox_WuKong_HeiShenHua.Visible = false;
                    pictureBox_WuKong_Text.Image = Resources.wukong_title_en;
                    //工具功能文字变化
                    label_SBR_list_KuaiJieJian.Text = "Hotkeys";
                    label_SBR_list_GongNengLieBiao.Text = "Options";
                    label_SBR_list_F11_Info.Text = "Saved Backup";
                    label_SBR_list_F12_Info.Text = "Saved Recover and Management";
                    //工具信息文字变化
                    label_SBR_creditor.Text = "Original: ZJHCOFI | zjhcofi.com";
                    label_SBR_version.Text = "Single slot " + str_SoftwareVersion;
                    label_SBR_modifier.Text = "Modified by  " + Resources.ModifierContact;
                    break;
                default:
                    break;
            }
        }

        //事件：点击“游戏存档路径说明”
        private void linkLabel_SBR_Default_SavePath_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            SavedPath_Explanation savedPath_Explanation = new SavedPath_Explanation();
            using (savedPath_Explanation) savedPath_Explanation.ShowDialog(this);
        }

        //事件：Label鼠标经过事件
        private void label_MouseMove(object sender, EventArgs e)
        {
            switch (((Label)sender).Name.ToString())
            {
                case "label_SBR_creditor":
                    label_SBR_creditor.ForeColor = Color.FromArgb(255, 128, 0);
                    label_SBR_creditor.Cursor = Cursors.Hand;
                    break;
                case "label_SBR_version":
                    label_SBR_version.ForeColor = Color.FromArgb(255, 128, 0);
                    label_SBR_version.Cursor = Cursors.Hand;
                    break;
                default:
                    break;
            }
        }

        //事件：Label鼠标离开事件
        private void label_MouseLeave(object sender, EventArgs e)
        {
            switch (((Label)sender).Name.ToString())
            {
                case "label_SBR_creditor":
                    label_SBR_creditor.ForeColor = Color.DarkGray;
                    label_SBR_creditor.Cursor = Cursors.Default;
                    break;
                case "label_SBR_version":
                    label_SBR_version.ForeColor = Color.DarkGray;
                    label_SBR_version.Cursor = Cursors.Default;
                    break;
                default:
                    break;
            }
        }

        //事件：Label鼠标点击事件
        private void label_Click(object sender, EventArgs e)
        {
            switch (((Label)sender).Name.ToString())
            {
                case "label_SBR_creditor":
                    Process.Start("https://zjhcofi.com");
                    break;
                case "label_SBR_version":
                    Process.Start("https://github.com/zjhcofi");
                    break;
                default:
                    break;
            }
        }

        //事件：鼠标左键按住窗口上方
        private void panel_head_MouseDown(object sender, MouseEventArgs e)
        {
            if (WindowState == FormWindowState.Maximized)
            {
                return;
            }
            panel_head.Cursor = Cursors.NoMove2D;
            oldMousePosition = e.Location;
            bool_Moving = true;
        }

        //事件：鼠标松开窗口上方
        private void panel_head_MouseUp(object sender, MouseEventArgs e)
        {
            panel_head.Cursor = Cursors.Default;
            bool_Moving = false;
        }

        //事件：鼠标左键拖动窗口上方
        private void panel_head_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && bool_Moving)
            {
                Point newPosition = new Point(e.Location.X - oldMousePosition.X, e.Location.Y - oldMousePosition.Y);
                Location += new Size(newPosition);
            }
        }

        //事件：窗口关闭前的确认
        private void Main_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
                e.Cancel = MessageBox.Show(this, "您确认退出吗？", "退出", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes;
        }
    }
}
