using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Eto.Forms;
using Eto.Drawing;

namespace PartsTable
{
    public class AttributesDialog : Dialog<Dictionary<string, Tuple<bool, int>>>
    {
        private List<Tuple<CheckBox, DropDown>> _controls;
        public AttributesDialog(string title, string message, Dictionary<string, Tuple<bool, string, string[], int>> attributes)
        {
            Title = title;
            Resizable = false;
            Padding = new Padding(10);
            Result = new Dictionary<string, Tuple<bool, int>>();
            //ClientSize = new Size(400, 150);

            // Create controls
            var okButton = new Button { Text = "OK" };
            var cancelButton = new Button { Text = "Cancel" };
            _controls = new List<Tuple<CheckBox, DropDown>>();

            // Create the TableLayout instance
            var layout = new TableLayout
            {
                Spacing = new Size(5, 5), // Spacing between cells
                Padding = new Padding(10) // Padding around the layout
            };

            foreach(var key in attributes.Keys)
            {
                var attribute = attributes[key];

                var checkbox = new CheckBox { Checked = attribute.Item1, Text = key };
                if (attribute.Item2 != null && attribute.Item2 != "")
                {
                    checkbox.ToolTip = attribute.Item2;
                }
                
                if (attribute.Item3.Length != 0)
                {
                    var dropdown = new DropDown();
                    dropdown.DataStore = attribute.Item3;
                    dropdown.SelectedIndex = attribute.Item4;
                    layout.Rows.Add(new TableRow(
                        new TableCell(checkbox, false),
                        new TableCell(dropdown, false)
                        ));
                    _controls.Add(Tuple.Create(checkbox, dropdown));
                }
                else
                {
                    layout.Rows.Add(new TableRow(checkbox));
                    _controls.Add(Tuple.Create(checkbox, new DropDown()));
                }
            }

            okButton.Click += (s, e) =>
            {
                Dictionary<string, Tuple<bool, int>> results = new Dictionary<string, Tuple<bool, int>> ();

                foreach(var control in _controls)
                {
                    string key = control.Item1.Text;
                    bool enabled = control.Item1.Checked ?? false;
                    int dropdownIndex = control.Item2.SelectedIndex;
                    results[key] = Tuple.Create(enabled, dropdownIndex);
                }
                // Set the Result property to the value before closing
                Result = results;
                Close();
            };

            cancelButton.Click += (s, e) =>
            {
                Result = new Dictionary<string, Tuple<bool, int>>();
                Close();
            };

            // Set the default and abort buttons for Enter/Escape key actions
            DefaultButton = okButton;
            AbortButton = cancelButton;

            // Add a row for buttons.
            layout.Rows.Add(new TableRow(
                new TableCell(okButton, false),
                new TableCell(cancelButton, false)
            ));

            // The last row with null as a cell will expand vertically to fill the remaining space
            layout.Rows.Add(null);


            // Set the layout as the content of the dialog
            Content = layout;
        }
    }
}
