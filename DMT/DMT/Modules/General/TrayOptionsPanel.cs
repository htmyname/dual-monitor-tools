// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Drawing;
	using System.Linq;
	using System.Windows.Forms;

	sealed class TrayOptionsPanel : SettingsPage
	{
		readonly MultiTray _tray;
		readonly CheckBox _master = Toggle("enableMultiTray", "Customize the native Windows tray (experimental)");
		readonly Label _status = Caption("");
		readonly Button _refresh = new Button { Text = "Refresh", Name = "refreshTray" };
		readonly DataGridView _grid = new DataGridView
		{
			Name = "trayApps", AccessibleName = "Apps by monitor",
			AllowUserToAddRows = false, AllowUserToDeleteRows = false,
			AllowUserToResizeRows = false, RowHeadersVisible = false,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
			MultiSelect = false, SelectionMode = DataGridViewSelectionMode.CellSelect,
			EditMode = DataGridViewEditMode.EditOnEnter
		};
		bool _loading;

		public TrayOptionsPanel(MultiTray tray)
		{
			_tray = tray;
			AddRow(_master);
			Hint("Select several monitors to copy an icon. Clear its original monitor to move it.");
			AddRow(_grid, null, 0, 248);
			_refresh.Click += delegate { tray.Refresh(); };
			_status.ForeColor = OptionsStyle.Muted;
			_status.Font = OptionsStyle.Small;
			AddRow(_status, _refresh, 110);
			Disclosure("Tray preferences", delegate
			{
				Hint("All apps also applies to new icons. Unchecked apps can stay in Windows’ hidden menu.");
				var reset = new Button { Text = "Reset to Windows defaults" };
				reset.Click += delegate { tray.Reset(); };
				AddRow(reset);
			});
			_grid.CurrentCellDirtyStateChanged += delegate
			{
				if (!_loading && _grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
			};
			_grid.CellValueChanged += Edit;
			_master.CheckedChanged += delegate { if (!_loading) _tray.Enable(_master.Checked); };
			tray.Updated += RefreshDisplays;
			Disposed += delegate { tray.Updated -= RefreshDisplays; };
			RefreshDisplays();
		}

		public void RefreshDisplays()
		{
			_loading = true;
			int top = _grid.FirstDisplayedScrollingRowIndex;
			_master.Checked = _tray.Enabled;
			_status.Text = !string.IsNullOrEmpty(_tray.Status) ? _tray.Status :
				_tray.Enabled ? "" : "Enable to load apps. Explorer may restart.";
			_refresh.Enabled = _grid.Enabled = _tray.Enabled && string.IsNullOrEmpty(_tray.Status);
			_grid.SuspendLayout();
			_grid.Rows.Clear();
			_grid.Columns.Clear();
			_grid.Columns.Add(new DataGridViewTextBoxColumn
			{
				HeaderText = "Application", ReadOnly = true, FillWeight = 170, MinimumWidth = Px(160),
				SortMode = DataGridViewColumnSortMode.NotSortable
			});
			string primary = Screen.PrimaryScreen.DeviceName;
			foreach (var display in _tray.Displays)
			{
				bool main = display.DeviceName == primary;
				var column = new DataGridViewCheckBoxColumn
				{
					HeaderText = display.Label.Split('·')[0].Trim() + (main ? " (primary)" : ""),
					Tag = display, MinimumWidth = Px(100), ToolTipText = display.Label,
					ReadOnly = !_tray.IsAvailable(display.DeviceName),
					SortMode = DataGridViewColumnSortMode.NotSortable
				};
				column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
				_grid.Columns.Add(column);
			}
			_grid.Columns[0].Frozen = true;
			_grid.Columns[0].HeaderText = _tray.Enabled ? "Application" : "Application (off)";
			AddLine("All apps", null);
			AddLine("Quick settings", null);
			foreach (var group in _tray.Icons.GroupBy(i => i.Key, StringComparer.OrdinalIgnoreCase)
				.OrderBy(g => g.First().Name, StringComparer.CurrentCultureIgnoreCase))
				AddLine(group.First().Name, group.First());
			LoadValues();
			if (top >= 0 && top < _grid.Rows.Count) _grid.FirstDisplayedScrollingRowIndex = top;
			_grid.ClearSelection();
			_grid.ResumeLayout();
			_loading = false;
		}

		void AddLine(string title, TrayApp item)
		{
			var row = _grid.Rows[_grid.Rows.Add()];
			row.Cells[0].Value = title;
			row.Tag = item;
			if (item == null) row.DefaultCellStyle.Font = OptionsStyle.Heading;
		}

		void LoadValues()
		{
			foreach (DataGridViewColumn column in _grid.Columns)
			{
				if (column.Index == 0) continue;
				var display = (NotificationPlacement.Display)column.Tag;
				bool primary = display.DeviceName == Screen.PrimaryScreen.DeviceName;
				var profile = _tray.Profile(display.Id);
				bool all = profile.NewApps == true;
				foreach (DataGridViewRow row in _grid.Rows)
				{
					var icon = row.Tag as TrayApp;
					if (icon == null) continue;
					bool show = profile.Shows(icon, primary);
					row.Cells[column.Index].Value = show;
					all &= show;
				}
				_grid[column.Index, 0].Value = all;
				_grid[column.Index, 1].Value = profile.QuickSettings ?? primary;
			}
		}

		void Edit(object sender, DataGridViewCellEventArgs e)
		{
			if (_loading || e.ColumnIndex < 1 || e.RowIndex < 0) return;
			var column = _grid.Columns[e.ColumnIndex];
			var display = (NotificationPlacement.Display)column.Tag;
			var profile = _tray.Profile(display.Id);
			bool show = object.Equals(_grid[e.ColumnIndex, e.RowIndex].Value, true);
			if (e.RowIndex == 0) profile.SetAll(show);
			else if (e.RowIndex == 1) profile.QuickSettings = show;
			else profile.Rules[((TrayApp)_grid.Rows[e.RowIndex].Tag).Key] = show;
			_loading = true;
			LoadValues();
			_loading = false;
			_tray.Save();
		}
	}
}
