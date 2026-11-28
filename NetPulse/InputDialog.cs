namespace NetPulse
{
    // A small dark prompt for one line of text, such as a preset's name.
    internal static class InputDialog
    {
        public static string? Ask(IWin32Window owner, string title, string prompt, string initial = "")
        {
            using var form = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoScaleDimensions = new SizeF(96F, 96F),
                AutoScaleMode = AutoScaleMode.Dpi,
                ClientSize = new Size(360, 120),
                BackColor = Theme.Background,
                ForeColor = Theme.Text,
                Font = Theme.Body
            };
            var label = new Label { Text = prompt, AutoSize = true, Location = new Point(14, 14) };
            var textBox = new TextBox { Text = initial, Location = new Point(14, 38), Width = 332 };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(190, 78), Size = new Size(75, 28) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(271, 78), Size = new Size(75, 28) };
            form.Controls.AddRange(new Control[] { label, textBox, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            Theme.Apply(form);
            Theme.StyleAccentButton(ok, Theme.Accent);
            form.HandleCreated += (_, _) => Theme.UseDarkTitleBar(form.Handle);

            return form.ShowDialog(owner) == DialogResult.OK && textBox.Text.Trim() is { Length: > 0 } text ? text : null;
        }
    }
}
