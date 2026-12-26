using System;
using System.Windows.Forms;

namespace WuKong_Saved_Backup_Recover
{
    public partial class Saved_RecoverRename : Form
    {
        readonly SlotStore store;
        readonly BackupSet item;
        internal BackupSet Renamed { get; private set; }
        internal Saved_RecoverRename(SlotStore store, BackupSet item)
        {
            this.store = store;
            this.item = item;
            InitializeComponent();
        }

        private void Saved_RecoverRename_Load(object sender, EventArgs e)
        {
            label_info_SavedName.Text = "原备份名称";
            label_SavedName.AutoEllipsis = true;
            label_SavedName.Text = item.Name;
            label_SavedName.UseMnemonic = false;
            label_illegal.Text = item.Kind == "Legacy" ?
                "整份备份共用一个名称，改名对其中所有账号和档位生效。\r\n不会修改存档文件的名称或内容。" :
                "只修改整份备份的备注，保留档位编号和备份日期。";
            textBox_keyword.MaxLength = item.Kind == "Legacy" ? 255 : 48;
            textBox_keyword.Text = BackupList.Title(item);
            textBox_keyword.SelectAll();
        }

        private void textBox_keyword_TextChanged(object sender, EventArgs e)
        {
            button_ok.Enabled = !String.IsNullOrWhiteSpace(textBox_keyword.Text);
        }

        private void button_ok_Click(object sender, EventArgs e)
        {
            try
            {
                Renamed = store.Rename(item, textBox_keyword.Text);
                DialogResult = DialogResult.OK;
            }
            catch (Exception error) { MessageBox.Show(this, error.Message, "无法重命名"); }
        }
    }
}
