using System;
using System.Drawing;
using System.Windows.Forms;

namespace InventoryKamera.ui
{
    public partial class SettingsForm : Form
    {
        public SettingsForm()
        {
            InitializeComponent();

            UiTheme.RoundCorners(FileSelectButton, 4);
            UiTheme.RoundCorners(CloseButton, 6);

            ShowScanSpeed();
            ScannerDelay_TrackBar.ValueChanged += (_, _) => ShowScanSpeed();

            ThemeComboBox.Items.AddRange(UiTheme.ThemeNames);
            ThemeComboBox.SelectedIndex = Math.Clamp(Properties.Settings.Default.ColorTheme, 0, UiTheme.ThemeNames.Length - 1);
            ShowThemeRestart();

            foreach (var button in new[] { NewProfileButton, RenameProfileButton, DeleteProfileButton })
                UiTheme.RoundCorners(button, 4);
            ShowProfiles();

            UiTheme.ApplyTheme(this);
            FormClosed += (_, _) => NameProfiles.Load().Save();
        }

        private void ShowThemeRestart() => ThemeRestartLabel.Visible = ThemeComboBox.SelectedIndex != UiTheme.AppliedTheme;

        private void ThemeComboBox_SelectionChangeCommitted(object sender, EventArgs e)
        {
            Properties.Settings.Default.ColorTheme = ThemeComboBox.SelectedIndex;
            Properties.Settings.Default.Save();
            ShowThemeRestart();
        }

        private void ShowScanSpeed() => ScannerDelay_Label.Text = $"Scanner Delay: {ScanTiming.SpeedNames[ScannerDelay_TrackBar.Value]}";

        private void ValidateCustomName(object sender, EventArgs e)
        {
            var textbox = (TextBox)sender;
            string name = (textbox.Text ?? "").ConvertToGood().ToLower();
            bool taken = name != "" && name != OwnCharacterKey(textbox)
                && GenshinProcesor.Characters?.ContainsKey(name) == true;
            textbox.BackColor = taken ? Color.Yellow : UiTheme.CurrentSurfaceColor;
            textbox.ForeColor = taken ? Color.Black : UiTheme.CurrentTextColor;
        }

        private string OwnCharacterKey(TextBox textbox)
        {
            if (textbox == travelerNameTextBox) return "traveler";
            if (textbox == wandererNameTextBox) return "wanderer";
            return textbox == textBox1 ? "manequin1" : "manequin2";
        }

        private void ShowProfiles()
        {
            NameProfiles profiles = NameProfiles.Load();
            ProfileComboBox.Items.Clear();
            foreach (string name in profiles.Names) ProfileComboBox.Items.Add(name);
            ProfileComboBox.SelectedItem = profiles.CurrentName;
            DeleteProfileButton.Enabled = profiles.Names.Count > 1;
        }

        private void ChangeProfiles(Action<NameProfiles> change)
        {
            NameProfiles profiles = NameProfiles.Load();
            change(profiles);
            profiles.Save();
            ShowProfiles();
        }

        private void ProfileComboBox_SelectionChangeCommitted(object sender, EventArgs e) =>
            ChangeProfiles(profiles => profiles.Select((string)ProfileComboBox.SelectedItem));

        private void NewProfileButton_Click(object sender, EventArgs e)
        {
            using (var form = new ProfileNameForm("New Profile", "", name => NameProfiles.Load().FindNameProblem(name, renaming: false)))
                if (form.ShowDialog(this) == DialogResult.OK) ChangeProfiles(profiles => profiles.Add(form.ProfileName));
        }

        private void RenameProfileButton_Click(object sender, EventArgs e)
        {
            using (var form = new ProfileNameForm("Rename Profile", NameProfiles.Load().CurrentName, name => NameProfiles.Load().FindNameProblem(name, renaming: true)))
                if (form.ShowDialog(this) == DialogResult.OK) ChangeProfiles(profiles => profiles.RenameCurrent(form.ProfileName));
        }

        private void DeleteProfileButton_Click(object sender, EventArgs e)
        {
            string question = $"Delete the profile \"{NameProfiles.Load().CurrentName}\" and its character names?";
            if (MessageBox.Show(this, question, "Delete Profile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                ChangeProfiles(profiles => profiles.DeleteCurrent());
        }

        private void DisplayCustomNameTooltip(object sender, EventArgs e)
        {
            var textbox = sender as TextBox;

            if (textbox.BackColor == Color.Yellow)
            {
                var tooltip = new ToolTip();
                tooltip.Show($"{textbox.Text} already exists as a character's name.\n" +
                    $"This may affect equipping items to characters and is not fully supported yet.", textbox);
            }
        }

        private void FileSelectButton_Click(object sender, EventArgs e)
        {
            using var d = new FolderBrowserDialog
            {
                InitialDirectory = System.IO.Directory.Exists(OutputPath_TextBox.Text) ? OutputPath_TextBox.Text : System.IO.Directory.GetCurrentDirectory(),
            };

            if (d.ShowDialog(this) == DialogResult.OK)
            {
                OutputPath_TextBox.Text = d.SelectedPath;
            }
        }

        private void CloseButton_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}
