namespace InventoryKamera.ui
{
    partial class SettingsForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            CharacterNamesGroupBox = new FlatGroupBox();
            ProfileLabel = new System.Windows.Forms.Label();
            ProfileComboBox = new System.Windows.Forms.ComboBox();
            NewProfileButton = new System.Windows.Forms.Button();
            RenameProfileButton = new System.Windows.Forms.Button();
            DeleteProfileButton = new System.Windows.Forms.Button();
            label1 = new System.Windows.Forms.Label();
            travelerNameTextBox = new System.Windows.Forms.TextBox();
            label4 = new System.Windows.Forms.Label();
            wandererNameTextBox = new System.Windows.Forms.TextBox();
            label6 = new System.Windows.Forms.Label();
            textBox1 = new System.Windows.Forms.TextBox();
            label7 = new System.Windows.Forms.Label();
            textBox2 = new System.Windows.Forms.TextBox();
            OutputGroupBox = new FlatGroupBox();
            FastScannerDelay_Label = new System.Windows.Forms.Label();
            MidScannerDelay_Label = new System.Windows.Forms.Label();
            SlowScannerDelay_Label = new System.Windows.Forms.Label();
            FileLocation_Label = new System.Windows.Forms.Label();
            ThemeLabel = new System.Windows.Forms.Label();
            ThemeComboBox = new System.Windows.Forms.ComboBox();
            ThemeRestartLabel = new System.Windows.Forms.Label();
            SwapConfirmCancelCheckBox = new System.Windows.Forms.CheckBox();
            FileSelectButton = new System.Windows.Forms.Button();
            OutputPath_TextBox = new System.Windows.Forms.TextBox();
            LogScreenshotsCheckBox = new System.Windows.Forms.CheckBox();
            ScannerDelay_Label = new System.Windows.Forms.Label();
            ScannerDelay_TrackBar = new System.Windows.Forms.TrackBar();
            OcrConfidenceThreshold_Label = new System.Windows.Forms.Label();
            OcrConfidenceThreshold_NumericUpDown = new System.Windows.Forms.NumericUpDown();
            CloseButton = new System.Windows.Forms.Button();
            AppearanceGroupBox = new FlatGroupBox();
            screenshotsToolTip = new System.Windows.Forms.ToolTip(components);
            CharacterNamesGroupBox.SuspendLayout();
            AppearanceGroupBox.SuspendLayout();
            OutputGroupBox.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)ScannerDelay_TrackBar).BeginInit();
            ((System.ComponentModel.ISupportInitialize)OcrConfidenceThreshold_NumericUpDown).BeginInit();
            SuspendLayout();
            //
            // CharacterNamesGroupBox
            //
            CharacterNamesGroupBox.Controls.Add(ProfileLabel);
            CharacterNamesGroupBox.Controls.Add(ProfileComboBox);
            CharacterNamesGroupBox.Controls.Add(NewProfileButton);
            CharacterNamesGroupBox.Controls.Add(RenameProfileButton);
            CharacterNamesGroupBox.Controls.Add(DeleteProfileButton);
            CharacterNamesGroupBox.Controls.Add(label1);
            CharacterNamesGroupBox.Controls.Add(travelerNameTextBox);
            CharacterNamesGroupBox.Controls.Add(label4);
            CharacterNamesGroupBox.Controls.Add(wandererNameTextBox);
            CharacterNamesGroupBox.Controls.Add(label6);
            CharacterNamesGroupBox.Controls.Add(textBox1);
            CharacterNamesGroupBox.Controls.Add(label7);
            CharacterNamesGroupBox.Controls.Add(textBox2);
            CharacterNamesGroupBox.Location = new System.Drawing.Point(12, 12);
            CharacterNamesGroupBox.Name = "CharacterNamesGroupBox";
            CharacterNamesGroupBox.Size = new System.Drawing.Size(268, 306);
            CharacterNamesGroupBox.TabIndex = 0;
            CharacterNamesGroupBox.TabStop = false;
            CharacterNamesGroupBox.Text = "Character Names";
            //
            // label1
            //
            ProfileLabel.AutoSize = true;
            ProfileLabel.Location = new System.Drawing.Point(6, 20);
            ProfileLabel.Name = "ProfileLabel";
            ProfileLabel.Text = "Profile:";
            ProfileComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            ProfileComboBox.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            ProfileComboBox.Location = new System.Drawing.Point(6, 38);
            ProfileComboBox.Name = "ProfileComboBox";
            ProfileComboBox.Size = new System.Drawing.Size(250, 23);
            ProfileComboBox.TabIndex = 0;
            ProfileComboBox.SelectionChangeCommitted += ProfileComboBox_SelectionChangeCommitted;
            NewProfileButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            NewProfileButton.Location = new System.Drawing.Point(6, 68);
            NewProfileButton.Name = "NewProfileButton";
            NewProfileButton.Size = new System.Drawing.Size(80, 25);
            NewProfileButton.TabIndex = 1;
            NewProfileButton.Text = "New";
            NewProfileButton.UseVisualStyleBackColor = true;
            NewProfileButton.Click += NewProfileButton_Click;
            RenameProfileButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            RenameProfileButton.Location = new System.Drawing.Point(91, 68);
            RenameProfileButton.Name = "RenameProfileButton";
            RenameProfileButton.Size = new System.Drawing.Size(80, 25);
            RenameProfileButton.TabIndex = 2;
            RenameProfileButton.Text = "Rename";
            RenameProfileButton.UseVisualStyleBackColor = true;
            RenameProfileButton.Click += RenameProfileButton_Click;
            DeleteProfileButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            DeleteProfileButton.Location = new System.Drawing.Point(176, 68);
            DeleteProfileButton.Name = "DeleteProfileButton";
            DeleteProfileButton.Size = new System.Drawing.Size(80, 25);
            DeleteProfileButton.TabIndex = 3;
            DeleteProfileButton.Text = "Delete";
            DeleteProfileButton.UseVisualStyleBackColor = true;
            DeleteProfileButton.Click += DeleteProfileButton_Click;
            label1.AutoSize = true;
            label1.Location = new System.Drawing.Point(6, 106);
            label1.Name = "label1";
            label1.Size = new System.Drawing.Size(94, 15);
            label1.TabIndex = 0;
            label1.Text = "Traveler's Name:";
            //
            // travelerNameTextBox
            //
            travelerNameTextBox.DataBindings.Add(new System.Windows.Forms.Binding("Text", global::InventoryKamera.Properties.Settings.Default, "TravelerName", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            travelerNameTextBox.Location = new System.Drawing.Point(6, 124);
            travelerNameTextBox.Name = "travelerNameTextBox";
            travelerNameTextBox.Size = new System.Drawing.Size(250, 23);
            travelerNameTextBox.TabIndex = 1;
            travelerNameTextBox.TextChanged += ValidateCustomName;
            travelerNameTextBox.MouseHover += DisplayCustomNameTooltip;
            //
            // label4
            //
            label4.AutoSize = true;
            label4.Location = new System.Drawing.Point(6, 154);
            label4.Name = "label4";
            label4.Size = new System.Drawing.Size(104, 15);
            label4.TabIndex = 2;
            label4.Text = "Wanderer's Name:";
            //
            // wandererNameTextBox
            //
            wandererNameTextBox.DataBindings.Add(new System.Windows.Forms.Binding("Text", global::InventoryKamera.Properties.Settings.Default, "WandererName", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            wandererNameTextBox.Location = new System.Drawing.Point(6, 172);
            wandererNameTextBox.Name = "wandererNameTextBox";
            wandererNameTextBox.Size = new System.Drawing.Size(250, 23);
            wandererNameTextBox.TabIndex = 3;
            wandererNameTextBox.TextChanged += ValidateCustomName;
            wandererNameTextBox.MouseHover += DisplayCustomNameTooltip;
            //
            // label6
            //
            label6.AutoSize = true;
            label6.Location = new System.Drawing.Point(6, 202);
            label6.Name = "label6";
            label6.Size = new System.Drawing.Size(122, 15);
            label6.TabIndex = 4;
            label6.Text = "Female Manekin's Name:";
            //
            // textBox1
            //
            textBox1.DataBindings.Add(new System.Windows.Forms.Binding("Text", global::InventoryKamera.Properties.Settings.Default, "Manequin1Name", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            textBox1.Location = new System.Drawing.Point(6, 220);
            textBox1.Name = "textBox1";
            textBox1.Size = new System.Drawing.Size(250, 23);
            textBox1.TabIndex = 5;
            textBox1.TextChanged += ValidateCustomName;
            textBox1.MouseHover += DisplayCustomNameTooltip;
            //
            // label7
            //
            label7.AutoSize = true;
            label7.Location = new System.Drawing.Point(6, 250);
            label7.Name = "label7";
            label7.Size = new System.Drawing.Size(129, 15);
            label7.TabIndex = 6;
            label7.Text = "Male Manekin's Name:";
            //
            // textBox2
            //
            textBox2.DataBindings.Add(new System.Windows.Forms.Binding("Text", global::InventoryKamera.Properties.Settings.Default, "Manequin2Name", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            textBox2.Location = new System.Drawing.Point(6, 268);
            textBox2.Name = "textBox2";
            textBox2.Size = new System.Drawing.Size(250, 23);
            textBox2.TabIndex = 7;
            textBox2.TextChanged += ValidateCustomName;
            textBox2.MouseHover += DisplayCustomNameTooltip;
            //
            // OutputGroupBox
            //
            OutputGroupBox.Controls.Add(FastScannerDelay_Label);
            OutputGroupBox.Controls.Add(MidScannerDelay_Label);
            OutputGroupBox.Controls.Add(SlowScannerDelay_Label);
            OutputGroupBox.Controls.Add(FileLocation_Label);
            OutputGroupBox.Controls.Add(FileSelectButton);
            OutputGroupBox.Controls.Add(OutputPath_TextBox);
            OutputGroupBox.Controls.Add(LogScreenshotsCheckBox);
            OutputGroupBox.Controls.Add(ScannerDelay_Label);
            OutputGroupBox.Controls.Add(ScannerDelay_TrackBar);
            OutputGroupBox.Controls.Add(OcrConfidenceThreshold_Label);
            OutputGroupBox.Controls.Add(OcrConfidenceThreshold_NumericUpDown);
            OutputGroupBox.Location = new System.Drawing.Point(292, 12);
            OutputGroupBox.Name = "OutputGroupBox";
            OutputGroupBox.Size = new System.Drawing.Size(277, 215);
            OutputGroupBox.TabIndex = 1;
            OutputGroupBox.TabStop = false;
            OutputGroupBox.Text = "Scanning and Export";
            //
            // FastScannerDelay_Label
            //
            FastScannerDelay_Label.AutoSize = true;
            FastScannerDelay_Label.Font = new System.Drawing.Font("Segoe UI", 7.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
            FastScannerDelay_Label.Location = new System.Drawing.Point(8, 159);
            FastScannerDelay_Label.Name = "FastScannerDelay_Label";
            FastScannerDelay_Label.Size = new System.Drawing.Size(20, 9);
            FastScannerDelay_Label.TabIndex = 0;
            FastScannerDelay_Label.Text = "Fastest";
            //
            // MidScannerDelay_Label
            //
            MidScannerDelay_Label.AutoSize = true;
            MidScannerDelay_Label.Font = new System.Drawing.Font("Segoe UI", 6F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
            MidScannerDelay_Label.Location = new System.Drawing.Point(100, 160);
            MidScannerDelay_Label.Name = "MidScannerDelay_Label";
            MidScannerDelay_Label.Size = new System.Drawing.Size(29, 9);
            MidScannerDelay_Label.TabIndex = 1;
            MidScannerDelay_Label.Text = "";
            //
            // SlowScannerDelay_Label
            //
            SlowScannerDelay_Label.AutoSize = true;
            SlowScannerDelay_Label.Font = new System.Drawing.Font("Segoe UI", 7.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
            SlowScannerDelay_Label.Location = new System.Drawing.Point(222, 159);
            SlowScannerDelay_Label.Name = "SlowScannerDelay_Label";
            SlowScannerDelay_Label.Size = new System.Drawing.Size(22, 9);
            SlowScannerDelay_Label.TabIndex = 2;
            SlowScannerDelay_Label.Text = "Slowest";
            //
            // FileLocation_Label
            //
            FileLocation_Label.AutoSize = true;
            FileLocation_Label.Font = new System.Drawing.Font("Segoe UI", 7.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
            FileLocation_Label.Location = new System.Drawing.Point(6, 20);
            FileLocation_Label.Name = "FileLocation_Label";
            FileLocation_Label.Size = new System.Drawing.Size(69, 13);
            FileLocation_Label.TabIndex = 3;
            FileLocation_Label.Text = "Export Folder:";
            //
            // FileSelectButton
            //
            FileSelectButton.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(222, 216, 205);
            FileSelectButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            FileSelectButton.Font = new System.Drawing.Font("Segoe UI", 6.2F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
            FileSelectButton.Location = new System.Drawing.Point(6, 38);
            FileSelectButton.Name = "FileSelectButton";
            FileSelectButton.Size = new System.Drawing.Size(45, 20);
            FileSelectButton.TabIndex = 4;
            FileSelectButton.Text = "Select";
            FileSelectButton.UseVisualStyleBackColor = true;
            FileSelectButton.Click += FileSelectButton_Click;
            //
            // OutputPath_TextBox
            //
            OutputPath_TextBox.BackColor = System.Drawing.Color.White;
            OutputPath_TextBox.DataBindings.Add(new System.Windows.Forms.Binding("Text", global::InventoryKamera.Properties.Settings.Default, "OutputPath", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            OutputPath_TextBox.Font = new System.Drawing.Font("Segoe UI", 7F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 0);
            OutputPath_TextBox.Location = new System.Drawing.Point(55, 38);
            OutputPath_TextBox.Name = "OutputPath_TextBox";
            OutputPath_TextBox.Size = new System.Drawing.Size(215, 20);
            OutputPath_TextBox.TabIndex = 5;
            //
            // LogScreenshotsCheckBox
            //
            LogScreenshotsCheckBox.AutoSize = true;
            LogScreenshotsCheckBox.DataBindings.Add(new System.Windows.Forms.Binding("Checked", global::InventoryKamera.Properties.Settings.Default, "LogScreenshots", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            LogScreenshotsCheckBox.Location = new System.Drawing.Point(6, 68);
            LogScreenshotsCheckBox.Name = "LogScreenshotsCheckBox";
            LogScreenshotsCheckBox.Size = new System.Drawing.Size(129, 19);
            LogScreenshotsCheckBox.TabIndex = 6;
            LogScreenshotsCheckBox.Text = "Log All Screenshots";
            screenshotsToolTip.SetToolTip(LogScreenshotsCheckBox, "Debug tool. If enabled, all screenshots will be logged to local files. \r\nAll screenshots will be cleared when a new scan is started.\r\n");
            LogScreenshotsCheckBox.UseVisualStyleBackColor = true;
            //
            // ScannerDelay_Label
            //
            ScannerDelay_Label.AutoSize = true;
            ScannerDelay_Label.Location = new System.Drawing.Point(6, 96);
            ScannerDelay_Label.Name = "ScannerDelay_Label";
            ScannerDelay_Label.Size = new System.Drawing.Size(81, 15);
            ScannerDelay_Label.TabIndex = 7;
            ScannerDelay_Label.Text = "Scanner Delay";
            //
            // ScannerDelay_TrackBar
            //
            ScannerDelay_TrackBar.DataBindings.Add(new System.Windows.Forms.Binding("Value", global::InventoryKamera.Properties.Settings.Default, "ScanSpeed", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged, null, "N0"));
            ScannerDelay_TrackBar.Location = new System.Drawing.Point(6, 114);
            ScannerDelay_TrackBar.Maximum = 5;
            ScannerDelay_TrackBar.Name = "ScannerDelay_TrackBar";
            ScannerDelay_TrackBar.Size = new System.Drawing.Size(260, 45);
            ScannerDelay_TrackBar.TabIndex = 8;
            //
            // OcrConfidenceThreshold_Label
            //
            OcrConfidenceThreshold_Label.AutoSize = true;
            OcrConfidenceThreshold_Label.Location = new System.Drawing.Point(6, 186);
            OcrConfidenceThreshold_Label.Name = "OcrConfidenceThreshold_Label";
            OcrConfidenceThreshold_Label.Size = new System.Drawing.Size(170, 15);
            OcrConfidenceThreshold_Label.TabIndex = 9;
            OcrConfidenceThreshold_Label.Text = "OCR Correction Threshold (%)";
            screenshotsToolTip.SetToolTip(OcrConfidenceThreshold_Label, "When a scanned value's recognition confidence falls below this percentage, you'll be asked to confirm or correct it inline instead of it being used automatically.");
            //
            // OcrConfidenceThreshold_NumericUpDown
            //
            OcrConfidenceThreshold_NumericUpDown.DataBindings.Add(new System.Windows.Forms.Binding("Value", global::InventoryKamera.Properties.Settings.Default, "OcrConfidenceThreshold", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            OcrConfidenceThreshold_NumericUpDown.Location = new System.Drawing.Point(200, 183);
            OcrConfidenceThreshold_NumericUpDown.Maximum = new decimal(new int[] { 100, 0, 0, 0 });
            OcrConfidenceThreshold_NumericUpDown.Name = "OcrConfidenceThreshold_NumericUpDown";
            OcrConfidenceThreshold_NumericUpDown.Size = new System.Drawing.Size(60, 23);
            OcrConfidenceThreshold_NumericUpDown.TabIndex = 10;
            screenshotsToolTip.SetToolTip(OcrConfidenceThreshold_NumericUpDown, "When a scanned value's recognition confidence falls below this percentage, you'll be asked to confirm or correct it inline instead of it being used automatically.");
            //
            // CloseButton
            //
            CloseButton.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(222, 216, 205);
            CloseButton.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            CloseButton.Location = new System.Drawing.Point(494, 330);
            CloseButton.Name = "CloseButton";
            CloseButton.Size = new System.Drawing.Size(75, 25);
            CloseButton.TabIndex = 2;
            CloseButton.Text = "Close";
            CloseButton.UseVisualStyleBackColor = true;
            CloseButton.Click += CloseButton_Click;
            //
            // AppearanceGroupBox
            //
            AppearanceGroupBox.Controls.Add(ThemeLabel);
            AppearanceGroupBox.Controls.Add(ThemeComboBox);
            AppearanceGroupBox.Controls.Add(ThemeRestartLabel);
            AppearanceGroupBox.Controls.Add(SwapConfirmCancelCheckBox);
            AppearanceGroupBox.Location = new System.Drawing.Point(292, 233);
            AppearanceGroupBox.Name = "AppearanceGroupBox";
            AppearanceGroupBox.Size = new System.Drawing.Size(277, 85);
            AppearanceGroupBox.TabIndex = 3;
            AppearanceGroupBox.TabStop = false;
            AppearanceGroupBox.Text = "Theme and Controller";
            //
            // SettingsForm
            //
            AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            BackColor = System.Drawing.Color.FromArgb(245, 244, 237);
            Font = new System.Drawing.Font("Segoe UI", 9F);
            ClientSize = new System.Drawing.Size(581, 366);
            ThemeLabel.AutoSize = true;
            ThemeLabel.Location = new System.Drawing.Point(6, 25);
            ThemeLabel.Name = "ThemeLabel";
            ThemeLabel.Size = new System.Drawing.Size(46, 15);
            ThemeLabel.TabIndex = 4;
            ThemeLabel.Text = "Theme:";
            ThemeComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            ThemeComboBox.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            ThemeComboBox.Location = new System.Drawing.Point(56, 22);
            ThemeComboBox.Name = "ThemeComboBox";
            ThemeComboBox.Size = new System.Drawing.Size(118, 23);
            ThemeComboBox.TabIndex = 5;
            ThemeComboBox.SelectionChangeCommitted += ThemeComboBox_SelectionChangeCommitted;
            ThemeRestartLabel.AutoSize = true;
            ThemeRestartLabel.Location = new System.Drawing.Point(178, 25);
            ThemeRestartLabel.Name = "ThemeRestartLabel";
            ThemeRestartLabel.Size = new System.Drawing.Size(92, 15);
            ThemeRestartLabel.TabIndex = 6;
            ThemeRestartLabel.Text = "Restart to apply";
            SwapConfirmCancelCheckBox.AutoSize = true;
            SwapConfirmCancelCheckBox.DataBindings.Add(new System.Windows.Forms.Binding("Checked", global::InventoryKamera.Properties.Settings.Default, "SwapConfirmCancel", true, System.Windows.Forms.DataSourceUpdateMode.OnPropertyChanged));
            SwapConfirmCancelCheckBox.Location = new System.Drawing.Point(6, 55);
            SwapConfirmCancelCheckBox.Name = "SwapConfirmCancelCheckBox";
            SwapConfirmCancelCheckBox.Size = new System.Drawing.Size(180, 19);
            SwapConfirmCancelCheckBox.TabIndex = 7;
            SwapConfirmCancelCheckBox.Text = "Swap A and B (controller)";
            screenshotsToolTip.SetToolTip(SwapConfirmCancelCheckBox, "Turn this on if Genshin's Controls settings use A to confirm and B to cancel.\r\nLeave it off for Genshin's default: B to confirm and A to cancel.");
            SwapConfirmCancelCheckBox.UseVisualStyleBackColor = true;
            Controls.Add(AppearanceGroupBox);
            Controls.Add(CloseButton);
            Controls.Add(OutputGroupBox);
            Controls.Add(CharacterNamesGroupBox);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "SettingsForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Settings";
            CharacterNamesGroupBox.ResumeLayout(false);
            CharacterNamesGroupBox.PerformLayout();
            AppearanceGroupBox.ResumeLayout(false);
            AppearanceGroupBox.PerformLayout();
            OutputGroupBox.ResumeLayout(false);
            OutputGroupBox.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)ScannerDelay_TrackBar).EndInit();
            ((System.ComponentModel.ISupportInitialize)OcrConfidenceThreshold_NumericUpDown).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private FlatGroupBox AppearanceGroupBox;
        private FlatGroupBox CharacterNamesGroupBox;
        private System.Windows.Forms.Label ProfileLabel;
        private System.Windows.Forms.ComboBox ProfileComboBox;
        private System.Windows.Forms.Button NewProfileButton;
        private System.Windows.Forms.Button RenameProfileButton;
        private System.Windows.Forms.Button DeleteProfileButton;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.TextBox travelerNameTextBox;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.TextBox wandererNameTextBox;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.TextBox textBox1;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.TextBox textBox2;
        private FlatGroupBox OutputGroupBox;
        private System.Windows.Forms.Label FastScannerDelay_Label;
        private System.Windows.Forms.Label MidScannerDelay_Label;
        private System.Windows.Forms.Label SlowScannerDelay_Label;
        private System.Windows.Forms.Label FileLocation_Label;
        private System.Windows.Forms.Label ThemeLabel;
        private System.Windows.Forms.ComboBox ThemeComboBox;
        private System.Windows.Forms.Label ThemeRestartLabel;
        private System.Windows.Forms.CheckBox SwapConfirmCancelCheckBox;
        private System.Windows.Forms.Button FileSelectButton;
        private System.Windows.Forms.TextBox OutputPath_TextBox;
        private System.Windows.Forms.CheckBox LogScreenshotsCheckBox;
        private System.Windows.Forms.Label ScannerDelay_Label;
        private System.Windows.Forms.TrackBar ScannerDelay_TrackBar;
        private System.Windows.Forms.Label OcrConfidenceThreshold_Label;
        private System.Windows.Forms.NumericUpDown OcrConfidenceThreshold_NumericUpDown;
        private System.Windows.Forms.Button CloseButton;
        private System.Windows.Forms.ToolTip screenshotsToolTip;
    }
}
