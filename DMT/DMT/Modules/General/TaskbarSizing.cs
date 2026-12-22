// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Windows.Forms;
	using DMT.Library.Settings;

	enum BarMode { Windows, MatchPrimary, Compact, Standard, Large, Custom, MatchPixels }

	// All dimensions are XAML logical pixels. Windows applies display scaling once.
	sealed class BarSize
	{
		public readonly int Height, Icon, Button, SmallIcon, SmallButton, TrayScale;
		public static readonly BarSize Standard = new BarSize(48, 24, 44, 16, 32, 100);
		public static readonly BarSize Compact = new BarSize(34, 16, 28, 12, 24, 71);
		public static readonly BarSize Large = new BarSize(52, 32, 44, 20, 36, 108);

		public BarSize(int height, int icon, int button, int smallIcon, int smallButton, int trayScale)
		{
			Height = Math.Max(32, Math.Min(96, height));
			Icon = Math.Max(12, Math.Min(Math.Min(64, Height - 6), icon));
			Button = Math.Max(Math.Max(22, Icon + 4), Math.Min(128, button));
			SmallIcon = Math.Max(10, Math.Min(Icon, smallIcon));
			SmallButton = Math.Max(Math.Max(18, SmallIcon + 4), Math.Min(Button, smallButton));
			TrayScale = Math.Max(65, Math.Min((int)Math.Round(Height * 100.0 / 48), trayScale));
		}

		public BarSize Scale(double factor)
		{
			Func<int, int> scale = n => (int)Math.Round(n * factor, MidpointRounding.AwayFromZero);
			return new BarSize(scale(Height), scale(Icon), scale(Button), scale(SmallIcon), scale(SmallButton), scale(TrayScale));
		}

		public override string ToString()
		{
			return string.Join("/", new[] { Height, Icon, Button, SmallIcon, SmallButton, TrayScale });
		}

		public static BarSize Parse(string value)
		{
			var fields = value.Split('/');
			int[] numbers = new int[6];
			if (fields.Length != numbers.Length) return null;
			for (int i = 0; i < numbers.Length; i++)
				if (!int.TryParse(fields[i], out numbers[i])) return null;
			var size = new BarSize(numbers[0], numbers[1], numbers[2], numbers[3], numbers[4], numbers[5]);
			return size.ToString() == value ? size : null;
		}
	}

	sealed class BarProfile
	{
		public BarMode Mode;
		public BarSize Custom = BarSize.Standard;
		// Zero uses the density reported by Windows. Store tenths to avoid locale-dependent decimals.
		public int DiagonalTenths;

		public string Encode(string id)
		{
			return Uri.EscapeDataString(id) + "|" + Mode + "|" + Custom +
				(DiagonalTenths == 0 ? "" : "|" + DiagonalTenths);
		}

		public static Dictionary<string, BarProfile> Decode(string text)
		{
			var profiles = new Dictionary<string, BarProfile>(StringComparer.OrdinalIgnoreCase);
			foreach (string record in text.Split(';'))
			{
				string[] fields = record.Split('|');
				BarMode mode;
				if ((fields.Length != 3 && fields.Length != 4) || fields[0].Length == 0 || fields[0].Length > 2048 ||
					!Enum.TryParse(fields[1], out mode) || mode.ToString() != fields[1] ||
					!Enum.IsDefined(typeof(BarMode), mode)) continue;
				var size = BarSize.Parse(fields[2]);
				int diagonal = 0;
				if (fields.Length == 4 && (!int.TryParse(fields[3], out diagonal) || diagonal < 10 || diagonal > 2000))
					diagonal = 0;
				if (size != null) profiles[Uri.UnescapeDataString(fields[0])] =
					new BarProfile { Mode = mode, Custom = size, DiagonalTenths = diagonal };
			}
			return profiles;
		}
	}

	sealed class BarDisplay
	{
		public NotificationPlacement.Display Display;
		public int Width, Height, Dpi, Ppi;
		double PixelDiagonal { get { return Math.Sqrt((double)Width * Width + (double)Height * Height); } }
		public double ReportedInches { get { return Ppi > 0 ? PixelDiagonal / Ppi : 0; } }
		public double Density
		{
			get { return Profile.DiagonalTenths > 0 ? PixelDiagonal * 10 / Profile.DiagonalTenths : Ppi; }
		}
		public bool Primary;
		public BarProfile Profile;
		public BarMode Mode
		{
			get
			{
				return Primary && (Profile.Mode == BarMode.MatchPrimary || Profile.Mode == BarMode.MatchPixels)
					? BarMode.Windows : Profile.Mode;
			}
		}
		public override string ToString() { return Display.Label + (Primary ? "  (primary)" : ""); }

		public BarSize Resolve(BarDisplay primary)
		{
			switch (Mode)
			{
				case BarMode.Compact: return BarSize.Compact;
				case BarMode.Standard: return BarSize.Standard;
				case BarMode.Large: return BarSize.Large;
				case BarMode.Custom: return Profile.Custom;
				case BarMode.MatchPixels:
				case BarMode.MatchPrimary:
					if (primary == null || !primary.Primary) return null;
					var reference = primary.Resolve(null) ?? BarSize.Standard;
					// Equal millimetres require equal logical size * scale / physical PPI.
					// If either panel lacks physical data, match rendered pixel counts.
					double density = Mode == BarMode.MatchPrimary && Density > 0 && primary.Density > 0
						? Density / primary.Density : 1;
					return reference.Scale(density * primary.Dpi / Dpi);
				default: return null;
			}
		}
	}

	sealed class TaskbarSizing
	{
		readonly NotificationPlacement _displays;
		readonly StringSetting _stored;
		readonly BoolSetting _enabled;
		readonly Dictionary<string, BarProfile> _profiles;
		List<BarDisplay> _screens;

		public TaskbarSizing(NotificationPlacement displays, ISettingsService settings)
		{
			_displays = displays;
			_stored = new StringSetting(settings, "Taskbar", "Profiles");
			_enabled = new BoolSetting(settings, "Taskbar", "Enabled");
			_profiles = BarProfile.Decode(_stored.Value);
		}

		public bool Enabled
		{
			get { return _enabled.Value; }
			set { if (value != _enabled.Value) _enabled.Value = value; }
		}

		public void Save()
		{
			_stored.Value = string.Join(";", _profiles.Select(p => p.Value.Encode(p.Key)));
		}

		public void Invalidate() { _screens = null; }
		public IEnumerable<BarDisplay> Screens { get { return _screens ?? (_screens = Measure().ToList()); } }
		public BarDisplay Primary { get { return Screens.FirstOrDefault(d => d.Primary); } }

		IEnumerable<BarDisplay> Measure()
		{
			var screens = Screen.AllScreens;
			foreach (var display in _displays.Displays)
			{
				var screen = screens.FirstOrDefault(s => s.DeviceName == display.DeviceName);
				if (screen == null) continue;
				BarProfile profile;
				if (!_profiles.TryGetValue(display.Id, out profile))
					_profiles[display.Id] = profile = new BarProfile { Mode = screen.Primary ? BarMode.Windows : BarMode.MatchPrimary };
				uint x, y;
				int ppi = NotificationWatcher.TryDpi(screen, 2, out x, out y) && x >= 40 && x <= 1000 && y >= 40 && y <= 1000
					? (int)Math.Round((x + y) / 2.0) : 0;
				yield return new BarDisplay
				{
					Display = display, Width = screen.Bounds.Width, Height = screen.Bounds.Height, Primary = screen.Primary,
					Dpi = NotificationWatcher.Dpi(screen), Ppi = ppi, Profile = profile
				};
			}
		}
	}
}
