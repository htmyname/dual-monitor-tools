#region copyright
// This file is part of Dual Monitor Tools which is a set of tools to assist
// users with multiple monitor setups.
// Copyright (C) 2023-2026  Gerald Evans
// 
// Dual Monitor Tools is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <http://www.gnu.org/licenses/>.
#endregion

using DMT.Library.DisplayHandling;
using DMT.Library.Environment;
using DMT.Library.Wallpaper;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DMT.Library.GuiUtils
{
	// The module supplies a snapshot when the display layout changes. Resizing only
	// reflows the drawing, without querying the display drivers or allocating bitmaps.
	sealed class MonitorPreview : Control
	{
		Monitors _monitors;
		string[] _names;
		IList<int> _selection;

		public MonitorPreview()
		{
			DoubleBuffered = true;
			ResizeRedraw = true;
			TabStop = false;
		}

		public void ShowLayout(IList<DisplayDevice> devices, IList<int> selection = null)
		{
			_monitors = Monitor.AllMonitors;
			_selection = selection;
			_names = new string[_monitors.Count];
			for (int i = 0; i < _monitors.Count; i++)
			{
				if (devices == null || i >= devices.Count) continue;
				var name = Monitor.MonitorNames.GetName(devices[i].GetMonitorId());
				_names[i] = string.IsNullOrEmpty(name) ? devices[i].FriendlyName : name;
			}
			Invalidate();
		}

		Rectangle MonitorBounds(int index)
		{
			Rectangle preview = ImageFitter.UnderStretch(_monitors.Bounds.Size, ClientRectangle);
			return WallpaperCompositor.CalcDestRect(_monitors.Bounds, preview, _monitors[index].Bounds);
		}

		public int MonitorAt(Point point)
		{
			if (_monitors != null)
			{
				for (int i = 0; i < _monitors.Count; i++)
					if (MonitorBounds(i).Contains(point)) return i;
			}
			return -1;
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			if (_monitors == null || ClientSize.IsEmpty) return;
			e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
			for (int i = 0; i < _monitors.Count; i++)
			{
				Rectangle bounds = MonitorBounds(i);
				bounds.Inflate(-OptionsStyle.Px(3), -OptionsStyle.Px(3));
				if (bounds.Width < OptionsStyle.Px(16) || bounds.Height < OptionsStyle.Px(16)) continue;
				bool selected = _selection != null && _selection.Contains(i);
				Color ink = selected ? OptionsStyle.OnAccent : OptionsStyle.Ink;
				OptionsStyle.FillRound(e.Graphics, bounds, selected ? OptionsStyle.Accent : OptionsStyle.Sidebar, OptionsStyle.Px(8));

				const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
					TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
				var font = bounds.Height < OptionsStyle.Title.Height ? OptionsStyle.Body : OptionsStyle.Title;
				bool showName = bounds.Height >= font.Height + OptionsStyle.Small.Height + OptionsStyle.Px(6);
				Rectangle number = bounds;
				string title = (i + 1).ToString();
				if (_monitors[i].Primary) title += "P";
				if (showName)
				{
					number.Height -= OptionsStyle.Small.Height;
					Rectangle label = new Rectangle(bounds.Left + 4, number.Top + (number.Height + font.Height) / 2,
						bounds.Width - 8, OptionsStyle.Small.Height);
					TextRenderer.DrawText(e.Graphics, _names[i], OptionsStyle.Small, label, selected ? ink : OptionsStyle.Muted, flags);
				}
				TextRenderer.DrawText(e.Graphics, title, font, number, ink, flags);
			}
		}
	}
}
