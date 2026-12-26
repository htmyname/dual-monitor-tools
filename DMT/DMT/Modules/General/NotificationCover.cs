// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Runtime.InteropServices;
	using System.Windows.Forms;
	using DMT.Library.PInvoke;

	// Limit drawing to a rectangle outside the banner while Windows lays it out.
	// This keeps the native sender accessible even before we know the destination.
	sealed class NotificationCover : IDisposable
	{
		// A distinctive off-window region lets us recognise our own clip after a
		// restart without changing a region that Windows or another utility owns.
		const int Left = -1793, Top = -1317;
		const int SimpleRegion = 2;
		readonly Timer _expiry = new Timer { Interval = 500 };
		IntPtr _window;
		IntPtr _handled;

		public NotificationCover()
		{
			// Only a safety limit for a stalled sender read or missing move event.
			_expiry.Tick += delegate { Reveal(); };
		}

		public void Dismiss(IntPtr window)
		{
			// The shell can briefly move a dismissed banner at its old size
			// before shrinking it to zero. Do not start a new cover on that move.
			_handled = window;
			Reveal();
		}

		public void HiddenLayout(IntPtr window, bool hasSize)
		{
			if (!hasSize)
			{
				_handled = IntPtr.Zero;
				Reveal();
			}
			else if (_handled != window)
			{
				// One attempt per hidden layout, even if restoring the region
				// on timeout sends another location event.
				_handled = window;
				Begin(window);
			}
		}

		public void Begin(IntPtr window)
		{
			if (window == IntPtr.Zero || _window == window) return;
			Reveal();
			NativeMethods.RECT region;
			int type = GetWindowRgnBox(window, out region);
			if (type != 0 && !IsOurs(type, region)) return;
			if (type == 0)
			{
				IntPtr clip = CreateRectRgn(Left, Top, Left + 1, Top + 1);
				if (clip == IntPtr.Zero) return;
				// Windows owns the region only on success.
				if (SetWindowRgn(window, clip, true) == 0)
				{
					DeleteObject(clip);
					return;
				}
			}
			_window = window;
			_expiry.Start();
		}

		public void Reveal()
		{
			if (_window == IntPtr.Zero) return;
			_expiry.Stop();
			IntPtr window = _window;
			_window = IntPtr.Zero;
			Restore(window);
		}

		static bool IsOurs(int type, NativeMethods.RECT r)
		{
			return type == SimpleRegion && r.left == Left && r.top == Top &&
				r.right == Left + 1 && r.bottom == Top + 1;
		}

		internal static void Restore(IntPtr window)
		{
			NativeMethods.RECT region;
			if (IsOurs(GetWindowRgnBox(window, out region), region))
				SetWindowRgn(window, IntPtr.Zero, true);
		}

		public void Dispose()
		{
			Reveal();
			_expiry.Dispose();
		}

		[DllImport("user32.dll")]
		static extern int GetWindowRgnBox(IntPtr window, out NativeMethods.RECT region);
		[DllImport("user32.dll")]
		static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
		[DllImport("gdi32.dll")]
		static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
		[DllImport("gdi32.dll")]
		static extern bool DeleteObject(IntPtr region);
	}
}
