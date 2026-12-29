namespace WuKong_Saved_Backup_Recover
{
    partial class Saved_Recover
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.label_title = new System.Windows.Forms.Label();
            this.label_info_SavedRecover = new System.Windows.Forms.Label();
            this.button_Recover = new System.Windows.Forms.Button();
            this.backupView = new System.Windows.Forms.ListView();
            this.sortPicker = new System.Windows.Forms.ComboBox();
            this.sortLabel = new System.Windows.Forms.Label();
            this.searchLabel = new System.Windows.Forms.Label();
            this.searchBox = new System.Windows.Forms.TextBox();
            this.clearSearch = new System.Windows.Forms.Button();
            this.resultCount = new System.Windows.Forms.Label();
            this.label_User = new System.Windows.Forms.Label();
            this.label_info_User = new System.Windows.Forms.Label();
            this.label_Explanation = new System.Windows.Forms.Label();
            this.groupBox_SavedPath = new System.Windows.Forms.GroupBox();
            this.button_Delete = new System.Windows.Forms.Button();
            this.button_Purge = new System.Windows.Forms.Button();
            this.checkCount = new System.Windows.Forms.Label();
            this.checkAll = new System.Windows.Forms.Button();
            this.clearChecks = new System.Windows.Forms.Button();
            this.groupBox_Button = new System.Windows.Forms.GroupBox();
            this.button_Rename = new System.Windows.Forms.Button();
            this.groupBox_SavedPath.SuspendLayout();
            this.groupBox_Button.SuspendLayout();
            this.SuspendLayout();
            // 
            // label_title
            // 
            this.label_title.AutoSize = true;
            this.label_title.Font = new System.Drawing.Font("微软雅黑", 15F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.label_title.Location = new System.Drawing.Point(160, 14);
            this.label_title.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.label_title.Name = "label_title";
            this.label_title.Size = new System.Drawing.Size(504, 27);
            this.label_title.TabIndex = 2;
            this.label_title.Text = "存档还原和管理(Saved Recover and Management)";
            // 
            // label_info_SavedRecover
            // 
            this.label_info_SavedRecover.AutoSize = true;
            this.label_info_SavedRecover.Font = new System.Drawing.Font("微软雅黑", 10F, System.Drawing.FontStyle.Bold);
            this.label_info_SavedRecover.Location = new System.Drawing.Point(14, 25);
            this.label_info_SavedRecover.Name = "label_info_SavedRecover";
            this.label_info_SavedRecover.Size = new System.Drawing.Size(74, 24);
            this.label_info_SavedRecover.TabIndex = 4;
            this.label_info_SavedRecover.Text = "备份分类";
            this.label_info_SavedRecover.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // button_Recover
            // 
            this.button_Recover.Font = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.button_Recover.Location = new System.Drawing.Point(11, 111);
            this.button_Recover.Name = "button_Recover";
            this.button_Recover.Size = new System.Drawing.Size(146, 40);
            this.button_Recover.TabIndex = 2;
            this.button_Recover.Text = "还原(Recover)";
            this.button_Recover.UseVisualStyleBackColor = true;
            this.button_Recover.Click += new System.EventHandler(this.button_ok_Click);
            // 
            // backupView
            //
            this.backupView.Name = "backupView";
            this.backupView.AccessibleName = "备份列表";
            this.backupView.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.backupView.Location = new System.Drawing.Point(13, 93);
            this.backupView.Size = new System.Drawing.Size(568, 232);
            this.backupView.View = System.Windows.Forms.View.Details;
            this.backupView.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Clickable;
            this.backupView.FullRowSelect = true;
            this.backupView.HideSelection = false;
            this.backupView.MultiSelect = false;
            this.backupView.UseCompatibleStateImageBehavior = false;
            this.backupView.ShowItemToolTips = true;
            this.backupView.Columns.Add("备份名称", 260);
            this.backupView.Columns.Add("备份时间", 168);
            this.backupView.Columns.Add("档位", 112);
            this.backupView.TabIndex = 4;
            //
            // sortLabel and sortPicker
            //
            this.sortLabel.Name = "sortLabel";
            this.sortLabel.AutoSize = true;
            this.sortLabel.Font = new System.Drawing.Font("微软雅黑", 10F, System.Drawing.FontStyle.Bold);
            this.sortLabel.Location = new System.Drawing.Point(312, 25);
            this.sortLabel.Text = "排序方式";
            this.sortPicker.Name = "sortPicker";
            this.sortPicker.AccessibleName = "排序方式";
            this.sortPicker.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.sortPicker.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.sortPicker.Location = new System.Drawing.Point(395, 22);
            this.sortPicker.Width = 186;
            this.sortPicker.TabIndex = 1;
            //
            // Filter the current source by the text in the name column.
            //
            this.searchLabel.Name = "searchLabel";
            this.searchLabel.AutoSize = true;
            this.searchLabel.Font = this.sortLabel.Font;
            this.searchLabel.Location = new System.Drawing.Point(14, 60);
            this.searchLabel.Text = "搜索名称";
            this.searchBox.Name = "searchBox";
            this.searchBox.AccessibleName = "搜索备份名称";
            this.searchBox.AccessibleDescription = "可输入部分备份名称、BOSS 或精魄的原名、别名、外号及化身招式。";
            this.searchBox.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.searchBox.Location = new System.Drawing.Point(100, 57);
            this.searchBox.Width = 282;
            this.searchBox.TabIndex = 2;
            this.clearSearch.Name = "clearSearch";
            this.clearSearch.AccessibleName = "清空搜索";
            this.clearSearch.Text = "清空";
            this.clearSearch.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.clearSearch.Location = new System.Drawing.Point(392, 55);
            this.clearSearch.Size = new System.Drawing.Size(64, 29);
            this.clearSearch.UseVisualStyleBackColor = true;
            this.clearSearch.TabIndex = 3;
            this.clearSearch.Enabled = false;
            this.resultCount.Name = "resultCount";
            this.resultCount.AccessibleName = "备份数量";
            this.resultCount.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.resultCount.Location = new System.Drawing.Point(460, 55);
            this.resultCount.Size = new System.Drawing.Size(121, 29);
            this.resultCount.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            //
            // label_User
            // 
            this.label_User.Font = new System.Drawing.Font("微软雅黑", 8F);
            this.label_User.Location = new System.Drawing.Point(14, 411);
            this.label_User.Name = "label_User";
            this.label_User.Size = new System.Drawing.Size(566, 40);
            this.label_User.TabIndex = 11;
            this.label_User.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // label_info_User
            // 
            this.label_info_User.Font = new System.Drawing.Font("微软雅黑", 10F, System.Drawing.FontStyle.Bold);
            this.label_info_User.Location = new System.Drawing.Point(8, 370);
            this.label_info_User.Name = "label_info_User";
            this.label_info_User.Size = new System.Drawing.Size(85, 39);
            this.label_info_User.TabIndex = 10;
            this.label_info_User.Text = "还原档位";
            this.label_info_User.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // label_Explanation
            // 
            this.label_Explanation.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.label_Explanation.ForeColor = System.Drawing.SystemColors.GrayText;
            this.label_Explanation.Location = new System.Drawing.Point(24, 48);
            this.label_Explanation.Name = "label_Explanation";
            this.label_Explanation.Size = new System.Drawing.Size(777, 33);
            this.label_Explanation.TabIndex = 12;
            this.label_Explanation.Text = "只还原选中的同名文件。";
            // 
            // groupBox_SavedPath
            // 
            this.groupBox_SavedPath.Controls.Add(this.searchLabel);
            this.groupBox_SavedPath.Controls.Add(this.searchBox);
            this.groupBox_SavedPath.Controls.Add(this.clearSearch);
            this.groupBox_SavedPath.Controls.Add(this.resultCount);
            this.groupBox_SavedPath.Controls.Add(this.backupView);
            this.groupBox_SavedPath.Controls.Add(this.sortLabel);
            this.groupBox_SavedPath.Controls.Add(this.sortPicker);
            this.groupBox_SavedPath.Controls.Add(this.label_info_SavedRecover);
            this.groupBox_SavedPath.Controls.Add(this.label_User);
            this.groupBox_SavedPath.Controls.Add(this.label_info_User);
            this.groupBox_SavedPath.Location = new System.Drawing.Point(24, 82);
            this.groupBox_SavedPath.Name = "groupBox_SavedPath";
            this.groupBox_SavedPath.Size = new System.Drawing.Size(595, 464);
            this.groupBox_SavedPath.TabIndex = 13;
            this.groupBox_SavedPath.TabStop = false;
            // 
            // button_Delete
            // 
            this.button_Delete.Font = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.button_Delete.ForeColor = System.Drawing.SystemColors.ControlText;
            this.button_Delete.Location = new System.Drawing.Point(11, 291);
            this.button_Delete.Name = "button_Delete";
            this.button_Delete.Size = new System.Drawing.Size(146, 40);
            this.button_Delete.TabIndex = 4;
            this.button_Delete.Text = "移除(Remove)";
            this.button_Delete.UseVisualStyleBackColor = true;
            this.button_Delete.Click += new System.EventHandler(this.button_del_Click);
            // 
            // groupBox_Button
            // 
            this.checkCount.Name = "checkCount";
            this.checkCount.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.checkCount.Location = new System.Drawing.Point(6, 22);
            this.checkCount.Size = new System.Drawing.Size(156, 26);
            this.checkCount.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.checkCount.Visible = false;
            this.checkAll.Name = "checkAll";
            this.checkAll.Text = "全选";
            this.checkAll.AccessibleName = "全选当前列表的还原前副本";
            this.checkAll.Font = this.checkCount.Font;
            this.checkAll.Location = new System.Drawing.Point(11, 54);
            this.checkAll.Size = new System.Drawing.Size(61, 32);
            this.checkAll.TabIndex = 0;
            this.checkAll.Visible = false;
            this.checkAll.UseVisualStyleBackColor = true;
            this.clearChecks.Name = "clearChecks";
            this.clearChecks.Text = "取消全选";
            this.clearChecks.AccessibleName = "取消所有勾选";
            this.clearChecks.Font = this.checkCount.Font;
            this.clearChecks.Location = new System.Drawing.Point(78, 54);
            this.clearChecks.Size = new System.Drawing.Size(79, 32);
            this.clearChecks.TabIndex = 1;
            this.clearChecks.Visible = false;
            this.clearChecks.UseVisualStyleBackColor = true;
            this.groupBox_Button.Controls.Add(this.checkCount);
            this.groupBox_Button.Controls.Add(this.checkAll);
            this.groupBox_Button.Controls.Add(this.clearChecks);
            this.button_Purge.Name = "button_Purge";
            this.button_Purge.Font = new System.Drawing.Font("微软雅黑", 10F, System.Drawing.FontStyle.Bold);
            this.button_Purge.ForeColor = System.Drawing.Color.DarkRed;
            this.button_Purge.Text = "永久删除…";
            this.button_Purge.AccessibleName = "永久删除选中的还原前副本";
            this.button_Purge.Location = new System.Drawing.Point(11, 381);
            this.button_Purge.Size = new System.Drawing.Size(146, 40);
            this.button_Purge.TabIndex = 5;
            this.button_Purge.UseVisualStyleBackColor = true;
            this.button_Purge.Visible = false;
            this.button_Purge.Enabled = false;
            this.button_Purge.Click += new System.EventHandler(this.button_Purge_Click);
            this.groupBox_Button.Controls.Add(this.button_Purge);
            this.groupBox_Button.Controls.Add(this.button_Rename);
            this.groupBox_Button.Controls.Add(this.button_Recover);
            this.groupBox_Button.Controls.Add(this.button_Delete);
            this.groupBox_Button.Location = new System.Drawing.Point(633, 82);
            this.groupBox_Button.Name = "groupBox_Button";
            this.groupBox_Button.Size = new System.Drawing.Size(168, 464);
            this.groupBox_Button.TabIndex = 14;
            this.groupBox_Button.TabStop = false;
            // 
            // button_Rename
            // 
            this.button_Rename.Font = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.button_Rename.Location = new System.Drawing.Point(11, 201);
            this.button_Rename.Name = "button_Rename";
            this.button_Rename.Size = new System.Drawing.Size(146, 40);
            this.button_Rename.TabIndex = 3;
            this.button_Rename.Text = "重命名(Rename)";
            this.button_Rename.UseVisualStyleBackColor = true;
            this.button_Rename.Click += new System.EventHandler(this.button_Rename_Click);
            // 
            // Saved_Recover
            // 
            this.label_User.AutoEllipsis = true;
            this.label_User.UseMnemonic = false;
            this.label_Explanation.UseMnemonic = false;
            this.groupBox_SavedPath.TabIndex = 0;
            this.groupBox_Button.TabIndex = 1;
            this.AcceptButton = this.button_Recover;
            this.sourcePicker = new System.Windows.Forms.ComboBox();
            this.sourcePicker.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.sourcePicker.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.sourcePicker.Location = new System.Drawing.Point(100, 22);
            this.sourcePicker.Width = 191;
            this.sourcePicker.Name = "sourcePicker";
            this.sourcePicker.AccessibleName = "备份分类";
            this.sourcePicker.TabIndex = 0;
            this.groupBox_SavedPath.Controls.Add(this.sourcePicker);
            this.slotPicker = new System.Windows.Forms.ComboBox();
            this.slotPicker.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.slotPicker.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.slotPicker.Location = new System.Drawing.Point(100, 376);
            this.slotPicker.Width = 481;
            this.slotPicker.Name = "slotPicker";
            this.slotPicker.AccessibleName = "还原档位";
            this.slotPicker.TabIndex = 10;
            this.groupBox_SavedPath.Controls.Add(this.slotPicker);
            this.CreateOrderBar();
            this.AutoScaleDimensions = new System.Drawing.SizeF(9F, 19F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(825, 567);
            this.Controls.Add(this.groupBox_Button);
            this.Controls.Add(this.groupBox_SavedPath);
            this.Controls.Add(this.label_Explanation);
            this.Controls.Add(this.label_title);
            this.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            this.Icon = Properties.Resources.AppIcon;
            this.Margin = new System.Windows.Forms.Padding(4, 5, 4, 5);
            this.MaximizeBox = false;
            this.Name = "Saved_Recover";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "存档还原和管理(Saved Recover and Management)";
            this.Load += new System.EventHandler(this.Saved_Recover_Load);
            this.groupBox_SavedPath.ResumeLayout(false);
            this.groupBox_SavedPath.PerformLayout();
            this.groupBox_Button.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion
        private System.Windows.Forms.ComboBox slotPicker;
        private System.Windows.Forms.ComboBox sourcePicker;

        private System.Windows.Forms.Label label_title;
        private System.Windows.Forms.Label label_info_SavedRecover;
        private System.Windows.Forms.Button button_Recover;
        private System.Windows.Forms.ListView backupView;
        private System.Windows.Forms.ComboBox sortPicker;
        private System.Windows.Forms.Label sortLabel;
        private System.Windows.Forms.Label searchLabel;
        private System.Windows.Forms.TextBox searchBox;
        private System.Windows.Forms.Button clearSearch;
        private System.Windows.Forms.Label resultCount;
        private System.Windows.Forms.Label label_User;
        private System.Windows.Forms.Label label_info_User;
        private System.Windows.Forms.Label label_Explanation;
        private System.Windows.Forms.GroupBox groupBox_SavedPath;
        private System.Windows.Forms.Button button_Delete;
        private System.Windows.Forms.Button button_Purge;
        private System.Windows.Forms.Label checkCount;
        private System.Windows.Forms.Button checkAll;
        private System.Windows.Forms.Button clearChecks;
        private System.Windows.Forms.GroupBox groupBox_Button;
        private System.Windows.Forms.Button button_Rename;
    }
}