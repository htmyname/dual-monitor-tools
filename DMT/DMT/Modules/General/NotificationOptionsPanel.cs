// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Windows.Forms;

	sealed class NotificationOptionsPanel : SettingsPage
	{
		readonly NotificationPlacement _settings;
		readonly ComboBox _default = Choice("defaultMonitor");
		readonly Panel _list = new Panel();
		readonly DataGridView _rules = new DataGridView
		{
			Name = "savedApps", AccessibleName = "Saved notification apps",
			AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false,
			ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, ReadOnly = true
		};
		readonly Label _heading = Caption("App defaults");
		readonly Label _empty = Caption("No saved apps. Add an app to choose its fallback monitor.");
		NotificationRuleEditor _editor;
		readonly Label _status = Caption("");
		bool _refreshing;

		public NotificationOptionsPanel(NotificationPlacement settings, Action test)
		{
			_settings = settings;
			var enabled = Toggle("enableNotifications", "Move Windows notifications");
			enabled.Checked = settings.Enabled;
			AddRow(enabled);
			var follow = Toggle("followWindow", "Follow the sending app’s window");
			follow.Checked = settings.Follow;
			AddRow(follow);
			AddRow("Default monitor", _default, -192);

			var position = Choice("position");
			position.Items.AddRange(new object[] { "Top left", "Top center", "Top right", "Middle left",
				"Center", "Middle right", "Bottom left", "Bottom center", "Bottom right" });
			position.SelectedIndex = settings.Position;
			AddRow("Position", position, -192);
			_heading.Font = OptionsStyle.Heading;
			var add = new Button { Name = "addRule", Text = "Add app…" };
			add.Click += delegate { EditRule(null); };
			AddRow(_heading, add, 115);
			_rules.RowTemplate.Height = Px(26);
			_rules.Columns.Add(Column("Application", 33));
			_rules.Columns.Add(Column("Executable", 28));
			_rules.Columns.Add(Column("Monitor", 39));
			_rules.Columns.Add(new DataGridViewLinkColumn
			{
				Name = "editRule", HeaderText = "", AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
				Width = Px(72), Text = "Edit", UseColumnTextForLinkValue = true, TrackVisitedState = false,
				LinkBehavior = LinkBehavior.HoverUnderline, LinkColor = OptionsStyle.Accent,
				DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
			});
			_rules.CellContentClick += delegate(object sender, DataGridViewCellEventArgs e)
			{
				if (e.ColumnIndex == _rules.Columns["editRule"].Index) EditRow(e.RowIndex);
			};
			_rules.CellDoubleClick += delegate(object sender, DataGridViewCellEventArgs e)
			{
				if (e.ColumnIndex != _rules.Columns["editRule"].Index) EditRow(e.RowIndex);
			};
			_rules.KeyDown += delegate(object sender, KeyEventArgs e)
			{
				if (e.KeyCode != Keys.Enter || _rules.CurrentRow == null) return;
				e.SuppressKeyPress = true;
				EditRow(_rules.CurrentRow.Index);
			};
			_empty.ForeColor = OptionsStyle.Muted;
			_empty.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
			_empty.Dock = _rules.Dock = DockStyle.Fill;
			_list.Controls.AddRange(new Control[] { _empty, _rules });
			AddRow(_list);

			var horizontal = Number("horizontalMargin", 0, NotificationLayout.MaxMargin);
			var vertical = Number("verticalMargin", 0, NotificationLayout.MaxMargin);
			horizontal.Value = settings.Horizontal;
			vertical.Value = settings.Vertical;
			Disclosure("Margins", delegate
			{
				AddRow("Horizontal (px)", horizontal, 112);
				AddRow("Vertical (px)", vertical, 112);
			});
			Action align = delegate
			{
				horizontal.Enabled = position.SelectedIndex % 3 != 1;
				vertical.Enabled = position.SelectedIndex / 3 != 1;
			};
			align();
			position.SelectedIndexChanged += delegate { settings.Position = position.SelectedIndex; align(); };
			horizontal.ValueChanged += delegate { settings.Horizontal = (int)horizontal.Value; };
			vertical.ValueChanged += delegate { settings.Vertical = (int)vertical.Value; };

			var preview = new Button { Name = "testNotification", Text = "Show test notification" };
			preview.Click += delegate { test(); };
			_status.ForeColor = OptionsStyle.Muted;
			_status.Font = OptionsStyle.Small;
			AddRow(_status, preview, 190, 50);
			Action state = delegate
			{
				preview.Enabled = settings.Enabled;
				_status.Text = settings.StartFailed ? "Couldn’t start. Try enabling again." : "";
			};
			state();
			enabled.CheckedChanged += delegate
			{
				settings.Enable(enabled.Checked);
				state();
			};
			follow.CheckedChanged += delegate { settings.Follow = follow.Checked; };
			RefreshDisplays();
			_default.SelectedIndexChanged += delegate { if (!_refreshing) settings.Target = Selected(_default); };
		}

		static DataGridViewColumn Column(string title, int weight)
		{
			return new DataGridViewTextBoxColumn
			{
				HeaderText = title, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable
			};
		}

		void EditRow(int index)
		{
			if (index >= 0 && index < _rules.Rows.Count) EditRule((NotificationRule)_rules.Rows[index].Tag);
		}

		void EditRule(NotificationRule rule)
		{
			using (var editor = new NotificationRuleEditor(_settings, rule))
			{
				_editor = editor;
				try
				{
					if (editor.ShowDialog(FindForm()) == DialogResult.OK) ShowRules(editor.SavedName);
				}
				finally { _editor = null; }
			}
		}

		void ShowRules(string selected)
		{
			_rules.Rows.Clear();
			foreach (var rule in _settings.Rules)
			{
				string process = string.IsNullOrEmpty(rule.ProcessName) ? "Automatic" : rule.ProcessName;
				var row = _rules.Rows[_rules.Rows.Add(rule.Sender, process, DisplayLabel(_settings, rule.Target))];
				row.Tag = rule;
				if (rule.Sender == selected) _rules.CurrentCell = row.Cells[0];
			}
			_heading.Text = "App defaults (" + _rules.Rows.Count + ")";
			_empty.Visible = _rules.Rows.Count == 0;
			_rules.Visible = _rules.Rows.Count != 0;
			SetRowHeight(_list, _rules.Rows.Count == 0 ? 42 : 34 + 26 * Math.Min(_rules.Rows.Count, 6));
			if (selected == null) _rules.ClearSelection();
		}

		public void RefreshDisplays()
		{
			_refreshing = true;
			Fill(_default, _settings, _settings.Target, false);
			_refreshing = false;
			ShowRules(null);
			if (_editor != null) _editor.RefreshDisplays();
		}

		internal static string Selected(ComboBox box)
		{
			return ((NotificationPlacement.Display)box.SelectedItem).Id;
		}

		static string DisplayLabel(NotificationPlacement settings, string id)
		{
			switch (id)
			{
				case NotificationPlacement.UseDefault: return "Default monitor";
				case NotificationPlacement.Primary: return "Primary monitor";
				case NotificationPlacement.UnderCursor: return "Monitor under cursor";
			}
			foreach (var display in settings.Displays)
				if (display.Id == id) return display.Label;
			return "Disconnected monitor";
		}

		internal static void Fill(ComboBox box, NotificationPlacement settings, string selected, bool app)
		{
			box.BeginUpdate();
			box.Items.Clear();
			Action<string> add = id => box.Items.Add(new NotificationPlacement.Display { Id = id, Label = DisplayLabel(settings, id) });
			if (app) add(NotificationPlacement.UseDefault);
			add(NotificationPlacement.Primary);
			add(NotificationPlacement.UnderCursor);
			foreach (var display in settings.Displays) box.Items.Add(display);
			foreach (NotificationPlacement.Display display in box.Items)
				if (display.Id == selected) box.SelectedItem = display;
			if (box.SelectedIndex == -1)
				box.SelectedIndex = box.Items.Add(new NotificationPlacement.Display { Id = selected, Label = DisplayLabel(settings, selected) });
			box.EndUpdate();
		}
	}
}
