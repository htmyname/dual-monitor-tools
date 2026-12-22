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
			public Control Value;
			public int ValueWidth;
			public int Height;
			public OptionsButton Section;
		}

		readonly List<Row> _rows = new List<Row>();
		OptionsButton _section;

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

		protected void AddRow(Control main, Control value = null, int width = 0, int height = 42)
		{
			_rows.Add(new Row { Main = main, Value = value, Height = Px(height), ValueWidth = Px(width), Section = _section });
			main.TabIndex = Controls.Count;
			Controls.Add(main);
			if (value != null)
			{
				if (value.AccessibleName == null) value.AccessibleName = main.Text;
				value.TabIndex = Controls.Count;
				Controls.Add(value);
			}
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
				if (row.Value != null) row.Value.Visible = visible;
				if (!visible) continue;
				int inset = row.Section == null ? Px(2) : Px(14);
				int right = ClientSize.Width - inset;
				int mainRight = right;
				if (row.Value != null)
				{
					int width = row.ValueWidth < 0 ? right + row.ValueWidth : row.ValueWidth;
					Place(row.Value, right - width, y, width, row.Height);
					mainRight -= width + Px(12);
				}
				Place(row.Main, inset, y, mainRight - inset, row.Height);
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
			int h = OptionsStyle.Px(20);
			int w = OptionsStyle.Px(38);
			int x = Width - w - 2;
			int y = (Height - h) / 2;
			int gap = OptionsStyle.Px(3);
			var graphics = e.Graphics;
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			TextRenderer.DrawText(graphics, Text, Font, new Rectangle(0, 0, x - gap, Height),
				Enabled ? OptionsStyle.Ink : OptionsStyle.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
				TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
			Color track = Checked ? OptionsStyle.Accent : Color.FromArgb(115, 129, 149);
			OptionsStyle.FillRound(graphics, new Rectangle(x, y, w, h), Enabled ? track : Color.LightGray, h / 2);
			graphics.FillEllipse(Brushes.White, x + gap + (Checked ? w - h : 0), y + gap, h - 2 * gap, h - 2 * gap);
			if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(graphics, ClientRectangle);
		}
	}
}
