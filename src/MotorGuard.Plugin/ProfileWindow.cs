using System;
using System.Drawing;
using System.Windows.Forms;
using MotorGuard.Core;

namespace MotorGuard.Plugin
{
    /// <summary>
    /// Edits the active copter profile or makes a new one. A normal window with the standard Windows look: it takes the
    /// keyboard while it is open, but it is never modal, so Mission Planner stays usable. Closing disposes it.
    /// </summary>
    internal sealed class ProfileWindow : Form
    {
        /// <summary>A button that runs one guarded action. Overriding OnClick needs no event subscription.</summary>
        private sealed class ActionButton : Button
        {
            private readonly FaultGuard _guard;
            private readonly Action _action;

            public ActionButton(string text, FaultGuard guard, Action action)
            {
                Text = text; _guard = guard; _action = action;
                AutoSize = true;
                UseMnemonic = false;
            }

            protected override void OnClick(EventArgs e)
            {
                try { base.OnClick(e); _action(); }
                catch (Exception ex) { _guard.Report(Sites.Menu, "copter window", ex); }
            }
        }

        internal readonly TextBox NameBox = new TextBox { MaxLength = CopterProfile.MaxName, Width = 170 };
        internal readonly ComboBox MotorsBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        internal readonly TextBox OverloadBox = NumberBox(), ThrustLossBox = NumberBox(), OverheatBox = NumberBox();
        internal readonly Button SaveButton, CloseButton, DeleteButton;
        private readonly Label _message = new Label { AutoSize = true, ForeColor = Color.Firebrick, Margin = new Padding(3, 6, 3, 6) };
        private readonly MotorWindow _owner;
        private bool _isNew, _deleteAsked;

        public ProfileWindow(MotorWindow owner, Config cfg, bool isNew, FaultGuard guard)
        {
            _owner = owner;
            _isNew = isNew;
            Text = isNew ? "New copter" : "Copter";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowIcon = ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;   // never lost behind Mission Planner or the pinned motor window
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(8);

            MotorsBox.Items.AddRange(Frames.Names);
            var now = cfg.Active;
            NameBox.Text = isNew ? "" : now.Name;
            MotorsBox.SelectedIndex = (int)now.Frame;
            OverloadBox.Text = CopterProfile.Text(now.OverloadA);
            ThrustLossBox.Text = CopterProfile.Text(now.ThrustLossA);
            OverheatBox.Text = CopterProfile.Text(now.OverheatC);

            // the limits carry the names of the notifications they switch on
            var table = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(8, 8) };
            Row(table, "Name", NameBox, null);
            Row(table, "Motors", MotorsBox, null);
            Row(table, MotorEngine.MessageText(MessageKind.Overload), OverloadBox, "A");
            Row(table, MotorEngine.MessageText(MessageKind.ThrustLoss), ThrustLossBox, "A");
            Row(table, MotorEngine.MessageText(MessageKind.Overheat), OverheatBox, "°C");
            _message.MinimumSize = new Size(0, 2 * Font.Height);
            _message.MaximumSize = new Size(20 * Font.Height, 0);
            Span(table, _message);

            SaveButton = new ActionButton("Save", guard, Save);
            CloseButton = new ActionButton("Cancel", guard, Close);
            DeleteButton = new ActionButton("Delete", guard, Delete) { Visible = !isNew && cfg.Profiles().Length > 1 };
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            buttons.Controls.AddRange(new Control[] { SaveButton, CloseButton, DeleteButton });
            Span(table, buttons);
            Controls.Add(table);
            AcceptButton = SaveButton;     // Enter
            CancelButton = CloseButton;    // Esc
        }

        internal string MessageForTest { get { return _message.Text; } }

        private static TextBox NumberBox() { return new TextBox { MaxLength = 10, Width = 70, TextAlign = HorizontalAlignment.Right }; }

        private static void Row(TableLayoutPanel t, string label, Control box, string unit)
        {
            int row = t.RowCount++;
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            t.Controls.Add(box, 1, row);
            if (unit == null) t.SetColumnSpan(box, 2);
            else t.Controls.Add(new Label { Text = unit, AutoSize = true, Anchor = AnchorStyles.Left }, 2, row);
        }

        private static void Span(TableLayoutPanel t, Control c)
        {
            t.Controls.Add(c, 0, t.RowCount++);
            t.SetColumnSpan(c, 3);
        }

        private void Save()
        {
            _deleteAsked = false;
            string message = CopterProfile.Check(NameBox.Text, (FrameKind)MotorsBox.SelectedIndex, OverloadBox.Text, ThrustLossBox.Text, OverheatBox.Text, out CopterProfile p);
            if (p != null && _owner.SaveProfile(p, _isNew, out message)) _isNew = false;   // in use now, even if the file could not be written
            _message.Text = message ?? "";
            if (message == null) Close();
        }

        private void Delete()
        {
            if (!_deleteAsked)
            {
                _deleteAsked = true;
                _message.Text = "Press Delete again to delete this copter.";
                return;
            }
            _owner.DeleteProfile();   // closes this window too
        }
    }
}
