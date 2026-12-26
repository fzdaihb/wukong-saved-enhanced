using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace WuKong_Saved_Backup_Recover
{
    public partial class Saved_Recover
    {
        bool deleting;
        int markedCount;
        bool AutoMode { get { return sourcePicker.SelectedIndex == 2; } }
        bool HasMarks { get { return markedCount > 0; } }

        void ConfigureAutoSelection()
        {
            checkAll.Click += delegate { MarkAll(true); };
            clearChecks.Click += delegate { MarkAll(false); };
            backupView.ItemChecked += delegate
            {
                if (!refreshing && !deleting && AutoMode) UpdateChecks();
            };
            backupView.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (!AutoMode || deleting || !backupView.Focused) return;
                if (e.KeyData == (Keys.Control | Keys.A) || (e.KeyData == Keys.Escape && HasMarks))
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    MarkAll(e.KeyCode == Keys.A);
                }
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (deleting && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            };
        }

        // Native row selection still controls single-record actions. Only the check marks
        // on this list are used for batch deletion, never the highlighted row.
        void MarkAll(bool value)
        {
            if (refreshing || deleting || !AutoMode || !backupView.CheckBoxes) return;
            refreshing = true;
            backupView.BeginUpdate();
            try
            {
                foreach (ListViewItem item in backupView.Items)
                {
                    var set = item.Tag as BackupSet;
                    item.Checked = value && set != null && set.Kind == "Auto";
                }
            }
            finally
            {
                backupView.EndUpdate();
                refreshing = false;
            }
            UpdateChecks();
        }

        HashSet<string> MarkedPaths()
        {
            var paths = new HashSet<string>(StringComparer.Ordinal);
            if (AutoMode && backupView.CheckBoxes)
                foreach (ListViewItem item in backupView.CheckedItems)
                {
                    var set = item.Tag as BackupSet;
                    if (set != null && set.Kind == "Auto") paths.Add(set.Path);
                }
            return paths;
        }

        void UpdateChecks()
        {
            markedCount = AutoMode && backupView.CheckBoxes ? backupView.CheckedItems.Count : 0;
            checkCount.Visible = checkAll.Visible = clearChecks.Visible = AutoMode;
            checkCount.Text = "已勾选 " + markedCount + " / " + backupView.Items.Count;
            checkAll.Enabled = AutoMode && markedCount < backupView.Items.Count;
            clearChecks.Enabled = HasMarks;
            label_Explanation.Text = "账号 " + store.Account + (AutoMode ?
                "  ·  勾选多份可批量删除。全选仅限当前结果，修改搜索或切换分类会清空勾选。" :
                "  ·  可单档还原，也可选择“全部档位”。覆盖前会逐档备份。");
            BindSelection();
        }

        void BindCheckedRows()
        {
            boundSelection = null;
            slotPicker.Enabled = false;
            slotPicker.Items.Clear();
            button_Recover.Enabled = button_Rename.Enabled = button_Delete.Enabled = false;
            button_Recover.Text = "还原(Recover)";
            button_Purge.Text = "批量删除…";
            button_Purge.AccessibleName = "永久删除勾选的还原前副本";
            button_Purge.Visible = button_Purge.Enabled = true;
            label_User.Text = "已勾选 " + markedCount + " 份还原前副本。仅删除打勾的记录。取消全选后可进行单份操作。";
        }

        void StartCheckedDeletion()
        {
            if (deleting || refreshing || !AutoMode || !backupView.CheckBoxes) return;
            // Copy the actual checked items on the UI thread and freeze the controls.
            var targets = new List<BackupSet>();
            foreach (ListViewItem item in backupView.CheckedItems)
                targets.Add(item.Tag as BackupSet);
            if (targets.Count == 0 || targets.Count != markedCount ||
                targets.Any(x => x == null || x.Kind != "Auto"))
            {
                UpdateChecks();
                MessageBox.Show(this, "勾选范围已变化，请核对后再试。", "未执行删除");
                return;
            }
            deleting = true;
            groupBox_Button.Enabled = groupBox_SavedPath.Enabled = false;
            RunDeleteStep("正在检查勾选的副本", targets.Count,
                report => store.PrepareAutoDeletion(targets, report), ConfirmCheckedDeletion);
        }

        void FinishCheckedDeletion(bool reload)
        {
            deleting = false;
            groupBox_Button.Enabled = groupBox_SavedPath.Enabled = true;
            if (reload) Reload(null);
            else UpdateChecks();
        }

        // The UI stays responsive while checking and deleting large collections.
        // Workers only receive a fixed list/plan and report progress on the form thread.
        void RunDeleteStep<T>(string title, int total, Func<Action<int>, T> work, Action<T> completed)
        {
            label_Explanation.Text = title + "    0 / " + total;
            var worker = new BackgroundWorker { WorkerReportsProgress = true };
            worker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                int last = -1;
                e.Result = work(delegate(int done)
                {
                    int percent = (int)(100L * done / total);
                    if (percent == last) return;
                    last = percent;
                    worker.ReportProgress(percent, done);
                });
            };
            worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            {
                if (IsDisposed || Disposing || !deleting) return;
                label_Explanation.Text = title + "    " + e.UserState + " / " + total;
            };
            worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
            {
                worker.Dispose();
                if (IsDisposed || Disposing) return;
                if (e.Error != null)
                {
                    FinishCheckedDeletion(true);
                    MessageBox.Show(this, e.Error.Message + "\r\n请核对刷新后的列表。", "批量操作未完成",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                completed((T)e.Result);
            };
            worker.RunWorkerAsync();
        }

        void ConfirmCheckedDeletion(SlotStore.AutoDeletePlan plan)
        {
            if (plan.Count == 0)
            {
                FinishCheckedDeletion(true);
                ShowDeleteReport("没有可删除的副本", "本次未删除任何文件。已跳过 " + plan.Skipped + " 份。",
                    plan.Details, null);
                return;
            }

            string summary = "账号 " + store.Account + "    ·    勾选 " + (plan.Count + plan.Skipped) +
                " 份，拟永久删除 " + plan.Count + " 份，跳过 " + plan.Skipped + " 份。\r\n" +
                "待删除存档大小    " + (plan.TotalBytes / 1048576.0).ToString("N2") + " MiB\r\n" +
                "备份时间    " + plan.Earliest.ToString("yyyy-MM-dd HH:mm:ss") + " 至 " +
                plan.Latest.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" +
                "仅删除下列自动副本，不影响当前游戏存档或手动备份。删除后不进回收站，无法撤销。";
            var details = new StringBuilder("将永久删除的还原前副本\r\n");
            foreach (var entry in plan.Entries)
                details.Append("\r\n").Append(entry.Set.Name);
            if (plan.Skipped > 0) details.Append("\r\n\r\n不删除的副本及原因\r\n\r\n").Append(plan.Details);
            if (!ShowDeleteReport("确认批量永久删除", summary, details.ToString(), "永久删除 " + plan.Count + " 份"))
            {
                FinishCheckedDeletion(false);
                return;
            }
            RunDeleteStep("正在删除已确认的副本", plan.Count,
                report => store.DeleteSelectedAuto(plan, report), CheckedDeletionFinished);
        }

        void CheckedDeletionFinished(SlotStore.AutoDeleteResult result)
        {
            FinishCheckedDeletion(true);
            string text = "已永久删除 " + result.Deleted + " 份还原前副本，跳过 " + result.Skipped + " 份。";
            if (result.CleanupWarnings != 0)
                text += "\r\n其中 " + result.CleanupWarnings + " 份已删除存档文件，仍需检查剩余目录。";
            if (String.IsNullOrEmpty(result.Details))
                MessageBox.Show(this, text, "批量删除完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else ShowDeleteReport("批量删除结果", text, result.Details, null);
        }

        // A scrollable list lets the user verify every file before one confirmation.
        // Both Enter (default) and Escape cancel unless the delete button is chosen.
        bool ShowDeleteReport(string title, string summary, string details, string action)
        {
            using (var form = new Form())
            {
                form.Text = title;
                form.Font = backupView.Font;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = form.MinimizeBox = form.ShowInTaskbar = false;
                form.Icon = Icon;
                int line = Math.Max(17, form.Font.Height);
                int width = Math.Min(line * 38, Screen.FromControl(this).WorkingArea.Width - 70);
                int height = Math.Min(line * 23, Screen.FromControl(this).WorkingArea.Height - 90);
                int pad = line;
                int labelHeight = TextRenderer.MeasureText(summary, form.Font, new Size(width - 2 * pad, Int32.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + line;
                form.ClientSize = new Size(width, height);
                var label = new Label { Text = summary, UseMnemonic = false,
                    Bounds = new Rectangle(pad, pad, width - 2 * pad, labelHeight) };
                var list = new TextBox { ReadOnly = true, Multiline = true, MaxLength = 0, ScrollBars = ScrollBars.Vertical,
                    AccessibleName = title + "明细", Text = details, TabIndex = 2, BackColor = SystemColors.Window,
                    Bounds = new Rectangle(pad, pad + labelHeight, width - 2 * pad, height - labelHeight - 6 * line) };
                var close = new Button { Text = action == null ? "关闭" : "取消", DialogResult = DialogResult.Cancel,
                    TabIndex = 0, Bounds = new Rectangle(width - pad - 6 * line, height - 3 * line, 6 * line, 2 * line) };
                form.Controls.AddRange(new Control[] { label, list, close });
                form.AcceptButton = form.CancelButton = close;
                if (action != null)
                {
                    var confirm = new Button { Text = action, ForeColor = Color.DarkRed, TabIndex = 1,
                        DialogResult = DialogResult.Yes,
                        Bounds = new Rectangle(width - pad - 17 * line, height - 3 * line, 10 * line, 2 * line) };
                    form.Controls.Add(confirm);
                }
                form.ActiveControl = close;
                return form.ShowDialog(this) == DialogResult.Yes;
            }
        }
    }
}
