// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Drawing;
	using System.Windows.Forms;

	// Each borderless window draws its own guide up to the physical bezel.
	sealed class CalibrationForm : Form
	{
		static readonly Color Blue = Color.FromArgb(94, 211, 255);
		static readonly Color Gold = Color.FromArgb(255, 195, 89);
		static readonly Color Light = Color.FromArgb(232, 240, 255);
		static readonly Color Subtle = Color.FromArgb(173, 192, 217);
		readonly CalibrationForm _target;
		readonly BarDisplay _display;
		readonly SquareLayout _layout;
		readonly float _zoom;
		readonly VisualMeasurement _measure;
		readonly double _estimate;
		Font _body, _heading, _title;
		Label _step, _fine, _result, _shortcuts;
		Button _up, _down, _align, _physical, _next, _save, _back;
		CheckBox _confirm;
		CalibrationForm _reference;
		Label _value;
		Label _hint;
		Button _grow;
		Timer _animation;
		CheckBox _copy;
		int _drag = -1;
		Point _start, _origin;
		int _initialSize;
		bool _closing;

		public SquareLayout Squares { get { return _layout; } }
		public bool CopyToMatches { get { return _copy != null && _copy.Checked; } }

		public CalibrationForm(BarDisplay primary, BarDisplay target, BarDisplay[] matches, bool selectCopies)
			: this(target, null)
		{
			_estimate = target.Profile.DiagonalTenths > 0 ? target.PhysicalRatio(primary) : 0;
			_measure = new VisualMeasurement(primary.Bounds, target.Bounds);
			_layout = _measure.Squares;
			_reference = new CalibrationForm(primary, this);
			AddControls(matches, selectCopies);
			UpdateView();
		}

		CalibrationForm(BarDisplay display, CalibrationForm target)
		{
			_display = display;
			_target = target ?? this;
			if (target != null) { _layout = target._layout; _measure = target._measure; }
			_zoom = Math.Min(display.Dpi / 96f, Math.Min(display.Width / 400f, display.Height / 440f));
			Name = target == null ? "calibrationTarget" : "calibrationReference";
			Text = "Visual calibration  ·  " + display;
			FormBorderStyle = FormBorderStyle.None;
			StartPosition = FormStartPosition.Manual;
			AutoScaleMode = AutoScaleMode.None;
			Bounds = display.Bounds;
			ShowInTaskbar = false;
			TopMost = true;
			DoubleBuffered = true;
			BackColor = Color.FromArgb(12, 20, 34);
			ForeColor = Light;
		}

		int Px(int value) { return (int)Math.Round(value * _zoom); }

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			Bounds = _display.Bounds;
			if (_reference != null)
			{
				_reference.Show(this);
				Activate();
			}
		}

		protected override void WndProc(ref Message m)
		{
			// A topology change invalidates both the drawing and the comparison.
			if (m.Msg == 0x007E && Visible && !_target._closing) _target.Finish(false);
			base.WndProc(ref m);
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			base.OnFormClosing(e);
			if (_target != this && !_target._closing && _target.Visible) _target.Finish(false);
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing && _animation != null)
			{
				_animation.Dispose();
				_animation = null;
			}
			if (disposing && _reference != null)
			{
				_closing = true;
				_reference.Dispose();
				_reference = null;
			}
			base.Dispose(disposing);
			if (disposing && _body != null)
			{
				_body.Dispose();
				_heading.Dispose();
				_title.Dispose();
				_body = _heading = null;
			}
		}

		void Finish(bool save)
		{
			if (_closing || (save && !_measure.CanUse(_confirm.Checked))) return;
			_closing = true;
			StopGrowing();
			if (_reference != null) _reference.Hide();
			DialogResult = save ? DialogResult.OK : DialogResult.Cancel;
		}

		void AddControls(BarDisplay[] matches, bool selectCopies)
		{
			_body = new Font("Segoe UI", 13.5f * _zoom, GraphicsUnit.Pixel);
			_heading = new Font("Segoe UI Semibold", 14 * _zoom, GraphicsUnit.Pixel);
			int w = Px(346), h = Px(378);
			bool after = _layout.TargetAfter;
			int x = _layout.SideBySide ? (after ? ClientSize.Width - w - Px(24) : Px(24)) : (ClientSize.Width - w) / 2;
			int y = !_layout.SideBySide ? (after ? ClientSize.Height - h - Px(14) : Px(14)) : (ClientSize.Height - h) / 2;
			var panel = new Panel { BackColor = Color.FromArgb(26, 39, 60), Bounds = new Rectangle(x, y, w, h) };
			Controls.Add(panel);
			_step = AddLabel(panel, "", 12, 30, true);
			_step.ForeColor = Blue;
			_value = AddLabel(panel, "", 48, 34, true);
			_value.ForeColor = Light;
			_value.Font = _title = new Font("Segoe UI Semibold", 20 * _zoom, GraphicsUnit.Pixel);
			_hint = AddLabel(panel, "", 86, 50, false);
			_up = AddButton(panel, "moveGoldBack", _layout.SideBySide ? "↑   Move gold up" : "←   Move gold left",
				20, 146, 149, delegate { Seek(-1); });
			_down = AddButton(panel, "moveGoldForward", _layout.SideBySide ? "↓   Move gold down" : "→   Move gold right",
				177, 146, 149, delegate { Seek(1); });
			_fine = AddLabel(panel, "Wheel or arrows   ±1 px    ·    Shift   ±10 px", 191, 30, false);
			_grow = AddButton(panel, "growSquare", "Auto-grow", 20, 230, _estimate > 0 ? 124 : 306, ToggleGrowth);
			_physical = AddButton(panel, "usePhysicalEstimate", "Use physical estimate", 152, 230, 174, delegate
			{
				_measure.Resize((int)Math.Round(_layout.Reference.Width * _estimate));
				UpdateView();
			});
			_align = AddButton(panel, "alignSquares", "Recenter both lines", 20, 230, 306,
				delegate { _measure.Reset(); UpdateView(); });
			_result = AddLabel(panel, "", 138, 45, true);
			_result.ForeColor = Gold;
			_confirm = new CheckBox { Name = "confirmEqual", Text = "I verified both edges at 100%", Font = _heading,
				ForeColor = Gold, Bounds = new Rectangle(Px(20), Px(182), Px(306), Px(36)) };
			_confirm.Width = Math.Min(_confirm.Width, _confirm.PreferredSize.Width);
			panel.Controls.Add(_confirm);
			if (matches.Length > 0)
			{
				_copy = new CheckBox { Name = "copyCalibration", Checked = selectCopies,
					Text = matches.Length == 1 ? "Also apply to " + matches[0].Display.Label :
						"Also apply to " + matches.Length + " matching displays",
					AutoEllipsis = true, UseMnemonic = false,
					Font = _body, Bounds = new Rectangle(Px(20), Px(226), Px(306), Px(36)) };
				_copy.Width = Math.Min(_copy.Width, _copy.PreferredSize.Width);
				panel.Controls.Add(_copy);
			}
			_back = AddButton(panel, "backCalibration", "Back", 20, 284, 88, delegate
			{
				if (_measure.Step == MeasurementStep.Anchor) Finish(false);
				else { _measure.Back(); _confirm.Checked = false; UpdateView(); }
			});
			_next = AddButton(panel, "nextCalibration", "Lines match", 116, 284, 210, Advance);
			_save = AddButton(panel, "saveCalibration", "Use match", 116, 284, 210, delegate { Finish(true); });
			_confirm.CheckedChanged += delegate { _save.Enabled = _measure.CanUse(_confirm.Checked); };
			_shortcuts = AddLabel(panel, "", 328, 36, false);
		}

		void Seek(int direction)
		{
			_measure.Seek(direction);
			UpdateView();
		}

		void Advance()
		{
			if (_animation != null && _animation.Enabled) { StopGrowing(); return; }
			_measure.Next();
			UpdateView();
		}

		Label AddLabel(Panel parent, string text, int top, int height, bool prominent)
		{
			var label = new Label { Text = text, Font = prominent ? _heading : _body,
				ForeColor = prominent ? Light : Subtle, TextAlign = ContentAlignment.MiddleLeft,
				Bounds = new Rectangle(Px(20), Px(top), Px(298), Px(height)) };
			parent.Controls.Add(label);
			return label;
		}

		Button AddButton(Panel panel, string name, string text, int left, int top, int width, Action click)
		{
			bool save = name == "saveCalibration" || name == "nextCalibration";
			var button = new Button { Name = name, Text = text, FlatStyle = FlatStyle.Flat,
				Font = _heading, Cursor = Cursors.Hand,
				BackColor = save ? Gold : Color.FromArgb(46, 65, 91), ForeColor = save ? BackColor : Light,
				Bounds = new Rectangle(Px(left), Px(top), Px(width), Px(38)) };
			button.FlatAppearance.BorderSize = 0;
			if (save) button.EnabledChanged += delegate
			{
				button.BackColor = button.Enabled ? Gold : Color.FromArgb(56, 68, 85);
			};
			button.Click += delegate { if (button != _grow && button != _next) StopGrowing(); click(); };
			panel.Controls.Add(button);
			return button;
		}

		// The timer only runs during an explicit, bounded sweep. Never move the
		// aligned top (or left) as the adjustable square reaches the far edge.
		void ToggleGrowth()
		{
			if (_measure.Step != MeasurementStep.Distance) return;
			if (_animation != null && _animation.Enabled) { StopGrowing(); return; }
			if (_animation == null)
			{
				_animation = new Timer { Interval = 32 };
				_animation.Tick += delegate
				{
					var r = _layout.Target;
					int room = _layout.SideBySide ? _display.Bounds.Bottom - r.Bottom : _display.Bounds.Right - r.Right;
					if (room <= 4 || r.Width >= _layout.Maximum) { StopGrowing(); return; }
					_measure.Resize(r.Width + 1);
					UpdateView();
				};
			}
			_measure.Resize(Math.Max(64, (int)Math.Round(_layout.Target.Width * 0.9)));
			_grow.Text = "Stop";
			_animation.Start();
			UpdateView();
		}

		void StopGrowing()
		{
			if (_animation == null || !_animation.Enabled) return;
			_animation.Stop();
			_grow.Text = "Auto-grow";
			UpdateView();
		}

		void UpdateView()
		{
			bool first = _measure.Step == MeasurementStep.Anchor;
			bool review = _measure.Step == MeasurementStep.Review;
			bool sizing = _measure.Step == MeasurementStep.Distance;
			bool running = _animation != null && _animation.Enabled;
			bool vertical = _layout.SideBySide;
			_step.Text = "VISUAL CALIBRATION     /     " + (1 + (int)_measure.Step) + " OF 3";
			_value.Text = first ? (vertical ? "Line up the top edges" : "Line up the left edges") :
				sizing ? (vertical ? "Match the bottom edges" : "Match the right edges") :
				string.Format("{0:0.##}% of primary", 100 * _layout.Ratio);
			_hint.Text = first ? "Look across the bezel. Drag either line until the two colors form one straight line." :
				sizing ? (running ? "Press Space when the bright lines line up across the bezel." :
				_layout.Target.Width == _layout.Available ? "Screen edge reached. Go back and move the first lines to make more room." :
				"Move the gold line to meet the blue one. The first edge stays locked.") :
				_measure.Equal ? "Both spans use the same pixel count. Check both edges before using 100%." :
				"Check both pairs of lines. If either is off, go back to fine-tune the match.";
			_up.Visible = _down.Visible = _fine.Visible = !review;
			_grow.Visible = sizing;
			_physical.Visible = sizing && _estimate > 0;
			_align.Visible = first;
			_next.Visible = !review;
			_next.Enabled = first || _measure.Adjusted || running;
			_next.Text = first ? "Lines match" : running ? "Stop" : "Review match";
			_result.Visible = _save.Visible = review;
			_result.Text = string.Format("{0} px on blue    ·    {1} px on gold", _layout.Reference.Width, _layout.Target.Width);
			_confirm.Visible = review && _measure.Equal;
			_save.Enabled = _measure.CanUse(_confirm.Checked);
			if (_copy != null) _copy.Visible = review;
			_back.Text = first ? "Cancel" : "Back";
			_shortcuts.Text = review ? "Use match, then Save changes in Taskbar." :
				"Enter   Continue      ·      Esc   Cancel";
			InvalidateSquares();
			_reference.InvalidateSquares();
		}

		MeasurementStep? _lastStep;
		Rectangle _lastReference, _lastTarget;
		void InvalidateSquares()
		{
			if (_lastStep != _measure.Step)
			{
				_lastStep = _measure.Step;
				Invalidate();
			}
			if (_target == this) InvalidateSquare(ref _lastTarget, _layout.Target);
			else InvalidateSquare(ref _lastReference, _layout.Reference);
		}

		void InvalidateSquare(ref Rectangle last, Rectangle current)
		{
			if (last == current) return;
			var dirty = last.IsEmpty ? current : Rectangle.Union(last, current);
			last = current;
			dirty.Offset(-_display.Bounds.Left, -_display.Bounds.Top);
			dirty.Inflate(Px(14), Px(14));
			Invalidate(dirty);
		}

		void Adjust(int pixels)
		{
			_target.StopGrowing();
			_measure.Adjust(pixels);
			_target.UpdateView();
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			int step = (keyData & Keys.Shift) != 0 ? 10 : 1;
			switch (keyData & Keys.KeyCode)
			{
				case Keys.Space:
					if (_target._animation == null || !_target._animation.Enabled)
						return base.ProcessCmdKey(ref msg, keyData);
					_target.StopGrowing();
					return true;
				case Keys.Enter:
					// Key repeat must never accept a measurement.
					if ((msg.LParam.ToInt64() & (1L << 30)) == 0)
					{
						if (_measure.Step == MeasurementStep.Review) _target.Finish(true);
						else _target.Advance();
					}
					return true;
				case Keys.Escape: _target.Finish(false); return true;
				case Keys.Left:
				case Keys.Up: Adjust(-step); return true;
				case Keys.Right:
				case Keys.Down: Adjust(step); return true;
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			Adjust(-Math.Sign(e.Delta) * ((ModifierKeys & Keys.Shift) != 0 ? 10 : 1));
		}

		int Hit(Point p)
		{
			if (_measure.Step == MeasurementStep.Review) return -1;
			bool sizing = _measure.Step == MeasurementStep.Distance;
			if (sizing && _target != this) return -1;
			var rect = _target == this ? _layout.Target : _layout.Reference;
			rect.Inflate(Px(14), Px(14));
			return rect.Contains(p) ? (sizing ? 2 : _target == this ? 1 : 0) : -1;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			if (e.Button != MouseButtons.Left) return;
			_target.StopGrowing();
			_start = PointToScreen(e.Location);
			_drag = Hit(_start);
			if (_drag == -1) return;
			_origin = (_drag == 0 ? _layout.Reference : _layout.Target).Location;
			_initialSize = _layout.Target.Width;
			Capture = true;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			Point p = PointToScreen(e.Location);
			if (_drag < 0)
			{
				int hit = Hit(p);
				Cursor = hit < 0 ? Cursors.Default : _layout.SideBySide ? Cursors.SizeNS : Cursors.SizeWE;
				return;
			}
			int dx = p.X - _start.X, dy = p.Y - _start.Y;
			if (_drag == 2) _measure.Resize(_initialSize + (_layout.SideBySide ? dy : dx));
			else _measure.Move(_drag, _origin, _layout.SideBySide ? dy : dx);
			_target.UpdateView();
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			_drag = -1;
			Capture = false;
		}

		protected override void OnMouseCaptureChanged(EventArgs e)
		{
			if (!Capture) _drag = -1;
			base.OnMouseCaptureChanged(e);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			var g = e.Graphics;
			bool target = _target == this;
			var own = target ? _layout.Target : _layout.Reference;
			var origin = PointToScreen(Point.Empty);
			own.Offset(-origin.X, -origin.Y);
			Color color = target ? Gold : Blue;
			DrawSquare(g, own, color);
			var visible = Rectangle.Intersect(own, ClientRectangle);
			if (visible.Width < Px(152) || visible.Height < Px(108)) return;
			int middle = visible.Top + visible.Height / 2;
			DrawText(g, visible, middle - Px(52), Px(22), target ? "ADJUSTABLE" : "REFERENCE", color, 12);
			DrawText(g, visible, middle - Px(26), Px(52), _measure.Step == MeasurementStep.Review ? own.Width + " px" : target ? "Gold" : "Blue", Light, 32);
			DrawText(g, visible, middle + Px(27), Px(25), _display.Display.Label, Subtle, 14);
		}

		void DrawText(Graphics g, Rectangle bounds, int y, int height, string text, Color color, int size)
		{
			using (var font = new Font("Segoe UI Semibold", Px(size), GraphicsUnit.Pixel))
				TextRenderer.DrawText(g, text, font, new Rectangle(bounds.Left, y, bounds.Width, height),
					color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
					TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
		}

		void DrawSquare(Graphics g, Rectangle r, Color color)
		{
			// Each panel owns one ruler. Projecting both guides onto the same
			// pixels would make a 1:1 scale appear correct at every density.
			if (!r.IntersectsWith(ClientRectangle)) return;
			bool first = _measure.Step == MeasurementStep.Anchor;
			bool review = _measure.Step == MeasurementStep.Review;
			using (var shade = new SolidBrush(Color.FromArgb(18, color))) g.FillRectangle(shade, r);
			using (var outline = new Pen(Color.FromArgb(60, color), 2)) g.DrawRectangle(outline, r);
			bool vertical = _layout.SideBySide;
			for (int i = 0; i < 2; i++)
			{
				bool active = review || first == (i == 0);
				int along = vertical ? (i == 0 ? r.Top : r.Bottom) : (i == 0 ? r.Left : r.Right);
				Color ink = active ? color : Color.FromArgb(80, color);
				using (var pen = new Pen(ink, active ? Math.Max(2, Px(2)) : 2))
				{
					if (vertical) g.DrawLine(pen, r.Left, along, r.Right, along);
					else g.DrawLine(pen, along, r.Top, along, r.Bottom);
				}
				if (!active || review) continue;
				bool after = (_target == this) == _layout.TargetAfter;
				int center = vertical ? (after ? 0 : ClientSize.Width) : (after ? 0 : ClientSize.Height);
				using (var mark = new SolidBrush(ink))
					for (int tick = 0; tick < 3; tick++)
					{
						int pos = center + (after ? 1 : -1) * Px(12 + tick * 20);
						int half = Px(11 - tick * 3);
						if (vertical) g.FillRectangle(mark, pos - 1, along - half, 3, 2 * half);
						else g.FillRectangle(mark, along - half, pos - 1, 2 * half, 3);
					}
			}
		}
	}
}
