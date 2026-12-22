// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Windows.Forms;

	sealed class NotificationOptionsPanel : SettingsPage
	{
		readonly NotificationPlacement _settings;
		readonly ComboBox _default = Choice("defaultMonitor");
		readonly ComboBox _fallback = Choice("appMonitor");
		readonly ComboBox _sender = new ComboBox { Name = "sender", MaxLength = 200 };
		readonly TextBox _process = new TextBox { Name = "processName", MaxLength = 255 };
		readonly Button _save = new Button { Name = "saveRule", Text = "Save app default" };
		readonly Button _remove = new Button { Name = "removeRule", Text = "Remove" };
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
			Disclosure("App defaults", delegate
			{
				Hint("Used when the app is hidden, minimized or window tracking is off.");
				AddRow("App name", _sender, -192);
				Hint("Pick a recent sender or type the name shown on its notification.", 28);
				AddRow("Monitor", _fallback, -192);
				AddExecutableRow("Executable (optional)", _process);
				Hint("Enter the .exe name if DMT can’t match the window automatically.", 28);
				AddRow(_save, _remove, 115);
			});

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
			_sender.DropDown += delegate { RefreshSenders(); };
			_sender.TextChanged += delegate { if (!_refreshing) LoadRule(); };
			_fallback.SelectedIndexChanged += delegate { if (!_refreshing) UpdateButtons(); };
			_process.TextChanged += delegate { if (!_refreshing) UpdateButtons(); };
			_save.Click += delegate
			{
				settings.SaveRule(_sender.Text, _process.Text, Selected(_fallback));
				LoadRule();
			};
			_remove.Click += delegate
			{
				settings.SaveRule(_sender.Text, "", null);
				_sender.Text = "";
				LoadRule();
			};
			LoadRule();
		}

		void RefreshSenders()
		{
			_refreshing = true;
			string text = _sender.Text;
			_sender.BeginUpdate();
			_sender.Items.Clear();
			foreach (var rule in _settings.Rules) _sender.Items.Add(rule.Sender);
			foreach (string name in _settings.Recent)
				if (_settings.RuleFor(name) == null) _sender.Items.Add(name);
			_sender.Text = text;
			_sender.EndUpdate();
			_refreshing = false;
		}

		void LoadRule()
		{
			var rule = _settings.RuleFor(_sender.Text.Trim());
			_refreshing = true;
			Fill(_fallback, rule == null ? NotificationPlacement.UseDefault : rule.Target);
			_process.Text = rule == null ? "" : rule.ProcessName;
			_refreshing = false;
			UpdateButtons();
		}

		void UpdateButtons()
		{
			string sender = _sender.Text.Trim();
			var rule = _settings.RuleFor(sender);
			bool saved = rule != null && rule.Target == Selected(_fallback) && rule.ProcessName == _process.Text.Trim();
			_save.Enabled = sender.Length > 0 && !saved;
			_save.Text = saved ? "Saved" : "Save app default";
			_remove.Enabled = rule != null;
		}

		public void RefreshDisplays()
		{
			_refreshing = true;
			Fill(_default, _settings.Target);
			Fill(_fallback, Selected(_fallback));
			_refreshing = false;
		}

		static string Selected(ComboBox box)
		{
			var display = box.SelectedItem as NotificationPlacement.Display;
			return display == null ? NotificationPlacement.Primary : display.Id;
		}

		void Fill(ComboBox box, string selected)
		{
			box.BeginUpdate();
			box.Items.Clear();
			if (box == _fallback)
				box.Items.Add(new NotificationPlacement.Display { Id = NotificationPlacement.UseDefault, Label = "Default monitor" });
			box.Items.Add(new NotificationPlacement.Display { Id = NotificationPlacement.Primary, Label = "Primary monitor" });
			box.Items.Add(new NotificationPlacement.Display { Id = NotificationPlacement.UnderCursor, Label = "Monitor under cursor" });
			foreach (var display in _settings.Displays) box.Items.Add(display);
			foreach (NotificationPlacement.Display display in box.Items)
				if (display.Id == selected) box.SelectedItem = display;
			if (box.SelectedIndex == -1)
				box.SelectedIndex = box.Items.Add(new NotificationPlacement.Display { Id = selected, Label = "Disconnected monitor" });
			box.EndUpdate();
		}
	}
}
