using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace WuKong_Saved_Backup_Recover
{
    public partial class Saved_Recover
    {
        ManualOrder manual;
        bool manualReadFailed;
        Button editOrder, moveFirst, moveUp, moveDown, moveLast, clearOrder;
        Label orderHint;
        ListViewItem dragging, hover;
        Color oldColor;
        DateTime nextScroll;
        const string DragType = "WukongSingle.InternalOrder";
        bool Editing { get { return CurrentOrder == BackupOrder.Manual; } }
        bool CanMove
        {
            get
            {
                return Editing && manual != null && !manualReadFailed && !refreshing && !deleting &&
                    !HasMarks && (!AutoMode || backupView.CheckedItems.Count == 0) &&
                    backupView.SelectedIndices.Count == 1 && backupView.Items.Count > 1;
            }
        }

        // Created before the designer resumes layout, using the same font scaling as the list.
        Button OrderButton(string name, string text, int x, int width, int tab, EventHandler action)
        {
            var button = new Button { Name = name, Text = text, AccessibleName = text,
                Bounds = new Rectangle(x, 333, width, 29), Font = backupView.Font,
                UseVisualStyleBackColor = true, TabIndex = tab, Visible = false };
            button.Click += action;
            groupBox_SavedPath.Controls.Add(button);
            return button;
        }

        void CreateOrderBar()
        {
            editOrder = OrderButton("editOrder", "手动排序", 13, 94, 5,
                delegate { sortPicker.SelectedIndex = (int)BackupOrder.Manual; backupView.Focus(); });
            moveUp = OrderButton("moveUp", "↑ 上移", 13, 68, 5, delegate { MoveSelected(-1, false); });
            moveDown = OrderButton("moveDown", "↓ 下移", 86, 68, 6, delegate { MoveSelected(1, false); });
            moveFirst = OrderButton("moveFirst", "置顶", 159, 58, 7, delegate { MoveSelected(-1, true); });
            moveLast = OrderButton("moveLast", "置底", 222, 58, 8, delegate { MoveSelected(1, true); });
            clearOrder = OrderButton("clearOrder", "重置顺序…", 487, 94, 9, delegate { ResetManual(); });
            orderHint = new Label { Name = "orderHint", Font = backupView.Font,
                Bounds = new Rectangle(286, 333, 195, 29), TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true, UseMnemonic = false };
            groupBox_SavedPath.Controls.Add(orderHint);
            editOrder.Visible = true;
        }

        static string OrderDirectory()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (String.IsNullOrEmpty(appData)) throw new IOException("无法访问当前 Windows 用户的本地设置目录。");
            return Path.Combine(appData, "WukongSingle", "ManualOrder");
        }

        bool LoadManual()
        {
            if (manualReadFailed) return false;
            if (manual != null) return true;
            try { manual = new ManualOrder(store, OrderDirectory()); return true; }
            catch (Exception ex)
            {
                manualReadFailed = true;
                MessageBox.Show(this, "无法读取手动顺序，已保留原文件。手动排序暂按 BOSS 与精魄顺序显示。\r\n" +
                    "可关闭窗口后重试，或在手动排序中重置顺序。\r\n\r\n" + ex.Message, "手动排序",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        void UpdateOrderBar()
        {
            if (orderHint == null || refreshing) return;
            bool edit = Editing;
            editOrder.Visible = !edit;
            editOrder.Enabled = !HasMarks && !deleting;
            moveUp.Visible = moveDown.Visible = moveFirst.Visible = moveLast.Visible = clearOrder.Visible = edit;
            int selected = CanMove ? backupView.SelectedIndices[0] : -1;
            moveUp.Enabled = moveFirst.Enabled = selected > 0;
            moveDown.Enabled = moveLast.Enabled = selected >= 0 && selected < backupView.Items.Count - 1;
            clearOrder.Enabled = edit && !HasMarks && !deleting &&
                (manualReadFailed || (manual != null && manual.HasSavedOrder));
            int left = edit ? moveLast.Right : editOrder.Right;
            int right = edit ? clearOrder.Left : backupView.Right;
            int pad = Math.Max(4, backupView.Font.Height / 3);
            orderHint.SetBounds(left + pad, editOrder.Top, right - left - pad * 2, editOrder.Height);
            orderHint.TextAlign = edit ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            orderHint.Text = HasMarks ? "取消勾选后可调整顺序" :
                !edit ? (backupView.AllowDrop ? "点击“手动排序”后可拖动备份或用按钮调整，自动保存。" :
                    "点击“手动排序”后可用按钮调整备份位置，自动保存。") :
                manualReadFailed ? "未能读取手动顺序" :
                searchBox.Text.Trim().Length > 0 || sourcePicker.SelectedIndex != 0 ? "仅移动显示行 · 自动保存" :
                (backupView.AllowDrop ? "可拖动或按 Alt + ↑ / ↓" : "可按 Alt + ↑ / ↓");
        }

        void MoveSelected(int step, bool edge)
        {
            if (!CanMove) return;
            int from = backupView.SelectedIndices[0];
            int to = edge ? (step < 0 ? 0 : backupView.Items.Count - 1) : from + step;
            MoveVisible(from, to);
        }

        void MoveVisible(int from, int to)
        {
            if (!CanMove || from != backupView.SelectedIndices[0] || from == to ||
                to < 0 || to >= backupView.Items.Count) return;
            var selected = Selection;
            var visible = BackupList.FilterRows(orderedRows, Kinds[sourcePicker.SelectedIndex], searchBox.Text.Trim());
            if (visible.Count != backupView.Items.Count || !Object.ReferenceEquals(visible[from].Set, selected) ||
                !Object.ReferenceEquals(visible[to].Set, backupView.Items[to].Tag)) return;
            int top = backupView.TopItem == null ? -1 : backupView.TopItem.Index;
            try { orderedRows = manual.MoveRows(orderedRows, visible, from, to); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法保存本次调整，顺序保持不变。\r\n" + ex.Message,
                    "手动排序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            RefreshList(selected, true);
            if (top >= 0 && top < backupView.Items.Count)
            {
                backupView.TopItem = backupView.Items[top];
                backupView.EnsureVisible(to);
            }
            orderHint.Text = "已保存 · 当前第 " + (to + 1) + " 行";
            backupView.Focus();
        }

        void ResetManual()
        {
            if (!Editing || HasMarks || deleting || refreshing) return;
            if (MessageBox.Show(this, "要清除当前目录、当前账号的全部手动顺序吗？\r\n" +
                    "包括搜索和分类中未显示的备份。列表将恢复 BOSS 与精魄顺序，存档文件保持原样。",
                    "重置手动顺序", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try
            {
                var empty = new ManualOrder(store, OrderDirectory(), false);
                empty.Reset();
                manual = empty;
                manualReadFailed = false;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "手动顺序未重置"); return; }
            orderedRows = null;
            RefreshList(Selection, true);
            orderHint.Text = "已恢复 BOSS 与精魄顺序";
            backupView.Focus();
        }

        void UpdateManualKey(BackupSet before, BackupSet after)
        {
            if (!LoadManual() || !manual.HasSavedOrder) return;
            try
            {
                if (after == null) manual.Forget(before);
                else manual.Rename(before, after);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "备份操作已完成，但手动顺序未能同步更新。\r\n" + ex.Message,
                    "手动排序", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (backupView != null && backupView.Focused && Editing)
            {
                switch (keyData)
                {
                    case Keys.Alt | Keys.Up: MoveSelected(-1, false); return true;
                    case Keys.Alt | Keys.Down: MoveSelected(1, false); return true;
                    case Keys.Alt | Keys.Home: MoveSelected(-1, true); return true;
                    case Keys.Alt | Keys.End: MoveSelected(1, true); return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ConfigureReorderDrag()
        {
            try { backupView.AllowDrop = true; }
            catch (InvalidOperationException) { return; }
            backupView.ItemDrag += delegate(object sender, ItemDragEventArgs e)
            {
                var item = e.Item as ListViewItem;
                if (e.Button != MouseButtons.Left || item == null || !item.Selected || !CanMove) return;
                dragging = item;
                nextScroll = DateTime.MinValue;
                try
                {
                    var data = new DataObject();
                    data.SetData(DragType, false, "row");
                    backupView.DoDragDrop(data, DragDropEffects.Move);
                }
                finally { dragging = null; ClearHover(); }
            };
            backupView.DragEnter += OnOrderDrag;
            backupView.DragOver += OnOrderDrag;
            backupView.DragLeave += delegate { ClearHover(); };
            backupView.DragDrop += delegate(object sender, DragEventArgs e)
            {
                int to = DropPosition(e, false);
                ClearHover();
                e.Effect = to < 0 ? DragDropEffects.None : DragDropEffects.Move;
                if (to < 0) return;
                int from = dragging.Index;
                dragging = null;
                MoveVisible(from, to);
            };
        }

        void ClearHover()
        {
            if (hover == null) return;
            hover.BackColor = oldColor;
            hover = null;
            UpdateOrderBar();
        }

        void OnOrderDrag(object sender, DragEventArgs e)
        {
            e.Effect = DropPosition(e, true) >= 0 ? DragDropEffects.Move : DragDropEffects.None;
        }

        int DropPosition(DragEventArgs e, bool preview)
        {
            if (dragging == null || !CanMove || dragging.ListView != backupView || !dragging.Selected ||
                !e.Data.GetDataPresent(DragType, false)) return -1;
            Point pt = backupView.PointToClient(new Point(e.X, e.Y));
            if (!backupView.ClientRectangle.Contains(pt)) return -1;
            var hit = backupView.GetItemAt(pt.X, pt.Y);
            int count = backupView.Items.Count;
            if (hit == null)
            {
                var last = backupView.Items[count - 1];
                if (pt.Y < last.Bounds.Bottom) { ClearHover(); return -1; }
                hit = last;
            }
            int index = hit.Index;
            bool after = pt.Y >= hit.Bounds.Top + hit.Bounds.Height / 2;
            int to = ManualOrder.DropIndex(dragging.Index, index, after);
            if (preview)
            {
                if (DateTime.UtcNow >= nextScroll)
                {
                    int edge = Math.Max(10, hit.Bounds.Height / 2);
                    if (pt.Y >= backupView.ClientSize.Height - edge && index < count - 1)
                        backupView.EnsureVisible(index + 1);
                    else if (index > 0 && hit == backupView.TopItem && !after)
                        backupView.EnsureVisible(index - 1);
                    nextScroll = DateTime.UtcNow.AddMilliseconds(130);
                }
                if (hover != hit)
                {
                    ClearHover();
                    hover = hit;
                    oldColor = hit.BackColor;
                    hit.BackColor = Color.FromArgb(203, 230, 252);
                }
                orderHint.Text = to == dragging.Index ? "当前位置" :
                    "移到第 " + (index + 1) + " 行" + (after ? "下方" : "上方");
            }
            return to;
        }
    }
}
