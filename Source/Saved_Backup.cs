using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Linq;

namespace WuKong_Saved_Backup_Recover
{
    public partial class Saved_Backup : Form
    {
        readonly SlotStore store;

        // Keep the exact files shown at load time. BackupAll verifies that snapshot again.
        sealed class AllSlotsChoice
        {
            internal readonly IList<SlotFile> Files;
            internal AllSlotsChoice(IList<SlotFile> files) { Files = files; }
            public override string ToString() { return "全部档位（共 " + Files.Count + " 档，仅当前账号）"; }
        }

        internal Saved_Backup(SlotStore store)
        {
            this.store = store;
            InitializeComponent();
            label_User.Text = store.Account;
            slotPicker.SelectedIndexChanged += textBox_keyword_TextChanged;
            textBox_keyword.MaxLength = 48;
        }

        private void Saved_Backup_Load(object sender, EventArgs e)
        {
            try
            {
                bool complete;
                var choices = BackupSlotChoice.Read(store, out complete);
                foreach (var choice in choices)
                {
                    slotPicker.Items.Add(choice);
                    int width = TextRenderer.MeasureText(choice.ToString(), slotPicker.Font).Width
                        + SystemInformation.VerticalScrollBarWidth + 12;
                    if (width > slotPicker.DropDownWidth) slotPicker.DropDownWidth = width;
                }

                if (choices.Count == 0)
                    label_Explanation.Text = "未找到可读的编号存档。请确认账号和路径，或等游戏保存完成后再试。";
                else if (!complete)
                {
                    label_Explanation.Text = "档位不完整，无法判断当前档。可单独备份可读档位，\r\n或等游戏保存结束后重新打开窗口。";
                    slotPicker.SelectedIndex = -1;
                }
                else
                {
                    string hint = choices[0].IsCurrent
                        ? choices[0].Label + "　按存档修改时间判断"
                        : "多个档位的修改时间并列最新，请核对档号。";
                    if (choices.Count > 1)
                    {
                        slotPicker.Items.Add(new AllSlotsChoice(choices.Select(c => c.File).ToList()));
                        slotPicker.SelectedIndex = -1;
                        label_Explanation.Text = hint + "\r\n保存完成后可选单个档位，或在末尾选“全部档位”。";
                    }
                    else
                    {
                        slotPicker.SelectedIndex = 0;
                        label_Explanation.Text = hint + "\r\n只有一个可用档位，已选中。请等游戏保存完成。";
                    }
                }
                textBox_keyword_TextChanged(null, EventArgs.Empty);
                ActiveControl = slotPicker.SelectedIndex == 0 ? (Control)textBox_keyword : slotPicker;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "存档读取失败"); Close(); }
        }

        SlotFile SelectedSlot
        {
            get
            {
                var choice = slotPicker.SelectedItem as BackupSlotChoice;
                return choice == null ? null : choice.File;
            }
        }

        private void button_ok_Click(object sender, EventArgs e)
        {
            var batch = slotPicker.SelectedItem as AllSlotsChoice;
            if (batch != null) { BackupAll(batch); return; }
            var slot = SelectedSlot;
            if (slot == null) return;
            try
            {
                var backup = store.Backup(slot, textBox_keyword.Text);
                MessageBox.Show(this, "已备份并校验 " + slot.Name + "\r\n\r\n" + backup.Name +
                    "\r\n按 Ctrl+F12 可查看和还原。", "单档备份完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "备份失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        void BackupAll(AllSlotsChoice batch)
        {
            BackupSet backup;
            try
            {
                button_ok.Enabled = false;
                UseWaitCursor = true;
                label_illegal.Text = "正在核对当前账号的全部编号存档…";
                label_illegal.Refresh();
                backup = store.BackupAll(batch.Files, textBox_keyword.Text, delegate(int count)
                {
                    label_illegal.Text = "正在备份并校验 " + count + " / " + batch.Files.Count + " 档…";
                    label_illegal.Refresh();
                });
            }
            catch (Exception ex)
            {
                UseWaitCursor = false;
                MessageBox.Show(this, ex.Message + "\r\n\r\n如存档已变化，请等游戏保存完成后重新打开备份窗口。",
                    "全部档位备份未完成", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                UseWaitCursor = false;
                textBox_keyword_TextChanged(null, EventArgs.Empty);
            }
            MessageBox.Show(this, "已将当前账号的 " + batch.Files.Count + " 个档位保存为一份备份并通过校验。\r\n\r\n" +
                backup.Name + "\r\n\r\n按 Ctrl+F12 可单独还原一个档位，也可一次还原全部档位。",
                "全部档位备份完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
        }

        private void textBox_keyword_TextChanged(object sender, EventArgs e)
        {
            var slot = SelectedSlot;
            var batch = slotPicker.SelectedItem as AllSlotsChoice;
            button_ok.Enabled = slot != null || batch != null;
            button_ok.Text = batch == null ? "确认(Confirm)" : "备份全部档位";
            if (batch != null)
            {
                label_SavedName.Text = SlotStore.DisplayAllName(textBox_keyword.Text, DateTime.Now);
                label_illegal.Text = "当前账号的 " + batch.Files.Count + " 个编号存档将保存为一份备份。\r\n可单独还原，也可一次还原全部档位。";
                return;
            }
            label_SavedName.Text = slot == null ? (slotPicker.Items.Count == 0 ? "没有可用档位" : "请先选择备份范围") :
                SlotStore.DisplayName(slot, textBox_keyword.Text, DateTime.Now);
            label_illegal.Text = slot == null ? "只备份编号存档，不复制其他账号或设置。" :
                "仅备份 " + slot.Name + "\r\n备注中的文件名非法字符会自动去掉。";
        }
    }
}
