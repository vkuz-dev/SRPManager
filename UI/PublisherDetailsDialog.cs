using System;
using System.Drawing;
using System.Windows.Forms;
using AWLM.Core;
using AWLM.Utilities;

namespace AWLM.UI
{
    /// <summary>
    /// Shows an event's FQBN split into publisher rule fields.
    /// </summary>
    internal static class PublisherDetailsDialog
    {
        private const int MinFieldWidth = 300;
        private const int MaxFieldWidth = 800;

        public static void Show(IWin32Window owner, FqbnInfo info)
        {
            using (Form form = new Form
            {
                Text = "Publisher Details",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent,
                Icon = IconLoader.GetIcon("SRPManager.ico")
            })
            {
                TableLayoutPanel table = new TableLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    ColumnCount = 2,
                    Padding = new Padding(9)
                };

                AddField(table, "Publisher:", info.Publisher);
                AddField(table, "Product name:", info.ProductName);
                AddField(table, "File name:", info.FileName);
                AddField(table, "File version:", info.FileVersion);

                Button closeButton = new Button
                {
                    Text = "Close",
                    DialogResult = DialogResult.Cancel,
                    Anchor = AnchorStyles.Top | AnchorStyles.Right
                };
                table.Controls.Add(closeButton, 1, 4);

                form.Controls.Add(table);
                form.CancelButton = closeButton;
                // Otherwise the first field opens selected and scrolled to its end.
                form.ActiveControl = closeButton;
                form.ShowDialog(owner);
            }
        }

        private static void AddField(TableLayoutPanel table, string caption, string value)
        {
            int row = table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            // Capped so a very long publisher scrolls inside its field instead of outgrowing the screen.
            int textWidth = TextRenderer.MeasureText(value, Control.DefaultFont).Width + 10;
            int fieldWidth = Math.Max(MinFieldWidth, Math.Min(MaxFieldWidth, textWidth));
            TextBox field = new TextBox
            {
                Text = value,
                ReadOnly = true,
                MinimumSize = new Size(fieldWidth, 0),
                MaximumSize = new Size(MaxFieldWidth, 0),
                AccessibleName = caption.TrimEnd(':'),
                Anchor = AnchorStyles.Left | AnchorStyles.Right
            };
            field.KeyDown += SelectAllOnCtrlA;
            table.Controls.Add(field, 1, row);
        }

        // WinForms does not handle Ctrl+A in single-line text boxes here.
        private static void SelectAllOnCtrlA(object sender, KeyEventArgs e)
        {
            if (e.KeyData != (Keys.Control | Keys.A)) return;

            ((TextBox)sender).SelectAll();
            e.SuppressKeyPress = true;
        }
    }
}
