#nullable disable
namespace Launcher.UI {
	partial class ConfigForm {
		/// <summary>
		/// 必要なデザイナ変数です。
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// 使用中のリソースをすべてクリーンアップします。
		/// </summary>
		/// <param name="disposing">マネージ リソースが破棄される場合 true、破棄されない場合は false です。</param>
		protected override void Dispose(bool disposing) {
			if (disposing && (components != null)) {
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows フォーム デザイナで生成されたコード

		/// <summary>
		/// デザイナ サポートに必要なメソッドです。このメソッドの内容を
		/// コード エディタで変更しないでください。
		/// </summary>
		private void InitializeComponent() {
            this.panelContents = new Launcher.UI.ContentsPanel();
            this.panelFooter = new System.Windows.Forms.Panel();
            this.buttonOk = new System.Windows.Forms.Button();
            this.buttonCancel = new System.Windows.Forms.Button();
            this.groupBox1 = new System.Windows.Forms.GroupBox();
            this.comboBox1 = new System.Windows.Forms.ComboBox();
            this.label1 = new System.Windows.Forms.Label();
            this.checkBox4 = new System.Windows.Forms.CheckBox();
            this.checkBox3 = new System.Windows.Forms.CheckBox();
            this.checkBox2 = new System.Windows.Forms.CheckBox();
            this.checkBox1 = new System.Windows.Forms.CheckBox();
            this.groupBox2 = new System.Windows.Forms.GroupBox();
            this.radioButtonList1 = new Launcher.UI.RadioButtonList();
            this.label2 = new System.Windows.Forms.Label();
            this.checkBox5 = new System.Windows.Forms.CheckBox();
            this.groupBox3 = new System.Windows.Forms.GroupBox();
            this.radioButtonList2 = new Launcher.UI.RadioButtonList();
            this.label3 = new System.Windows.Forms.Label();
            this.groupBox4 = new System.Windows.Forms.GroupBox();
            this.button1 = new System.Windows.Forms.Button();
            this.comboBox2 = new System.Windows.Forms.ComboBox();
            this.label4 = new System.Windows.Forms.Label();
            this.checkBox10 = new System.Windows.Forms.CheckBox();
            this.checkBox9 = new System.Windows.Forms.CheckBox();
            this.checkBox8 = new System.Windows.Forms.CheckBox();
            this.checkBox7 = new System.Windows.Forms.CheckBox();
            this.checkBox6 = new System.Windows.Forms.CheckBox();
            this.registerStartup1 = new Launcher.UI.RegisterStartup();
            this.groupBox5 = new System.Windows.Forms.GroupBox();
            this.checkBox11 = new System.Windows.Forms.CheckBox();
            this.groupBox6 = new System.Windows.Forms.GroupBox();
            this.comboBox3 = new System.Windows.Forms.ComboBox();
            this.label5 = new System.Windows.Forms.Label();
            this.numericUpDown1 = new System.Windows.Forms.NumericUpDown();
            this.label6 = new System.Windows.Forms.Label();
            this.numericUpDown2 = new System.Windows.Forms.NumericUpDown();
            this.label7 = new System.Windows.Forms.Label();
            this.groupBox7 = new System.Windows.Forms.GroupBox();
            this.comboBoxM = new System.Windows.Forms.ComboBox();
            this.labelM = new System.Windows.Forms.Label();
            this.checkBoxM4 = new System.Windows.Forms.CheckBox();
            this.checkBoxM3 = new System.Windows.Forms.CheckBox();
            this.checkBoxM2 = new System.Windows.Forms.CheckBox();
            this.checkBoxM1 = new System.Windows.Forms.CheckBox();
            this.panelContents.SuspendLayout();
            this.panelFooter.SuspendLayout();
            this.groupBox1.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox3.SuspendLayout();
            this.groupBox4.SuspendLayout();
            this.groupBox5.SuspendLayout();
            this.groupBox6.SuspendLayout();
            this.groupBox7.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown1)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown2)).BeginInit();
            this.SuspendLayout();
            //
            // panelContents
            //
            this.panelContents.AutoScroll = true;
            this.panelContents.Controls.Add(this.groupBox7);
            this.panelContents.Controls.Add(this.groupBox6);
            this.panelContents.Controls.Add(this.groupBox5);
            this.panelContents.Controls.Add(this.groupBox4);
            this.panelContents.Controls.Add(this.groupBox3);
            this.panelContents.Controls.Add(this.groupBox2);
            this.panelContents.Controls.Add(this.groupBox1);
            this.panelContents.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelContents.Location = new System.Drawing.Point(0, 0);
            this.panelContents.Name = "panelContents";
            this.panelContents.Size = new System.Drawing.Size(524, 456);
            this.panelContents.TabIndex = 0;
            //
            // panelFooter
            //
            this.panelFooter.Controls.Add(this.buttonCancel);
            this.panelFooter.Controls.Add(this.buttonOk);
            this.panelFooter.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.panelFooter.Location = new System.Drawing.Point(0, 456);
            this.panelFooter.Name = "panelFooter";
            this.panelFooter.Size = new System.Drawing.Size(524, 35);
            this.panelFooter.TabIndex = 1;
            //
            // buttonOk
            //
            this.buttonOk.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonOk.DialogResult = System.Windows.Forms.DialogResult.OK;
            this.buttonOk.Location = new System.Drawing.Point(361, 4);
            this.buttonOk.Name = "buttonOk";
            this.buttonOk.Size = new System.Drawing.Size(75, 23);
            this.buttonOk.TabIndex = 7;
            this.buttonOk.Text = "保存";
            this.buttonOk.UseVisualStyleBackColor = true;
            this.buttonOk.Click += new System.EventHandler(this.buttonOk_Click);
            //
            // buttonCancel
            //
            this.buttonCancel.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.buttonCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.buttonCancel.Location = new System.Drawing.Point(441, 4);
            this.buttonCancel.Name = "buttonCancel";
            this.buttonCancel.Size = new System.Drawing.Size(75, 23);
            this.buttonCancel.TabIndex = 8;
            this.buttonCancel.Text = "閉じる";
            this.buttonCancel.UseVisualStyleBackColor = true;
            //
            // groupBox1
            //
            this.groupBox1.Controls.Add(this.comboBox1);
            this.groupBox1.Controls.Add(this.label1);
            this.groupBox1.Controls.Add(this.checkBox4);
            this.groupBox1.Controls.Add(this.checkBox3);
            this.groupBox1.Controls.Add(this.checkBox2);
            this.groupBox1.Controls.Add(this.checkBox1);
            this.groupBox1.Location = new System.Drawing.Point(FormsHelper.DialogMargin, FormsHelper.DialogMargin);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new System.Drawing.Size(200, 100);
            this.groupBox1.TabIndex = 0;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "ホットキー";
            //
            // comboBox1
            //
            this.comboBox1.AccessibleName = "キー";
            this.comboBox1.DropDownHeight = 206;
            this.comboBox1.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBox1.FormattingEnabled = true;
            this.comboBox1.IntegralHeight = false;
            this.comboBox1.ItemHeight = 12;
            this.comboBox1.Location = new System.Drawing.Point(88, 40);
            this.comboBox1.Name = "comboBox1";
            this.comboBox1.Size = new System.Drawing.Size(104, 20);
            this.comboBox1.TabIndex = 5;
            //
            // label1
            //
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(72, 44);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(11, 12);
            this.label1.TabIndex = 4;
            this.label1.Text = "+";
            //
            // checkBox4
            //
            this.checkBox4.AutoSize = true;
            this.checkBox4.Location = new System.Drawing.Point(16, 72);
            this.checkBox4.Name = "checkBox4";
            this.checkBox4.Size = new System.Drawing.Size(42, 16);
            this.checkBox4.TabIndex = 3;
            this.checkBox4.Text = "Win";
            this.checkBox4.UseVisualStyleBackColor = true;
            //
            // checkBox3
            //
            this.checkBox3.AutoSize = true;
            this.checkBox3.Location = new System.Drawing.Point(16, 56);
            this.checkBox3.Name = "checkBox3";
            this.checkBox3.Size = new System.Drawing.Size(48, 16);
            this.checkBox3.TabIndex = 2;
            this.checkBox3.Text = "Shift";
            this.checkBox3.UseVisualStyleBackColor = true;
            //
            // checkBox2
            //
            this.checkBox2.AutoSize = true;
            this.checkBox2.Location = new System.Drawing.Point(16, 40);
            this.checkBox2.Name = "checkBox2";
            this.checkBox2.Size = new System.Drawing.Size(39, 16);
            this.checkBox2.TabIndex = 1;
            this.checkBox2.Text = "Alt";
            this.checkBox2.UseVisualStyleBackColor = true;
            //
            // checkBox1
            //
            this.checkBox1.AutoSize = true;
            this.checkBox1.Location = new System.Drawing.Point(16, 24);
            this.checkBox1.Name = "checkBox1";
            this.checkBox1.Size = new System.Drawing.Size(43, 16);
            this.checkBox1.TabIndex = 0;
            this.checkBox1.Text = "Ctrl";
            this.checkBox1.UseVisualStyleBackColor = true;
            //
            // groupBox2
            //
            this.groupBox2.Controls.Add(this.radioButtonList1);
            this.groupBox2.Controls.Add(this.label2);
            this.groupBox2.Controls.Add(this.checkBox5);
            this.groupBox2.Location = new System.Drawing.Point(FormsHelper.DialogMargin, 224);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new System.Drawing.Size(200, 100);
            this.groupBox2.TabIndex = 2;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "トレイアイコン";
            //
            // radioButtonList1
            //
            this.radioButtonList1.Items = new object[] {
        ((object)("ウィンドウの表示")),
        ((object)("設定"))};
            this.radioButtonList1.Location = new System.Drawing.Point(80, 48);
            this.radioButtonList1.Name = "radioButtonList1";
            this.radioButtonList1.SelectedItem = "ウィンドウの表示";
            this.radioButtonList1.Size = new System.Drawing.Size(100, 32);
            this.radioButtonList1.StringItems = new string[] {
        "ウィンドウの表示",
        "設定"};
            this.radioButtonList1.TabIndex = 2;
            //
            // label2
            //
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(16, 48);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(63, 12);
            this.label2.TabIndex = 1;
            this.label2.Text = "ダブルクリック";
            //
            // checkBox5
            //
            this.checkBox5.AutoSize = true;
            this.checkBox5.Location = new System.Drawing.Point(16, 24);
            this.checkBox5.Name = "checkBox5";
            this.checkBox5.Size = new System.Drawing.Size(137, 16);
            this.checkBox5.TabIndex = 0;
            this.checkBox5.Text = "トレイアイコンを表示する";
            this.checkBox5.UseVisualStyleBackColor = true;
            //
            // groupBox3
            //
            this.groupBox3.Controls.Add(this.radioButtonList2);
            this.groupBox3.Controls.Add(this.label3);
            this.groupBox3.Location = new System.Drawing.Point(FormsHelper.DialogMargin, 332);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new System.Drawing.Size(200, 120);
            this.groupBox3.TabIndex = 3;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "コマンドリスト";
            //
            // radioButtonList2
            //
            this.radioButtonList2.Items = new object[] {
        ((object)("実行")),
        ((object)("フォルダを開く")),
        ((object)("設定")),
        ((object)("削除"))};
            this.radioButtonList2.Location = new System.Drawing.Point(80, 24);
            this.radioButtonList2.Name = "radioButtonList2";
            this.radioButtonList2.SelectedItem = "実行";
            this.radioButtonList2.Size = new System.Drawing.Size(85, 64);
            this.radioButtonList2.StringItems = new string[] {
        "実行",
        "フォルダを開く",
        "設定",
        "削除"};
            this.radioButtonList2.TabIndex = 1;
            //
            // label3
            //
            this.label3.AutoSize = true;
            this.label3.Location = new System.Drawing.Point(16, 24);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(63, 12);
            this.label3.TabIndex = 0;
            this.label3.Text = "ダブルクリック";
            //
            // groupBox4
            //
            this.groupBox4.Controls.Add(this.button1);
            this.groupBox4.Controls.Add(this.comboBox2);
            this.groupBox4.Controls.Add(this.label4);
            this.groupBox4.Controls.Add(this.checkBox11);
            this.groupBox4.Controls.Add(this.checkBox10);
            this.groupBox4.Controls.Add(this.checkBox9);
            this.groupBox4.Controls.Add(this.checkBox8);
            this.groupBox4.Controls.Add(this.checkBox7);
            this.groupBox4.Controls.Add(this.checkBox6);
            this.groupBox4.Location = new System.Drawing.Point(216, FormsHelper.DialogMargin);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new System.Drawing.Size(300, 212);
            this.groupBox4.TabIndex = 4;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "動作・表示";
            //
            // button1
            //
            this.button1.Location = new System.Drawing.Point(70, 176);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(136, 23);
            this.button1.TabIndex = 8;
            this.button1.Text = "置換環境変数の設定";
            this.button1.UseVisualStyleBackColor = true;
            this.button1.Click += new System.EventHandler(this.button1_Click);
            //
            // comboBox2
            //
            this.comboBox2.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBox2.FormattingEnabled = true;
            this.comboBox2.Items.AddRange(new object[] {
            "無効にする",
            "ウィンドウを隠す",
            "らんちゃを終了する"});
            this.comboBox2.Location = new System.Drawing.Point(70, 138);
            this.comboBox2.Name = "comboBox2";
            this.comboBox2.Size = new System.Drawing.Size(121, 20);
            this.comboBox2.TabIndex = 7;
            //
            // label4
            //
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(14, 142);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(44, 12);
            this.label4.TabIndex = 6;
            this.label4.Text = "×ボタン";
            //
            // checkBox10
            //
            this.checkBox10.AutoSize = true;
            this.checkBox10.Location = new System.Drawing.Point(16, 88);
            this.checkBox10.Name = "checkBox10";
            this.checkBox10.Size = new System.Drawing.Size(128, 16);
            this.checkBox10.TabIndex = 4;
            this.checkBox10.Text = "リサイズを禁止する(&R)";
            this.checkBox10.UseVisualStyleBackColor = true;
            //
            // checkBox9
            //
            this.checkBox9.AutoSize = true;
            this.checkBox9.Location = new System.Drawing.Point(16, 72);
            this.checkBox9.Name = "checkBox9";
            this.checkBox9.Size = new System.Drawing.Size(160, 16);
            this.checkBox9.TabIndex = 3;
            this.checkBox9.Text = "非アクティブになったら隠す(&A)";
            this.checkBox9.UseVisualStyleBackColor = true;
            //
            // checkBox8
            //
            this.checkBox8.AutoSize = true;
            this.checkBox8.Location = new System.Drawing.Point(16, 56);
            this.checkBox8.Name = "checkBox8";
            this.checkBox8.Size = new System.Drawing.Size(136, 16);
            this.checkBox8.TabIndex = 2;
            this.checkBox8.Text = "常に手前に表示する(&T)";
            this.checkBox8.UseVisualStyleBackColor = true;
            //
            // checkBox7
            //
            this.checkBox7.AutoSize = true;
            this.checkBox7.Location = new System.Drawing.Point(16, 40);
            this.checkBox7.Name = "checkBox7";
            this.checkBox7.Size = new System.Drawing.Size(153, 16);
            this.checkBox7.TabIndex = 1;
            this.checkBox7.Text = "大きいアイコンを表示する(&I)";
            this.checkBox7.UseVisualStyleBackColor = true;
            //
            // checkBox6
            //
            this.checkBox6.AutoSize = true;
            this.checkBox6.Location = new System.Drawing.Point(16, 24);
            this.checkBox6.Name = "checkBox6";
            this.checkBox6.Size = new System.Drawing.Size(191, 16);
            this.checkBox6.TabIndex = 0;
            this.checkBox6.Text = "起動時にウィンドウを表示しない(&W)";
            this.checkBox6.UseVisualStyleBackColor = true;
            //
            // registerStartup1
            //
            this.registerStartup1.BaseName = "らんちゃ";
            this.registerStartup1.Location = new System.Drawing.Point(8, 16);
            this.registerStartup1.Name = "registerStartup1";
            this.registerStartup1.SendToName = "らんちゃに登録";
            this.registerStartup1.Size = new System.Drawing.Size(284, 102);
            this.registerStartup1.TabIndex = 0;
            //
            // groupBox5
            //
            this.groupBox5.Controls.Add(this.registerStartup1);
            this.groupBox5.Location = new System.Drawing.Point(216, 228);
            this.groupBox5.Name = "groupBox5";
            this.groupBox5.Size = new System.Drawing.Size(300, 128);
            this.groupBox5.TabIndex = 5;
            this.groupBox5.TabStop = false;
            this.groupBox5.Text = "ショートカット";
            //
            // checkBox11
            //
            this.checkBox11.AutoSize = true;
            this.checkBox11.Location = new System.Drawing.Point(16, 105);
            this.checkBox11.Name = "checkBox11";
            this.checkBox11.Size = new System.Drawing.Size(98, 16);
            this.checkBox11.TabIndex = 5;
            this.checkBox11.Text = "実行後隠す(&H)";
            this.checkBox11.UseVisualStyleBackColor = true;
            //
            // groupBox6
            //
            this.groupBox6.Controls.Add(this.comboBox3);
            this.groupBox6.Controls.Add(this.label5);
            this.groupBox6.Controls.Add(this.numericUpDown1);
            this.groupBox6.Controls.Add(this.label6);
            this.groupBox6.Controls.Add(this.numericUpDown2);
            this.groupBox6.Controls.Add(this.label7);
            this.groupBox6.Location = new System.Drawing.Point(216, 364);
            this.groupBox6.Name = "groupBox6";
            this.groupBox6.Size = new System.Drawing.Size(300, 88);
            this.groupBox6.TabIndex = 6;
            this.groupBox6.TabStop = false;
            this.groupBox6.Text = "ボタンランチャー";
            //
            // comboBox3
            //
            this.comboBox3.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBox3.FormattingEnabled = true;
            this.comboBox3.Items.AddRange(new object[] {
            "無効",
            "左ボタンを押しながら右クリック",
            "右ボタンを押しながら左クリック"});
            this.comboBox3.Location = new System.Drawing.Point(80, 22);
            this.comboBox3.Name = "comboBox3";
            this.comboBox3.Size = new System.Drawing.Size(212, 20);
            this.comboBox3.TabIndex = 1;
            //
            // label5
            //
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(14, 26);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(55, 12);
            this.label5.TabIndex = 0;
            this.label5.Text = "起動方法";
            //
            // label6
            //
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(14, 56);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(29, 12);
            this.label6.TabIndex = 2;
            this.label6.Text = "列数";
            //
            // numericUpDown1
            //
            this.numericUpDown1.Location = new System.Drawing.Point(80, 52);
            this.numericUpDown1.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numericUpDown1.Maximum = new decimal(new int[] { 30, 0, 0, 0 });
            this.numericUpDown1.Name = "numericUpDown1";
            this.numericUpDown1.Size = new System.Drawing.Size(60, 19);
            this.numericUpDown1.TabIndex = 3;
            this.numericUpDown1.Value = new decimal(new int[] { 7, 0, 0, 0 });
            //
            // label7
            //
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(160, 56);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(29, 12);
            this.label7.TabIndex = 4;
            this.label7.Text = "行数";
            //
            // numericUpDown2
            //
            this.numericUpDown2.Location = new System.Drawing.Point(200, 52);
            this.numericUpDown2.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            this.numericUpDown2.Maximum = new decimal(new int[] { 30, 0, 0, 0 });
            this.numericUpDown2.Name = "numericUpDown2";
            this.numericUpDown2.Size = new System.Drawing.Size(60, 19);
            this.numericUpDown2.TabIndex = 5;
            this.numericUpDown2.Value = new decimal(new int[] { 7, 0, 0, 0 });
            //
            // groupBox7
            //
            this.groupBox7.Controls.Add(this.comboBoxM);
            this.groupBox7.Controls.Add(this.labelM);
            this.groupBox7.Controls.Add(this.checkBoxM4);
            this.groupBox7.Controls.Add(this.checkBoxM3);
            this.groupBox7.Controls.Add(this.checkBoxM2);
            this.groupBox7.Controls.Add(this.checkBoxM1);
            this.groupBox7.Location = new System.Drawing.Point(FormsHelper.DialogMargin, 116);
            this.groupBox7.Name = "groupBox7";
            this.groupBox7.Size = new System.Drawing.Size(200, 100);
            this.groupBox7.TabIndex = 1;
            this.groupBox7.TabStop = false;
            this.groupBox7.Text = "メモパッドのホットキー";
            //
            // comboBoxM
            //
            this.comboBoxM.AccessibleName = "キー";
            this.comboBoxM.DropDownHeight = 206;
            this.comboBoxM.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.comboBoxM.FormattingEnabled = true;
            this.comboBoxM.IntegralHeight = false;
            this.comboBoxM.ItemHeight = 12;
            this.comboBoxM.Location = new System.Drawing.Point(88, 40);
            this.comboBoxM.Name = "comboBoxM";
            this.comboBoxM.Size = new System.Drawing.Size(104, 20);
            this.comboBoxM.TabIndex = 5;
            //
            // labelM
            //
            this.labelM.AutoSize = true;
            this.labelM.Location = new System.Drawing.Point(72, 44);
            this.labelM.Name = "labelM";
            this.labelM.Size = new System.Drawing.Size(11, 12);
            this.labelM.TabIndex = 4;
            this.labelM.Text = "+";
            //
            // checkBoxM4
            //
            this.checkBoxM4.AutoSize = true;
            this.checkBoxM4.Location = new System.Drawing.Point(16, 72);
            this.checkBoxM4.Name = "checkBoxM4";
            this.checkBoxM4.Size = new System.Drawing.Size(42, 16);
            this.checkBoxM4.TabIndex = 3;
            this.checkBoxM4.Text = "Win";
            this.checkBoxM4.UseVisualStyleBackColor = true;
            //
            // checkBoxM3
            //
            this.checkBoxM3.AutoSize = true;
            this.checkBoxM3.Location = new System.Drawing.Point(16, 56);
            this.checkBoxM3.Name = "checkBoxM3";
            this.checkBoxM3.Size = new System.Drawing.Size(48, 16);
            this.checkBoxM3.TabIndex = 2;
            this.checkBoxM3.Text = "Shift";
            this.checkBoxM3.UseVisualStyleBackColor = true;
            //
            // checkBoxM2
            //
            this.checkBoxM2.AutoSize = true;
            this.checkBoxM2.Location = new System.Drawing.Point(16, 40);
            this.checkBoxM2.Name = "checkBoxM2";
            this.checkBoxM2.Size = new System.Drawing.Size(39, 16);
            this.checkBoxM2.TabIndex = 1;
            this.checkBoxM2.Text = "Alt";
            this.checkBoxM2.UseVisualStyleBackColor = true;
            //
            // checkBoxM1
            //
            this.checkBoxM1.AutoSize = true;
            this.checkBoxM1.Location = new System.Drawing.Point(16, 24);
            this.checkBoxM1.Name = "checkBoxM1";
            this.checkBoxM1.Size = new System.Drawing.Size(43, 16);
            this.checkBoxM1.TabIndex = 0;
            this.checkBoxM1.Text = "Ctrl";
            this.checkBoxM1.UseVisualStyleBackColor = true;
            //
            // ConfigForm
            //
            this.AcceptButton = this.buttonOk;
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 12F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.buttonCancel;
            this.ClientSize = new System.Drawing.Size(524, 491);
            this.Controls.Add(this.panelContents);
            this.Controls.Add(this.panelFooter);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.Name = "ConfigForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "らんちゃ : 設定";
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox5.ResumeLayout(false);
            this.groupBox6.ResumeLayout(false);
            this.groupBox6.PerformLayout();
            this.groupBox7.ResumeLayout(false);
            this.groupBox7.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown1)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numericUpDown2)).EndInit();
            this.panelContents.ResumeLayout(false);
            this.panelContents.PerformLayout();
            this.panelFooter.ResumeLayout(false);
            this.ResumeLayout(false);

		}

		#endregion

		private Launcher.UI.ContentsPanel panelContents;
		private System.Windows.Forms.Panel panelFooter;
		private System.Windows.Forms.Button buttonOk;
		private System.Windows.Forms.Button buttonCancel;
		private System.Windows.Forms.GroupBox groupBox1;
		private System.Windows.Forms.GroupBox groupBox2;
		private System.Windows.Forms.GroupBox groupBox3;
		private System.Windows.Forms.GroupBox groupBox4;
		private Launcher.UI.RegisterStartup registerStartup1;
		private System.Windows.Forms.GroupBox groupBox5;
		private System.Windows.Forms.ComboBox comboBox1;
		private System.Windows.Forms.Label label1;
		private System.Windows.Forms.CheckBox checkBox4;
		private System.Windows.Forms.CheckBox checkBox3;
		private System.Windows.Forms.CheckBox checkBox2;
		private System.Windows.Forms.CheckBox checkBox1;
		private Launcher.UI.RadioButtonList radioButtonList1;
		private System.Windows.Forms.Label label2;
		private System.Windows.Forms.CheckBox checkBox5;
		private Launcher.UI.RadioButtonList radioButtonList2;
		private System.Windows.Forms.Label label3;
		private System.Windows.Forms.ComboBox comboBox2;
		private System.Windows.Forms.Label label4;
		private System.Windows.Forms.CheckBox checkBox10;
		private System.Windows.Forms.CheckBox checkBox9;
		private System.Windows.Forms.CheckBox checkBox8;
		private System.Windows.Forms.CheckBox checkBox7;
        private System.Windows.Forms.CheckBox checkBox6;
		private System.Windows.Forms.Button button1;
        private System.Windows.Forms.CheckBox checkBox11;
        private System.Windows.Forms.GroupBox groupBox6;
        private System.Windows.Forms.ComboBox comboBox3;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.NumericUpDown numericUpDown1;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.NumericUpDown numericUpDown2;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.GroupBox groupBox7;
        private System.Windows.Forms.ComboBox comboBoxM;
        private System.Windows.Forms.Label labelM;
        private System.Windows.Forms.CheckBox checkBoxM4;
        private System.Windows.Forms.CheckBox checkBoxM3;
        private System.Windows.Forms.CheckBox checkBoxM2;
        private System.Windows.Forms.CheckBox checkBoxM1;
	}
}
