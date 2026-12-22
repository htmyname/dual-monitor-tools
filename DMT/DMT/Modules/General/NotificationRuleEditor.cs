// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.Modules.General
{
	using System;
	using System.Drawing;
	using System.IO;
	using System.Windows.Forms;

	// Edit a copy. Only a successful save or a confirmed removal changes the list.
	sealed class NotificationRuleEditor : Form
	{
		readonly NotificationPlacement _settings;
		readonly NotificationRule _original;
		readonly Fields _fields;
		readonly Button _save = new Button { Name = "saveRule" };
		readonly Label _error = new Label { ForeColor = OptionsStyle.Muted, AutoEllipsis = true, UseMnemonic = false };

		public string SavedName { get; private set; }

		sealed class Fields : SettingsPage
		{
			public readonly ComboBox Sender = new ComboBox { Name = "sender", MaxLength = 200 };
			public readonly TextBox Process = new TextBox { Name = "processName", MaxLength = 255 };
			public readonly ComboBox Monitor = Choice("appMonitor");

			public Fields(NotificationPlacement settings, NotificationRule rule)
			{
				foreach (string recent in settings.Recent)
					if (settings.RuleFor(recent) == null) Sender.Items.Add(recent);
				Sender.Text = rule == null ? "" : rule.Sender;
				Process.Text = rule == null ? "" : rule.ProcessName;
				NotificationOptionsPanel.Fill(Monitor, settings, rule == null ? NotificationPlacement.UseDefault : rule.Target, true);

				AddRow("App name", Sender, -192);
				Hint("Choose a recent sender or enter the name shown on the notification.", 30);
				AddExecutableRow("Executable (optional)", Process, name =>
				{
					if (string.IsNullOrWhiteSpace(Sender.Text)) Sender.Text = Path.GetFileNameWithoutExtension(name);
				});
				AddRow("Fallback monitor", Monitor, -192);
				Hint("Used when the window is hidden, minimized or window tracking is off.", 30);
				ArrangeRows();
			}
		}

		public NotificationRuleEditor(NotificationPlacement settings, NotificationRule original)
		{
			_settings = settings;
			_original = original;
			Text = original == null ? "Add notification app" : "Edit notification app";
			Name = "notificationRuleEditor";
			AutoScaleMode = AutoScaleMode.None;
			Font = OptionsStyle.Body;
			BackColor = OptionsStyle.Surface;
			ForeColor = OptionsStyle.Ink;
			FormBorderStyle = FormBorderStyle.FixedDialog;
			StartPosition = FormStartPosition.CenterParent;
			MaximizeBox = MinimizeBox = ShowIcon = ShowInTaskbar = false;
			_fields = new Fields(settings, original) { Location = new Point(Px(20), Px(12)) };
			int width = _fields.Width;
			_error.SetBounds(Px(22), _fields.Bottom + Px(4), width, Px(30));
			int y = _error.Bottom + Px(4);
			_save.Text = original == null ? "Add app" : "Save changes";
			_save.SetBounds(Px(20) + width - Px(140), y, Px(140), Px(34));
			var cancel = new Button { Name = "cancelRule", Text = "Cancel", DialogResult = DialogResult.Cancel };
			cancel.SetBounds(_save.Left - Px(112), y, Px(100), Px(34));
			Controls.AddRange(new Control[] { _fields, _error, cancel, _save });
			if (original != null)
			{
				var remove = new Button { Name = "removeRule", Text = "Remove…" };
				remove.SetBounds(Px(20), y, Px(108), Px(34));
				remove.Click += delegate
				{
					if (MessageBox.Show(this, "Remove the saved settings for " + original.Sender + "?",
						"Remove notification app", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
						MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
					settings.RemoveRule(original);
					DialogResult = DialogResult.OK;
				};
				Controls.Add(remove);
			}
			ClientSize = new Size(width + Px(40), _save.Bottom + Px(18));
			AcceptButton = _save;
			CancelButton = cancel;
			OptionsStyle.StyleControls(this);
			_fields.Sender.TextChanged += delegate { ValidateName(); };
			_save.Click += delegate
			{
				string name = _fields.Sender.Text.Trim();
				if (!settings.SaveRule(original, name, _fields.Process.Text, NotificationOptionsPanel.Selected(_fields.Monitor)))
				{
					ValidateName();
					return;
				}
				SavedName = name;
				DialogResult = DialogResult.OK;
			};
			ValidateName();
		}

		static int Px(int n) { return OptionsStyle.Px(n); }

		void ValidateName()
		{
			string name = _fields.Sender.Text.Trim();
			var existing = _settings.RuleFor(name);
			bool conflict = existing != null && existing != _original;
			_error.Text = conflict ? "This app already has a rule. Edit it in the saved list." : "";
			_save.Enabled = name.Length > 0 && !conflict;
		}

		public void RefreshDisplays()
		{
			NotificationOptionsPanel.Fill(_fields.Monitor, _settings, NotificationOptionsPanel.Selected(_fields.Monitor), true);
		}
	}
}
