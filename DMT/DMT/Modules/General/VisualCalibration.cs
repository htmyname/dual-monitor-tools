// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Drawing;

	// Store a ratio of rendered pixels, independent of the Windows scale setting.
	// Moving a display or changing its DPI must not invalidate the measurement.
	sealed class VisualMatch
	{
		readonly string _primary;
		readonly int _width, _height, _otherWidth, _otherHeight, _reference, _target;
		public double Ratio { get { return (double)_target / _reference; } }
		public readonly bool NeedsVerification;

		VisualMatch(string primary, int width, int height, int otherWidth, int otherHeight, int reference, int target,
			bool confirmed = true)
		{
			_primary = primary;
			_width = width;
			_height = height;
			_otherWidth = otherWidth;
			_otherHeight = otherHeight;
			_reference = reference;
			_target = target;
			NeedsVerification = reference == target && !confirmed;
		}

		public VisualMatch(BarDisplay primary, BarDisplay other, int reference, int target)
			: this(primary.Display.Id, primary.Width, primary.Height, other.Width, other.Height, reference, target) { }

		public bool Applies(BarDisplay primary, BarDisplay other)
		{
			return !NeedsVerification && primary != null && primary.Primary && !other.Primary &&
				string.Equals(_primary, primary.Display.Id, StringComparison.OrdinalIgnoreCase) &&
				_width == primary.Width && _height == primary.Height &&
				_otherWidth == other.Width && _otherHeight == other.Height;
		}

		public string Encode()
		{
			return Uri.EscapeDataString(_primary) + "," +
				string.Join(",", new[] { _width, _height, _otherWidth, _otherHeight, _reference, _target }) +
				(_reference == _target && !NeedsVerification ? ",confirmed" : "");
		}

		public static VisualMatch Decode(string text)
		{
			var parts = text.Split(',');
			bool confirmed = parts.Length == 8 && parts[7] == "confirmed";
			if ((!confirmed && parts.Length != 7) || parts[0].Length == 0 || parts[0].Length > 2048) return null;
			var values = new int[6];
			for (int i = 0; i < values.Length; i++)
				if (!int.TryParse(parts[i + 1], out values[i]) || values[i] < 1 || values[i] > 65535) return null;
			return new VisualMatch(Uri.UnescapeDataString(parts[0]), values[0], values[1], values[2], values[3],
				values[4], values[5], confirmed);
		}

		public static bool SameModel(BarDisplay selected, BarDisplay candidate)
		{
			if (candidate.Primary || selected.Width != candidate.Width || selected.Height != candidate.Height) return false;
			// A friendly name or a fallback \\.\DISPLAY number is not a hardware identifier.
			string id = selected.Display.Id, other = candidate.Display.Id;
			int end = id.IndexOf('\\');
			return end == 7 && id.Length > 8 && other.Length > 8 &&
				!id.Equals(other, StringComparison.OrdinalIgnoreCase) &&
				other.StartsWith(id.Substring(0, 8), StringComparison.OrdinalIgnoreCase) &&
				!id.StartsWith("Default", StringComparison.OrdinalIgnoreCase);
		}
	}

	// Geometry is in desktop pixels. For a vertical stack the same operations
	// work along the horizontal axis, aligning left edges instead of tops.
	sealed class SquareLayout
	{
		readonly Rectangle[] _screens;
		readonly Rectangle[] _squares = new Rectangle[2];
		readonly bool _after;
		public readonly bool SideBySide;
		public Rectangle Reference { get { return _squares[0]; } }
		public Rectangle Target { get { return _squares[1]; } }
		public double Ratio { get { return (double)Target.Width / Reference.Width; } }
		public int Maximum { get { return Math.Min(_screens[1].Width, _screens[1].Height) - 8; } }
		public int Available { get { return Math.Min(Maximum, End(_screens[1]) - Along(Target) - 4); } }
		public bool TargetAfter { get { return _after; } }

		public SquareLayout(Rectangle primary, Rectangle target, double initialRatio)
		{
			_screens = new[] { primary, target };
			int gapX = Math.Max(primary.Left, target.Left) - Math.Min(primary.Right, target.Right);
			int gapY = Math.Max(primary.Top, target.Top) - Math.Min(primary.Bottom, target.Bottom);
			SideBySide = gapX >= gapY;
			_after = SideBySide ? target.Left > primary.Left : target.Top > primary.Top;
			Reset(initialRatio);
		}

		static int Clamp(int n, int low, int high) { return Math.Max(low, Math.Min(high, n)); }
		int Along(Rectangle r) { return SideBySide ? r.Top : r.Left; }
		int End(Rectangle r) { return SideBySide ? r.Bottom : r.Right; }
		int Across(Rectangle r) { return SideBySide ? r.Left : r.Top; }
		int Far(Rectangle r) { return SideBySide ? r.Right : r.Bottom; }
		bool After(int index) { return index == 1 ? _after : !_after; }

		Rectangle Place(int index, int side, int along, int across)
		{
			var screen = _screens[index];
			along = Clamp(along, Along(screen) + 4, End(screen) - side - 4);
			// Keep most of the square on its own panel but allow the inner edge
			// to cross the seam. The outer edge always remains reachable.
			int bleed = side / 3;
			across = Clamp(across, Across(screen) - (After(index) ? bleed : 0),
				Far(screen) - side + (After(index) ? 0 : bleed));
			return SideBySide ? new Rectangle(across, along, side, side) : new Rectangle(along, across, side, side);
		}

		public void Reset(double ratio)
		{
			int size = Math.Min(1000, Math.Min(_screens[0].Width, _screens[0].Height) * 4 / 5);
			size = Math.Min(size, Math.Max(96, (int)(Maximum * 0.85 / Math.Max(1, ratio))));
			// Prefer fitting both comparison edges inside the shared desktop span.
			// If only a corner touches, keep the squares large enough to drag.
			int shared = Math.Min(End(_screens[0]), End(_screens[1])) -
				Math.Max(Along(_screens[0]), Along(_screens[1])) - 8;
			if (shared >= 240) size = Math.Min(size, Math.Max(96, (int)(shared / Math.Max(1, ratio))));
			_squares[0] = new Rectangle(0, 0, size, size);
			int target = Clamp((int)Math.Round(size * ratio), 64, Maximum);
			_squares[1] = new Rectangle(0, 0, target, target);
			Align();
		}

		public void Align()
		{
			int first = Math.Max(Along(_screens[0]), Along(_screens[1]));
			int last = Math.Min(End(_screens[0]) - Reference.Width, End(_screens[1]) - Target.Width);
			int start = first + Math.Max(8, last - first) / 2;
			for (int i = 0; i < 2; i++)
			{
				int side = _squares[i].Width, bleed = Math.Min(96, side / 8);
				int cross = After(i) ? Across(_screens[i]) - bleed : Far(_screens[i]) - side + bleed;
				_squares[i] = Place(i, side, start, cross);
			}
		}

		public void Move(int index, Point origin, int dx, int dy, bool snap)
		{
			var rect = new Rectangle(origin, _squares[index].Size);
			rect.Offset(dx, dy);
			int along = Along(rect), other = Along(_squares[1 - index]);
			if (snap && Math.Abs(along - other) <= 8) along = other;
			_squares[index] = Place(index, rect.Width, along, Across(rect));
		}

		public void ResizeTarget(int pixels)
		{
			int side = Clamp(pixels, 64, Maximum);
			// Anchor the near corner at the seam while changing the far edge.
			int cross = _after ? Across(Target) : Far(Target) - side;
			_squares[1] = Place(1, side, Along(Target), cross);
		}
	}

	enum MeasurementStep { Anchor, Distance, Review }

	// Compare two points at the bezel. The difference between them cancels the
	// physical offset of the monitors, even if Windows aligns their top edges.
	sealed class VisualMeasurement
	{
		public readonly SquareLayout Squares;
		public MeasurementStep Step { get; private set; }
		public bool Adjusted { get; private set; }
		public bool Equal { get { return Squares.Target.Width == Squares.Reference.Width; } }
		public bool CanUse(bool confirmEqual)
		{
			return Step == MeasurementStep.Review && Adjusted && (!Equal || confirmEqual);
		}

		int _direction, _step;

		public VisualMeasurement(Rectangle primary, Rectangle target)
		{
			Squares = new SquareLayout(primary, target, 1);
			Reset();
		}

		public void Reset()
		{
			Squares.Reset(1);
			// Start visibly short, independent of EDID and previous calibrations.
			Squares.ResizeTarget((int)Math.Round(Squares.Reference.Width * 0.85));
			Step = MeasurementStep.Anchor;
			Adjusted = false;
			ResetStep();
		}

		void ResetStep()
		{
			_direction = 0;
			_step = Math.Max(1, Squares.Reference.Width / 16);
		}

		public void Next()
		{
			if (Step == MeasurementStep.Anchor) Step = MeasurementStep.Distance;
			else if (Step == MeasurementStep.Distance && Adjusted) Step = MeasurementStep.Review;
			ResetStep();
		}

		public void Back()
		{
			if (Step == MeasurementStep.Review) Step = MeasurementStep.Distance;
			else
			{
				Step = MeasurementStep.Anchor;
				Adjusted = false;
			}
			ResetStep();
		}

		public void Move(int index, Point origin, int delta)
		{
			if (Step != MeasurementStep.Anchor) return;
			Squares.Move(index, origin, Squares.SideBySide ? 0 : delta, Squares.SideBySide ? delta : 0, false);
		}

		public void Resize(int side)
		{
			if (Step != MeasurementStep.Distance) return;
			int old = Squares.Target.Width;
			// Never shift the first measurement when the second reaches an edge.
			Squares.ResizeTarget(Math.Min(side, Squares.Available));
			Adjusted |= old != Squares.Target.Width;
		}

		public void Adjust(int delta)
		{
			if (Step == MeasurementStep.Anchor) Move(1, Squares.Target.Location, delta);
			else Resize(Squares.Target.Width + delta);
		}

		// Start with large movements, then halve the stride on each reversal.
		public void Seek(int direction)
		{
			if (_direction != 0 && _direction != direction) _step = Math.Max(1, _step / 2);
			_direction = direction;
			Adjust(direction * _step);
		}
	}
}
