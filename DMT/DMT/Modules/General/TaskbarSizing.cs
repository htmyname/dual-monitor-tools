// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Collections.Generic;
	using System.Linq;
	using System.Windows.Forms;
	using DMT.Library.Settings;

	enum BarMode { Windows, MatchPrimary, Compact, Standard, Large, Custom, MatchPixels, MatchVisual }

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

		public bool SameSize(BarSize other)
		{
			return Height == other.Height && Icon == other.Icon && Button == other.Button &&
				SmallIcon == other.SmallIcon && SmallButton == other.SmallButton && TrayScale == other.TrayScale;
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
		public VisualMatch Match;

		public bool SameSettings(BarProfile other)
		{
			return Mode == other.Mode && DiagonalTenths == other.DiagonalTenths && Custom.SameSize(other.Custom) &&
				(Match == other.Match || (Match != null && other.Match != null && Match.Encode() == other.Match.Encode()));
		}

		public void CopyFrom(BarProfile source)
		{
			// BarSize and VisualMatch are immutable.
			Mode = source.Mode;
			Custom = source.Custom;
			DiagonalTenths = source.DiagonalTenths;
			Match = source.Match;
		}

		public string Encode(string id)
		{
			return Uri.EscapeDataString(id) + "|" + Mode + "|" + Custom +
				(DiagonalTenths == 0 && Match == null ? "" : "|" + DiagonalTenths) +
				(Match == null ? "" : "|" + Match.Encode());
		}

		public static Dictionary<string, BarProfile> Decode(string text)
		{
			var profiles = new Dictionary<string, BarProfile>(StringComparer.OrdinalIgnoreCase);
			foreach (string record in text.Split(';'))
			{
				string[] fields = record.Split('|');
				BarMode mode;
				if (fields.Length < 3 || fields.Length > 5 || fields[0].Length == 0 || fields[0].Length > 2048 ||
					!Enum.TryParse(fields[1], out mode) || mode.ToString() != fields[1] ||
					!Enum.IsDefined(typeof(BarMode), mode)) continue;
				var size = BarSize.Parse(fields[2]);
				int diagonal = 0;
				if (fields.Length >= 4 && (!int.TryParse(fields[3], out diagonal) || diagonal < 10 || diagonal > 2000))
					diagonal = 0;
				if (size != null) profiles[Uri.UnescapeDataString(fields[0])] =
					new BarProfile { Mode = mode, Custom = size, DiagonalTenths = diagonal,
						Match = fields.Length == 5 ? VisualMatch.Decode(fields[4]) : null };
			}
			return profiles;
		}
	}

	sealed class BarDisplay
	{
		public NotificationPlacement.Display Display;
		public System.Drawing.Rectangle Bounds;
		public int Width, Height, Dpi, Ppi;
		double PixelDiagonal { get { return Math.Sqrt((double)Width * Width + (double)Height * Height); } }
		public double ReportedInches { get { return Ppi > 0 ? PixelDiagonal / Ppi : 0; } }
		public double Density
		{
			get { return Profile.DiagonalTenths > 0 ? PixelDiagonal * 10 / Profile.DiagonalTenths : Ppi; }
		}
		public bool Primary;
		public BarProfile Profile;

		public BarDisplay WithProfile(BarProfile profile)
		{
			var copy = (BarDisplay)MemberwiseClone();
			copy.Profile = profile;
			return copy;
		}

		public BarMode Mode
		{
			get
			{
				return Primary && (Profile.Mode == BarMode.MatchPrimary || Profile.Mode == BarMode.MatchPixels || Profile.Mode == BarMode.MatchVisual)
					? BarMode.Windows : Profile.Mode;
			}
		}
		public override string ToString() { return Display.Label + (Primary ? "  (primary)" : ""); }

		public bool HasMatch(BarDisplay primary)
		{
			return Profile.Match != null && Profile.Match.Applies(primary, this);
		}

		public double PhysicalRatio(BarDisplay primary)
		{
			return primary != null && primary.Density > 0 && Density > 0 ? Density / primary.Density : 0;
		}

		public BarSize Resolve(BarDisplay primary)
		{
			switch (Mode)
			{
				case BarMode.Compact: return BarSize.Compact;
				case BarMode.Standard: return BarSize.Standard;
				case BarMode.Large: return BarSize.Large;
				case BarMode.Custom: return Profile.Custom;
				case BarMode.MatchVisual:
				case BarMode.MatchPixels:
				case BarMode.MatchPrimary:
					if (primary == null || !primary.Primary) return null;
					var reference = primary.Resolve(null) ?? BarSize.Standard;
					// Equal millimetres require equal logical size * scale / physical PPI.
					// If either panel lacks physical data, match rendered pixel counts.
					double ratio = Mode == BarMode.MatchPrimary ? PhysicalRatio(primary) :
						Mode == BarMode.MatchVisual && HasMatch(primary) ? Profile.Match.Ratio : 1;
					return reference.Scale((ratio > 0 ? ratio : 1) * primary.Dpi / Dpi);
				default: return null;
			}
		}
	}

	// TaskbarSizing keeps one profile per display ID across monitor changes.
	// Only the preview uses the copies. Shell events keep using saved profiles.
	sealed class TaskbarDraft
	{
		readonly Dictionary<BarProfile, BarProfile> _edits = new Dictionary<BarProfile, BarProfile>();
		public BarDisplay[] Screens { get; private set; }
		public BarDisplay Primary { get; private set; }
		public bool Dirty { get { return _edits.Any(p => !p.Key.SameSettings(p.Value)); } }

		public void Refresh(IEnumerable<BarDisplay> screens)
		{
			Screens = screens.Select(screen =>
			{
				BarProfile edit;
				if (!_edits.TryGetValue(screen.Profile, out edit))
				{
					edit = new BarProfile();
					edit.CopyFrom(screen.Profile);
					_edits.Add(screen.Profile, edit);
				}
				return screen.WithProfile(edit);
			}).ToArray();
			Primary = Screens.FirstOrDefault(d => d.Primary);
		}

		public void Apply()
		{
			foreach (var edit in _edits) edit.Key.CopyFrom(edit.Value);
		}

		public IEnumerable<BarDisplay> CopyTargets(BarDisplay source)
		{
			return Screens.Where(d => !d.Primary && d != source && (source.Mode != BarMode.MatchVisual ||
				(source.HasMatch(Primary) && VisualMatch.SameModel(source, d))));
		}

		public void CopyProfile(BarDisplay source)
		{
			foreach (var target in CopyTargets(source))
			{
				target.Profile.Mode = source.Mode;
				if (source.Mode == BarMode.Custom) target.Profile.Custom = source.Profile.Custom;
				if (source.Mode == BarMode.MatchVisual) target.Profile.Match = source.Profile.Match;
				// Physical measurements are specific to the panel model.
				if (source.Mode == BarMode.MatchPrimary && VisualMatch.SameModel(source, target))
					target.Profile.DiagonalTenths = source.Profile.DiagonalTenths;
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

		public bool CanReset { get { return Enabled || !string.IsNullOrEmpty(_stored.Value); } }

		public void Reset()
		{
			Enabled = false;
			// Clear disconnected displays too. Recreate attached profiles on the
			// next read, using the same defaults as a new installation.
			_profiles.Clear();
			Invalidate();
			Save();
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
					Display = display, Bounds = screen.Bounds, Width = screen.Bounds.Width, Height = screen.Bounds.Height, Primary = screen.Primary,
					Dpi = NotificationWatcher.Dpi(screen), Ppi = ppi, Profile = profile
				};
			}
		}
	}
}
