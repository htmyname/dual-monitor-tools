namespace DMT
{
	using System;
	using System.Drawing;
	using System.Drawing.Drawing2D;
	using System.Windows.Forms;

	// Only loaded when the settings window opens. Share a small, fixed font set.
	static class OptionsStyle
	{
		static readonly bool HighContrast = SystemInformation.HighContrast;
		public static readonly Color Surface = HighContrast ? SystemColors.Window : Color.White;
		public static readonly Color Sidebar = HighContrast ? SystemColors.Window : Color.FromArgb(244, 246, 250);
		public static readonly Color Ink = HighContrast ? SystemColors.WindowText : Color.FromArgb(25, 34, 51);
		public static readonly Color Muted = HighContrast ? SystemColors.WindowText : Color.FromArgb(81, 96, 119);
		public static readonly Color Rule = HighContrast ? SystemColors.WindowText : Color.FromArgb(224, 230, 239);
		public static readonly Color Accent = HighContrast ? SystemColors.Highlight : Color.FromArgb(28, 88, 202);
		public static readonly Color OnAccent = HighContrast ? SystemColors.HighlightText : Color.White;
		public static readonly Color Selected = HighContrast ? SystemColors.Highlight : Color.FromArgb(222, 233, 255);
		public static readonly Color OnSelected = HighContrast ? SystemColors.HighlightText : Accent;
		public static readonly Font Body = new Font("Segoe UI", 10);
		public static readonly Font Small = new Font("Segoe UI", 9);
		public static readonly Font Heading = new Font("Segoe UI Semibold", 10);
		public static readonly Font Title = new Font("Segoe UI Semibold", 19);
		public static readonly Font Icons = new Font("Segoe MDL2 Assets", 13);
		static readonly float Scale;

		static OptionsStyle()
		{
			using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
			{
				Scale = g.DpiX / 96f;
			}
		}

		public static int Px(int size)
		{
			return (int)Math.Round(size * Scale);
		}

		public static void FillRound(Graphics graphics, Rectangle bounds, Color color, int radius)
		{
			int d = radius * 2;
			using (var path = new GraphicsPath())
			using (var brush = new SolidBrush(color))
			{
				path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
				path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
				path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
				path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
				path.CloseFigure();
				graphics.FillPath(brush, path);
			}
		}

		public static void StyleControls(Control parent)
		{
			foreach (Control child in parent.Controls)
			{
				Button button = child as Button;
				if (button != null && !(button is OptionsButton) && !HighContrast)
				{
					button.FlatStyle = FlatStyle.Flat;
					button.FlatAppearance.BorderColor = Color.FromArgb(198, 208, 223);
					button.FlatAppearance.MouseOverBackColor = Selected;
					button.BackColor = Surface;
					button.ForeColor = Accent;
					button.Cursor = Cursors.Hand;
				}
				DataGridView grid = child as DataGridView;
				if (grid != null && !HighContrast)
				{
					grid.BackgroundColor = Surface;
					grid.BorderStyle = BorderStyle.None;
					grid.GridColor = Rule;
					grid.EnableHeadersVisualStyles = false;
					grid.ColumnHeadersDefaultCellStyle.BackColor = Sidebar;
					grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
					grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
					grid.DefaultCellStyle.SelectionBackColor = Selected;
					grid.DefaultCellStyle.SelectionForeColor = Ink;
					grid.AlternatingRowsDefaultCellStyle.BackColor = Sidebar;
					grid.RowTemplate.Height = Px(26);
					grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(0, Px(4), 0, Px(4));
					grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
				}
				if (child is PictureBox && child.Name == "picPreview")
				{
					PictureBox preview = (PictureBox)child;
					preview.Disposed += delegate { if (preview.Image != null) preview.Image.Dispose(); };
				}
				if (child is GroupBox || child is Panel || child is UserControl)
				{
					StyleControls(child);
				}
			}
		}
	}

	enum ButtonKind { Navigation, Tab, Menu, Disclosure, Primary }

	// Keep native focus, keyboard activation and accessibility while painting the chrome.
	sealed class OptionsButton : Button
	{
		readonly ButtonKind _kind;
		readonly string _glyph;
		bool _hover;
		bool _selected;

		public OptionsButton(string text, ButtonKind kind, string glyph = null)
		{
			_kind = kind;
			_glyph = glyph;
			Text = text;
			Font = OptionsStyle.Body;
			Cursor = Cursors.Hand;
			FlatStyle = FlatStyle.Flat;
			FlatAppearance.BorderSize = 0;
			DoubleBuffered = true;
			UseMnemonic = false;
		}

		public bool Selected
		{
			get { return _selected; }
			set
			{
				if (_selected == value) return;
				_selected = value;
				AccessibleDescription = _kind == ButtonKind.Disclosure ?
					(value ? "Expanded" : "Collapsed") : (value ? "Selected" : "");
				Invalidate();
			}
		}

		protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
		protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics g = e.Graphics;
			// ButtonBase can skip the background pass on a reused paint buffer.
			g.Clear(BackColor);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			Rectangle area = new Rectangle(0, 0, Width - 1, Height - 1);
			bool tab = _kind == ButtonKind.Tab || _kind == ButtonKind.Menu;
			bool primary = _kind == ButtonKind.Primary;
			bool fold = _kind == ButtonKind.Disclosure;
			bool active = _selected && !fold;
			Color ink = primary ? OptionsStyle.OnAccent : (active ? OptionsStyle.OnSelected : OptionsStyle.Ink);
			if (primary || (active && (!tab || SystemInformation.HighContrast)) || _hover || fold)
			{
				Color fill = primary ? OptionsStyle.Accent : (active ? OptionsStyle.Selected : OptionsStyle.Sidebar);
				if (_hover && !SystemInformation.HighContrast)
				{
					fill = primary ? Color.FromArgb(18, 67, 162) : (active ? OptionsStyle.Selected : OptionsStyle.Rule);
				}
				OptionsStyle.FillRound(g, area, fill, OptionsStyle.Px(7));
			}
			if (tab && active)
			{
				using (var brush = new SolidBrush(OptionsStyle.Accent))
					g.FillRectangle(brush, 0, Height - OptionsStyle.Px(3), Width, OptionsStyle.Px(3));
			}
			var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
			var text = area;
			if (_glyph != null)
			{
				var icon = new Rectangle(OptionsStyle.Px(10), 0, OptionsStyle.Px(26), Height);
				if (OptionsStyle.Icons.Name == "Segoe MDL2 Assets")
					TextRenderer.DrawText(g, _glyph, OptionsStyle.Icons, icon, ink, flags | TextFormatFlags.HorizontalCenter);
				text.X = icon.Right + OptionsStyle.Px(6);
				text.Width -= text.X;
			}
			else if (fold)
			{
				text.Inflate(-OptionsStyle.Px(12), 0);
			}
			else flags |= TextFormatFlags.HorizontalCenter;

			if (fold || _kind == ButtonKind.Menu)
			{
				text.Width -= OptionsStyle.Px(20);
				int cx = text.Right + OptionsStyle.Px(8);
				int cy = Height / 2;
				int dx = OptionsStyle.Px(5);
				int dy = OptionsStyle.Px(2) * (fold && Selected ? -1 : 1);
				using (var pen = new Pen(ink, Math.Max(1.5f, OptionsStyle.Px(2))))
					g.DrawLines(pen, new[] { new Point(cx - dx, cy - dy), new Point(cx, cy + dy), new Point(cx + dx, cy - dy) });
			}
			TextRenderer.DrawText(g, Text, active || fold || primary ? OptionsStyle.Heading : Font, text, ink, flags);
			if (Focused && ShowFocusCues)
				ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(area, -3, -3), ink, BackColor);
		}
	}
}
