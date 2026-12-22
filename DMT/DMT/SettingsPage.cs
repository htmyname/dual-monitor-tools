namespace DMT
{
	using System;
	using System.Collections.Generic;
	using System.Drawing;
	using System.Drawing.Drawing2D;
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	// Rows share the same right edge. A collapsed section takes no space or tab stops.
	class SettingsPage : UserControl
	{
		class Row
		{
			public Control Main;
			public Label SwitchLabel;
			public Control Value;
			public Button Browse;
			public int ValueWidth;
			public int Height;
			public OptionsButton Section;
		}

		readonly List<Row> _rows = new List<Row>();
		OptionsButton _section;

		// Optional page actions stay visible while the settings scroll.
		public Panel Footer { get; protected set; }
		public virtual bool ConfirmClose() { return true; }

		protected static int Px(int n) { return OptionsStyle.Px(n); }

		protected SettingsPage()
		{
			AutoScaleMode = AutoScaleMode.None;
			Font = OptionsStyle.Body;
			DoubleBuffered = true;
			Width = Px(600);
			MinimumSize = new Size(Px(555), 0);
			int lastWidth = Width;
			SizeChanged += delegate
			{
				if (lastWidth == Width) return;
				lastWidth = Width;
				ArrangeRows();
			};
			Load += delegate { ArrangeRows(); };
		}

		protected static Label Caption(string text)
		{
			return new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
		}

		protected static ComboBox Choice(string name)
		{
			return new ComboBox { Name = name, DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = true };
		}

		protected static NumericUpDown Number(string name, int minimum, int maximum)
		{
			return new NumericUpDown { Name = name, Maximum = maximum, Minimum = minimum, Value = minimum };
		}

		protected static CheckBox Toggle(string name, string label)
		{
			return new OptionSwitch { Name = name, Text = label };
		}

		protected void Heading(string text)
		{
			Label label = Caption(text);
			label.Font = OptionsStyle.Heading;
			label.ForeColor = OptionsStyle.Muted;
			AddRow(label, null, 0, 34);
		}

		protected void AddShortcuts(IList<HotKeyController> shortcuts, int common, string section)
		{
			Action<int> add = index =>
			{
				var panel = new HotKeyPanel();
				panel.SetHotKeyController(shortcuts[index]);
				AddRow(panel);
			};
			for (int i = 0; i < common; i++) add(i);
			Disclosure(section, delegate
			{
				for (int i = common; i < shortcuts.Count; i++) add(i);
			});
		}

		protected void Hint(string text, int height = 36)
		{
			Label label = Caption(text);
			label.Font = OptionsStyle.Small;
			label.ForeColor = OptionsStyle.Muted;
			AddRow(label, null, 0, height);
		}

		protected void AddRow(string label, Control value, int width)
		{
			AddRow(Caption(label), value, width);
		}

		protected void AddExecutableRow(string label, TextBox field, Action<string> selected = null)
		{
			AddRow(label, field, -192);
			var browse = new Button { Name = field.Name + "Browse", Text = "Browse…",
				AccessibleName = "Browse for an executable", TabIndex = Controls.Count };
			_rows[_rows.Count - 1].Browse = browse;
			Controls.Add(browse);
			browse.Click += delegate
			{
				using (var dialog = new OpenFileDialog { Title = "Choose an application",
					Filter = "Applications (*.exe)|*.exe", DefaultExt = "exe", RestoreDirectory = true })
				{
					if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
					if (!dialog.SafeFileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
					{
						MessageBox.Show(FindForm(), "Select a Windows executable (.exe).", dialog.Title);
						return;
					}
					field.Text = dialog.SafeFileName;
					if (selected != null) selected(dialog.SafeFileName);
					field.Focus();
					field.SelectAll();
				}
			};
		}

		protected void AddRow(Control main, Control value = null, int width = 0, int height = 42)
		{
			var row = new Row { Main = main, Value = value, Height = Px(height), ValueWidth = Px(width), Section = _section };
			_rows.Add(row);
			main.TabIndex = Controls.Count;
			Controls.Add(main);
			if (value != null)
			{
				if (value.AccessibleName == null) value.AccessibleName = main.Text;
				value.TabIndex = Controls.Count;
				Controls.Add(value);
			}
			if (main is OptionSwitch)
			{
				// Only the track is a check box. The caption and gap cannot take
				// mouse capture, while keyboard and accessibility actions stay native.
				row.SwitchLabel = Caption(main.Text);
				row.SwitchLabel.AutoEllipsis = true;
				row.SwitchLabel.Enabled = main.Enabled;
				main.EnabledChanged += delegate { row.SwitchLabel.Enabled = main.Enabled; };
				main.AccessibleName = main.Text;
				main.Text = "";
				Controls.Add(row.SwitchLabel);
			}
		}

		protected void SetRowHeight(Control main, int height)
		{
			var row = _rows.Find(item => item.Main == main);
			if (row.Height == Px(height)) return;
			row.Height = Px(height);
			ArrangeRows();
		}

		protected void Disclosure(string title, Action addRows)
		{
			var button = new OptionsButton(title, ButtonKind.Disclosure);
			button.AccessibleDescription = "Collapsed";
			AddRow(button, null, 0, 50);
			_section = button;
			addRows();
			_section = null;
			button.Click += delegate
			{
				button.Selected = !button.Selected;
				ArrangeRows();
				var host = Parent as ScrollableControl;
				if (host == null) return;
				// Reveal the newly opened rows, keeping the section title in view.
				var last = _rows.FindLast(row => row.Section == button);
				if (button.Selected && last != null) host.ScrollControlIntoView(last.Main);
				host.ScrollControlIntoView(button);
			};
		}

		protected void ArrangeRows()
		{
			int y = 0;
			foreach (Row row in _rows)
			{
				bool visible = row.Section == null || row.Section.Selected;
				row.Main.Visible = visible;
				if (row.SwitchLabel != null) row.SwitchLabel.Visible = visible;
				if (row.Value != null) row.Value.Visible = visible;
				if (row.Browse != null) row.Browse.Visible = visible;
				if (!visible) continue;
				int inset = row.Section == null ? Px(2) : Px(14);
				int right = ClientSize.Width - inset;
				int mainRight = right;
				if (row.Value != null)
				{
					int width = row.ValueWidth < 0 ? right + row.ValueWidth : row.ValueWidth;
					if (row.Browse != null) Place(row.Browse, right - Px(98), y, Px(98), row.Height);
					Place(row.Value, right - width, y, width - (row.Browse == null ? 0 : Px(106)), row.Height);
					mainRight -= width + Px(12);
				}
				if (row.SwitchLabel == null) Place(row.Main, inset, y, mainRight - inset, row.Height);
				else
				{
					int w = Px(38), h = Px(20), left = mainRight - w - 2;
					row.Main.SetBounds(left, y + (row.Height - h) / 2, w, h);
					Place(row.SwitchLabel, inset, y, left - inset - Px(4), row.Height);
				}
				y += row.Height;
			}
			if (Height != y) Height = y;
		}

		static void Place(Control control, int x, int y, int width, int height)
		{
			int h = height - Px(4);
			if (control is Button) h = height - Px(10);
			if (control is TextBoxBase || control is NumericUpDown || control is ComboBox || control is ScrollBar)
				h = control.PreferredSize.Height;
			if (control is CheckBox) width = Math.Min(width, control.PreferredSize.Width);
			if (control is HotKeyPanel) h = Px(31);
			control.SetBounds(x, y + (height - h) / 2, Math.Max(1, width), h);
		}
	}

	// A native check box retains its keyboard, focus and accessibility behaviour.
	sealed class OptionSwitch : CheckBox
	{
		public OptionSwitch()
		{
			AutoSize = false;
			CheckAlign = ContentAlignment.MiddleCenter;
			Cursor = Cursors.Hand;
			DoubleBuffered = true;
			FlatStyle = FlatStyle.Flat;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear(BackColor);
			if (SystemInformation.HighContrast)
			{
				base.OnPaint(e);
				return;
			}
			int h = Height;
			int w = Width;
			int gap = OptionsStyle.Px(3);
			var graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			Color track = Checked ? OptionsStyle.Accent : Color.FromArgb(115, 129, 149);
			OptionsStyle.FillRound(graphics, ClientRectangle, Enabled ? track : Color.LightGray, h / 2);
			graphics.FillEllipse(Brushes.White, gap + (Checked ? w - h : 0), gap, h - 2 * gap, h - 2 * gap);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(graphics, ClientRectangle);
		}
	}
}
