using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace WuKong_Saved_Backup_Recover
{
    public partial class Saved_Recover : Form
    {
        readonly SlotStore store;
        internal event EventHandler ManualOrderSelected;
        List<BackupSet> catalog = new List<BackupSet>();
        List<BackupList.Row> orderedRows;
        static readonly string[] Kinds = { "", "User", "Auto" };
        bool refreshing;
        BackupSet boundSelection;
        internal BackupOrder CurrentOrder { get; private set; }

        // A separate final combo-box entry is always opt-in and never a default.
        sealed class AllSlotsChoice
        {
            internal readonly List<SlotFile> Files;
            internal AllSlotsChoice(List<SlotFile> files) { Files = files; }
            public override string ToString() { return "全部档位（共 " + Files.Count + " 档，仅当前账号）"; }
        }

        AllSlotsChoice ChosenBatch
        {
            get
            {
                return boundSelection != null && Object.ReferenceEquals(boundSelection, Selection) ?
                    slotPicker.SelectedItem as AllSlotsChoice : null;
            }
        }

        BackupSet Selection
        {
            get
            {
                return backupView.SelectedItems.Count == 1 ?
                    backupView.SelectedItems[0].Tag as BackupSet : null;
            }
        }

        SlotFile ChosenSlot
        {
            get
            {
                return boundSelection != null && Object.ReferenceEquals(boundSelection, Selection) ?
                    slotPicker.SelectedItem as SlotFile : null;
            }
        }

        internal Saved_Recover(SlotStore store, BackupOrder order)
        {
            this.store = store;
            InitializeComponent();
            sourcePicker.Items.AddRange(new object[] { "全部备份", "手动备份", "还原前（可撤销覆盖）" });
            sourcePicker.SelectedIndex = 0;
            CurrentOrder = order;
            sortPicker.Items.AddRange(new object[] { "时间 · 从新到旧", "时间 · 从旧到新", "名称 · 升序", "名称 · 降序", "档位 · BOSS与精魄顺序", "手动排序 · 自动保存" });
            sortPicker.SelectedIndex = (int)CurrentOrder;
            Shown += delegate { searchBox.Focus(); };
            searchBox.TextChanged += delegate
            {
                clearSearch.Enabled = searchBox.TextLength > 0;
                RefreshList(Selection);
            };
            clearSearch.Click += delegate
            {
                searchBox.Focus();
                searchBox.Clear();
            };
            sourcePicker.SelectedIndexChanged += delegate { RefreshList(Selection); };
            sortPicker.SelectedIndexChanged += delegate
            {
                if (sortPicker.SelectedIndex < 0) return;
                CurrentOrder = (BackupOrder)sortPicker.SelectedIndex;
                orderedRows = null;
                RefreshList(Selection, true);
                if (Editing && !manualReadFailed && ManualOrderSelected != null)
                    ManualOrderSelected(this, EventArgs.Empty);
            };
            backupView.ColumnClick += delegate(object sender, ColumnClickEventArgs args)
            {
                sortPicker.SelectedIndex = (int)BackupList.Toggle(CurrentOrder, args.Column);
            };
            backupView.SelectedIndexChanged += delegate { if (!refreshing) BindSelection(); };
            slotPicker.SelectedIndexChanged += delegate { if (!refreshing) ShowChoice(); };
            ConfigureAutoSelection();
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape && backupView != null && backupView.Focused &&
                AutoMode && HasMarks && !deleting)
            {
                MarkAll(false);
                return true;
            }
            // Enter in the search box must not invoke the form's default Restore button.
            if (keyData == Keys.Enter && searchBox != null && searchBox.Focused)
            {
                if (backupView.Items.Count > 0) backupView.Focus();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        private void Saved_Recover_Load(object sender, EventArgs e)
        {
            // Size the detail columns after WinForms has applied system font scaling.
            backupView.CreateControl();
            ConfigureReorderDrag();
            int available = backupView.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 5;
            int when = TextRenderer.MeasureText("2026-12-27 23:59:59 *", backupView.Font).Width + 18;
            int slots = Math.Max(TextRenderer.MeasureText("还原前 · 第10档", backupView.Font).Width,
                TextRenderer.MeasureText("第10、11、12档", backupView.Font).Width) + 16;
            backupView.Columns[0].Width = Math.Max(140, available - when - slots);
            backupView.Columns[1].Width = when;
            backupView.Columns[2].Width = slots;
            Reload(null);
        }

        void Reload(BackupSet select)
        {
            try
            {
                catalog = store.Backups();
                orderedRows = null;
                RefreshList(select);
            }
            catch (Exception error)
            {
                catalog = new List<BackupSet>();
                orderedRows = null;
                RefreshList(null);
                MessageBox.Show(this, error.Message, "无法读取备份目录");
            }
        }

        void RefreshList(BackupSet select, bool preserveChecks = false)
        {
            if (sourcePicker.SelectedIndex < 0) return;
            if (orderedRows == null)
                orderedRows = Editing && LoadManual() ? manual.Rows(catalog) : BackupList.OrderedRows(catalog, CurrentOrder);
            string query = searchBox.Text.Trim();
            var visible = BackupList.FilterRows(orderedRows, Kinds[sourcePicker.SelectedIndex], query);
            resultCount.Text = (query.Length == 0 ? "共 " : "找到 ") + visible.Count + " 份";
            // Never carry a hidden selection over to a different result.
            int index = select == null ? -1 : visible.FindIndex(row =>
                String.Equals(row.Set.Path, select.Path, StringComparison.Ordinal));
            if (select == null && query.Length == 0 && visible.Count == 1) index = 0;
            // A sort preserves checks by path. Searches, reloads and category changes clear them.
            var checkedPaths = preserveChecks ? MarkedPaths() : null;
            refreshing = true;
            try
            {
                if (backupView.CheckBoxes != AutoMode)
                {
                    backupView.Items.Clear();
                    backupView.CheckBoxes = AutoMode;
                }
                backupView.BeginUpdate();
                try
                {
                    backupView.Items.Clear();
                    backupView.Columns[0].Text = "备份名称" +
                        (CurrentOrder == BackupOrder.NameAscending ? " ↑" : CurrentOrder == BackupOrder.NameDescending ? " ↓" : "");
                    backupView.Columns[1].Text = "备份时间" +
                        (CurrentOrder == BackupOrder.Newest ? " ↓" : CurrentOrder == BackupOrder.Oldest ? " ↑" : "");
                    foreach (var row in visible)
                    {
                        var set = row.Set;
                        var item = new ListViewItem(new[] { row.DisplayTitle, row.DisplayTime, row.SlotLabel });
                        item.Tag = set;
                        item.ToolTipText = set.ToString() + "\r\n" + set.Path +
                            (CurrentOrder == BackupOrder.Route || Editing ? "\r\n" + RouteOrder.Describe(row.RouteRank) : "") +
                            (row.Fallback ? "\r\n* 未识别到备份时间，使用备份文件夹的修改时间。" : "");
                        backupView.Items.Add(item);
                    }
                }
                finally { backupView.EndUpdate(); }
                if (AutoMode && checkedPaths != null && checkedPaths.Count > 0)
                    foreach (ListViewItem item in backupView.Items)
                        item.Checked = checkedPaths.Contains(((BackupSet)item.Tag).Path);
                if (index >= 0)
                {
                    backupView.Items[index].Selected = true;
                    backupView.Items[index].Focused = true;
                    backupView.EnsureVisible(index);
                }
                else if (visible.Count > 0) backupView.EnsureVisible(0);
            }
            finally { refreshing = false; }
            UpdateChecks();
        }

        void ShowChoice()
        {
            if (deleting || HasMarks) return;
            var slot = ChosenSlot;
            var batch = ChosenBatch;
            button_Recover.Enabled = Selection != null && (slot != null || batch != null);
            button_Recover.Text = batch == null ? "还原(Recover)" : "全部还原";
            if (batch != null) label_User.Text = "将还原当前账号在这份备份中的 " + batch.Files.Count +
                " 个档位。备份中没有的档位、设置及其他账号保持不变。";
            else if (slot != null) label_User.Text = "仅还原  " + slot.Name;
            else if (Selection == null && backupView.Items.Count == 0)
                label_User.Text = String.IsNullOrWhiteSpace(searchBox.Text) ?
                    "该账号在此分类下没有备份。" : "没有匹配的备份。请更换关键词、清空搜索或切换备份分类。";
            else if (Selection == null && Editing)
                label_User.Text = "拖动一行，或选中后用上移、下移、置顶、置底。每次调整自动保存。";
            else if (Selection == null && CurrentOrder == BackupOrder.Route)
                label_User.Text = "同一 BOSS 或精魄的备份从早到晚排列，未匹配的备份也按时间穿插其中。";
            else if (Selection == null) label_User.Text = "请选择一份备份。点击名称或时间表头可排序。";
            else label_User.Text = slotPicker.Items.Count == 0 ?
                "未找到有效档位，无法还原。" : "请在“还原档位”中选择一个档位，或选择列表末尾的“全部档位”。";
        }

        void BindSelection()
        {
            UpdateOrderBar();
            if (deleting) return;
            if (HasMarks) { BindCheckedRows(); return; }
            slotPicker.Enabled = true;
            button_Purge.Text = "永久删除…";
            button_Purge.AccessibleName = "永久删除选中的还原前副本";
            var set = Selection;
            // A pure reorder must not rescan, replace or silently change the slot chosen by the user.
            if (set != null && Object.ReferenceEquals(set, boundSelection)) return;
            boundSelection = null;
            button_Recover.Enabled = button_Delete.Enabled = button_Rename.Enabled = false;
            button_Recover.Text = "还原(Recover)";
            button_Purge.Enabled = button_Purge.Visible = false;
            slotPicker.Items.Clear();
            if (set == null) { ShowChoice(); return; }
            try
            {
                var slots = store.Slots(set);
                foreach (var file in slots) slotPicker.Items.Add(file);
                if (set.IsUserBackup && slots.Count > 1) slotPicker.Items.Add(new AllSlotsChoice(slots));
                boundSelection = set;
                if (slotPicker.Items.Count == 1) slotPicker.SelectedIndex = 0;
                button_Delete.Enabled = set.IsUserBackup || slots.Count == 1;
                button_Purge.Visible = button_Purge.Enabled = set.Kind == "Auto" && slots.Count == 1;
                button_Rename.Enabled = set.IsUserBackup;
                ShowChoice();
            }
            catch (Exception err)
            {
                boundSelection = null;
                button_Recover.Enabled = false;
                label_User.Text = "不可还原  ·  " + err.Message;
            }
        }

        private void button_ok_Click(object sender, EventArgs e)
        {
            if (deleting || refreshing || HasMarks) return;
            var set = Selection;
            var batch = ChosenBatch;
            if (set != null && batch != null) { RestoreBatch(set, batch); return; }
            var slot = ChosenSlot;
            if (set == null || slot == null) return;
            try
            {
                var before = store.Current(slot);
                string consequence = before == null ? "当前没有这个档位，将补回该文件。" :
                    "当前进度    " + before.Modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") +
                    "\r\n覆盖前会保存一份可还原的副本。";
                string message = "请退回游戏标题界面，等自动保存结束后即可还原。\r\n\r\n账号    " + store.Account +
                    "\r\n来源    " + set + "\r\n文件    " + slot.Name +
                    "\r\n备份进度    " + slot.Modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") +
                    "\r\n" + consequence + "\r\n\r\n确认只还原第 " + slot.Number + " 档吗？其他档位及设置保持不变。";
                if (MessageBox.Show(this, message, "确认单档还原", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                BackupSet undo = store.Restore(set, slot, before);
                string help = undo == null ? "原先缺失的档位已补回。" :
                    "如需撤销，请按 Ctrl+F12，选择“还原前”，再选择\r\n" + undo.Name;
                MessageBox.Show(this, "已还原并校验 " + slot.Name + "。\r\n" + help +
                    "\r\n\r\n请在游戏的“载入游戏”列表中确认进度。", "单档还原完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "还原未完成", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Reload(null);
            }
        }

        void RestoreBatch(BackupSet set, AllSlotsChoice batch)
        {
            try
            {
                UseWaitCursor = true;
                var plan = store.PrepareAll(set, batch.Files);
                UseWaitCursor = false;
                string message = "请退回游戏标题界面，等自动保存结束后即可还原。\r\n\r\n账号    " +
                    store.Account + "\r\n备份    " + set.Name + "\r\n\r\n" + plan.Summary +
                    "\r\n\r\n覆盖前会逐档保存当前进度。补回缺失档位不会产生空副本。" +
                    "\r\n其他档位、共享文件、设置和其他账号均保持不变。" +
                    "\r\n\r\n确认还原这份备份中的全部 " + plan.Count + " 个档位吗？";
                if (MessageBox.Show(this, message, "确认还原全部档位", MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                UseWaitCursor = true;
                label_User.Text = "正在校验备份并保存覆盖前的进度…";
                label_User.Refresh();
                var undo = store.RestoreAll(plan, delegate(int count)
                {
                    label_User.Text = "已还原 " + count + " / " + plan.Count + " 档，正在校验…";
                    label_User.Refresh();
                });
                UseWaitCursor = false;
                string help = undo.Count == 0 ? "本次仅补回缺失档位，没有覆盖原有进度。" :
                    "已保存 " + undo.Count + " 份覆盖前的副本。如需撤销，请在“还原前”中选择相应档位。";
                MessageBox.Show(this, "已还原并校验 " + plan.Count + " 个档位。\r\n" + help +
                    "\r\n\r\n请到游戏的“载入游戏”列表核对进度。", "全部档位还原完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                UseWaitCursor = false;
                MessageBox.Show(this, ex.Message, "全部档位还原未完成", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Reload(null);
            }
            finally { UseWaitCursor = false; }
        }

        private void button_Rename_Click(object sender, EventArgs e)
        {
            if (deleting || refreshing || HasMarks) return;
            var set = Selection;
            if (set == null || !set.IsUserBackup) return;
            var previous = ChosenSlot;
            using (var form = new Saved_RecoverRename(store, set))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                UpdateManualKey(set, form.Renamed);
                Reload(form.Renamed);
                // A renamed folder needs fresh SlotFile paths, even when the number is unchanged.
                if (previous == null || Selection == null ||
                    !String.Equals(Selection.Path, form.Renamed.Path, StringComparison.Ordinal)) return;
                for (int i = 0; i < slotPicker.Items.Count; i++)
                {
                    var file = slotPicker.Items[i] as SlotFile;
                    if (file == null) continue;
                    if (file.Name == previous.Name && file.Digest == previous.Digest)
                    {
                        slotPicker.SelectedIndex = i;
                        break;
                    }
                }
            }
        }

        private void button_del_Click(object sender, EventArgs e)
        {
            if (deleting || refreshing || HasMarks) return;
            var set = Selection;
            if (set == null || !Object.ReferenceEquals(set, boundSelection)) return;
            string subfolder = set.Kind == "Manual" ? "" : "\\" + set.Kind;
            string scope = set.Kind == "Legacy" ?
                "这会移走整份备份，包括其中所有账号、档位及附加文件。" :
                slotPicker.Items.Count > 1 ? "将移走整份备份，包括这份备份的全部档位。" : "只移走选中的这份备份。";
            if (MessageBox.Show(this, "确认从列表移除这份备份吗？\r\n\r\n" + set.Name +
                    "\r\n\r\n" + scope + "\r\n当前游戏存档不受影响，可从以下目录找回。\r\nSBR_SingleSlot\\Removed" +
                    subfolder, "移除备份（可找回）", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { store.Remove(set); UpdateManualKey(set, null); Reload(null); }
            catch (Exception err) { MessageBox.Show(this, err.Message, "未能移除备份"); }
        }

        private void button_Purge_Click(object sender, EventArgs e)
        {
            if (deleting || refreshing) return;
            if (HasMarks || (AutoMode && backupView.CheckedItems.Count > 0))
            {
                StartCheckedDeletion();
                return;
            }
            var set = Selection;
            var slot = ChosenSlot;
            if (set == null || set.Kind != "Auto" || slot == null) return;
            string prompt = "永久删除这份“还原前”副本吗？\r\n\r\n账号    " + store.Account +
                "\r\n副本    " + set.Name + "\r\n文件    " + slot.Name +
                "\r\n\r\n此操作不影响当前游戏存档，但不会进入回收站，无法再用这份副本撤销覆盖。" +
                "\r\n如果只想从列表隐藏，请选“否”，再用“移除”。";
            if (MessageBox.Show(this, prompt, "确认永久删除（不可撤销）", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { store.DeleteAuto(set, slot); UpdateManualKey(set, null); }
            catch (Exception err) { MessageBox.Show(this, err.Message, "删除副本", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            Reload(null);
        }
    }
}
