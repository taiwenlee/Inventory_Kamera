using System;
using System.Drawing;
using System.Windows.Forms;

namespace InventoryKamera.ui
{
    internal sealed class ProfileNameForm : Form
    {
        private readonly TextBox nameTextBox;

        internal string ProfileName => nameTextBox.Text.Trim();

        internal ProfileNameForm(string title, string name, Func<string, string> findProblem)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = title;
            Font = new Font("Segoe UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(300, 118);

            var prompt = new Label { Text = "Profile name:", AutoSize = true, Location = new Point(12, 12) };
            nameTextBox = new TextBox { Text = name, MaxLength = NameProfiles.MaxNameLength, Location = new Point(12, 32), Size = new Size(276, 23) };
            var problem = new Label { AutoSize = true, Location = new Point(12, 60) };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, Location = new Point(132, 82), Size = new Size(75, 25) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat, Location = new Point(213, 82), Size = new Size(75, 25) };

            void Check()
            {
                string found = findProblem(nameTextBox.Text);
                ok.Enabled = found == null;
                problem.Text = nameTextBox.TextLength == 0 ? "" : found;
            }
            nameTextBox.TextChanged += (_, _) => Check();
            Check();

            Controls.AddRange(new Control[] { prompt, nameTextBox, problem, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
            ResumeLayout(false);
            PerformLayout();
            UiTheme.ApplyTheme(this);
        }
    }
}
