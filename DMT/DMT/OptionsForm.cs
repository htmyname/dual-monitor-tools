#region copyright
// This file is part of Dual Monitor Tools which is a set of tools to assist
// users with multiple monitor setups.
// Copyright (C) 2015  Gerald Evans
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

namespace DMT
{
	using System;
	using System.Collections.Generic;
	using System.Drawing;
	using System.Linq;
	using System.Windows.Forms;
	using DMT.Modules;

	partial class OptionsForm : Form
	{
		readonly Panel _sidebar = new Panel();
		readonly Panel _tabs = new Panel();
		readonly Panel _content = new Panel();
		readonly Label _title = new Label();
		readonly ContextMenuStrip _advanced;
		readonly List<OptionsButton> _modules = new List<OptionsButton>();
		readonly Dictionary<ModuleOptionNodeBranch, ModuleOptionNodeLeaf> _lastPage =
			new Dictionary<ModuleOptionNodeBranch, ModuleOptionNodeLeaf>();
		ModuleOptionNodeBranch _module;
		ContainerControl _current;
		OptionsButton _menu;

		static int Px(int size) { return OptionsStyle.Px(size); }

		public OptionsForm(IModuleService moduleService)
		{
			InitializeComponent();
			SuspendLayout();
			BackColor = OptionsStyle.Surface;
			ForeColor = OptionsStyle.Ink;
			Font = OptionsStyle.Body;
			Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
			MinimumSize = new Size(Math.Min(Px(870), workArea.Width), Math.Min(Px(455), workArea.Height));
			ClientSize = new Size(Math.Min(Px(904), workArea.Width - Px(30)), Math.Min(Px(628), workArea.Height - Px(56)));

			_sidebar.BackColor = OptionsStyle.Sidebar;
			_sidebar.SetBounds(0, 0, Px(210), ClientSize.Height);
			_sidebar.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Bottom;
			_sidebar.TabIndex = 0;
			Controls.Add(_sidebar);
			var logo = new Label { Text = "\uE7F4", Font = OptionsStyle.Icons, ForeColor = OptionsStyle.Accent,
				TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(Px(18), Px(22), Px(30), Px(34)) };
			if (logo.Font.Name != "Segoe MDL2 Assets") logo.Text = "";
			_sidebar.Controls.Add(logo);
			_sidebar.Controls.Add(new Label { Text = "Dual Monitor Tools", Font = OptionsStyle.Heading, AutoSize = true, Location = new Point(Px(49), Px(29)) });
			var version = new Label { Text = "Version " + typeof(OptionsForm).Assembly.GetName().Version.ToString(3),
				Font = OptionsStyle.Small, ForeColor = OptionsStyle.Muted, AutoSize = true,
				Location = new Point(Px(24), ClientSize.Height - Px(40)), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
			_sidebar.Controls.Add(version);

			foreach (var branch in moduleService.GetOptionNodes().Cast<ModuleOptionNodeBranch>())
			{
				var button = new OptionsButton(branch.Name, ButtonKind.Navigation, branch.Glyph);
				button.Tag = branch;
				button.Name = "module" + branch.Name.Replace(" ", "");
				button.SetBounds(Px(12), Px(82 + _modules.Count * 48), Px(186), Px(42));
				button.TabIndex = _modules.Count;
				button.Click += delegate { SelectModule((ModuleOptionNodeBranch)button.Tag); };
				_modules.Add(button);
				_sidebar.Controls.Add(button);
			}

			int left = _sidebar.Width + Px(30);
			int width = ClientSize.Width - left - Px(30);
			_title.Font = OptionsStyle.Title;
			_title.SetBounds(left - Px(3), Px(20), width, Px(45));
			Controls.Add(_title);
			_tabs.SetBounds(left, Px(72), width, Px(42));
			_tabs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
			_tabs.TabIndex = 1;
			Controls.Add(_tabs);
			_advanced = new ContextMenuStrip(components) { Font = OptionsStyle.Body, ShowImageMargin = false };
			_content.TabIndex = 2;
			_content.AutoScroll = true;
			_content.SetBounds(left, Px(130), width, ClientSize.Height - Px(203));
			_content.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
			_content.Resize += delegate { SizePage(); };
			Controls.Add(_content);
			Resize += delegate
			{
				// AutoScroll can still reflect the previous page width after anchoring.
				if (_content.HorizontalScroll.Visible) _content.PerformLayout();
			};

			var line = new Panel { Height = 1, Width = width, Left = left, Top = ClientSize.Height - Px(64),
				BackColor = OptionsStyle.Rule, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
			Controls.Add(line);
			var close = new OptionsButton("Close", ButtonKind.Primary) { Name = "buttonClose", TabIndex = 4, DialogResult = DialogResult.OK };
			close.SetBounds(left + width - Px(96), ClientSize.Height - Px(50), Px(96), Px(34));
			close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
			Controls.Add(close);
			CancelButton = close;
			ResumeLayout();
			Load += delegate { SelectModule((ModuleOptionNodeBranch)_modules[0].Tag); };
		}

		void SelectModule(ModuleOptionNodeBranch module)
		{
			if (_module == module) return;
			_module = module;
			_title.Text = module.Name;
			foreach (var button in _modules) button.Selected = button.Tag == module;

			_tabs.SuspendLayout();
			while (_tabs.Controls.Count > 0) _tabs.Controls[0].Dispose();
			while (_advanced.Items.Count > 0) _advanced.Items[0].Dispose();
			_menu = null;
			int left = 0;
			foreach (ModuleOptionNodeLeaf page in module.Nodes)
			{
				if (page.Advanced)
				{
					var item = new ToolStripMenuItem(page.Name) { Tag = page };
					item.Click += delegate { SelectPage((ModuleOptionNodeLeaf)item.Tag); };
					_advanced.Items.Add(item);
				}
				else
				{
					var tab = new OptionsButton(page.Name, ButtonKind.Tab) { Tag = page, TabIndex = _tabs.Controls.Count };
					int width = TextRenderer.MeasureText(page.Name, OptionsStyle.Heading).Width + Px(22);
					tab.SetBounds(left, 0, width, _tabs.Height);
					tab.Click += delegate { SelectPage((ModuleOptionNodeLeaf)tab.Tag); };
					_tabs.Controls.Add(tab);
					left += width + Px(5);
				}
			}
			if (_advanced.Items.Count > 0)
			{
				_menu = new OptionsButton("Advanced", ButtonKind.Menu) { Name = "advancedMenu", TabIndex = _tabs.Controls.Count };
				_menu.Anchor = AnchorStyles.Top | AnchorStyles.Right;
				_menu.Click += delegate { _advanced.Show(_menu, new Point(0, _menu.Height)); };
				_tabs.Controls.Add(_menu);
			}
			_tabs.Visible = module.Nodes.Count > 1;
			_tabs.ResumeLayout();
			ModuleOptionNodeLeaf selected;
			if (!_lastPage.TryGetValue(module, out selected)) selected = module.Nodes[0];
			SelectPage(selected);
		}

		void SelectPage(ModuleOptionNodeLeaf page)
		{
			_lastPage[_module] = page;
			foreach (OptionsButton tab in _tabs.Controls) tab.Selected = tab.Tag == page;
			if (_menu != null)
			{
				_menu.Selected = page.Advanced;
				_menu.Text = page.Advanced ? page.Name : "Advanced";
				_menu.AccessibleName = page.Advanced ? "Advanced, " + page.Name : "Advanced";
				int width = TextRenderer.MeasureText(_menu.Text, OptionsStyle.Heading).Width + Px(36);
				_menu.SetBounds(_tabs.Width - width, 0, width, _tabs.Height);
			}

			var panel = page.OptionPanel;
			if (_current == panel) return;
			_content.SuspendLayout();
			if (_current != null)
			{
				_current.Hide();
				var previous = _current as SettingsPage;
				if (previous != null && previous.Footer != null) previous.Footer.Hide();
			}
			_content.AutoScrollPosition = Point.Empty;
			_content.Top = _module.Nodes.Count > 1 ? Px(130) : Px(78);
			_content.Height = ClientSize.Height - _content.Top - Px(73);
			_current = panel;
			var settings = panel as SettingsPage;
			if (settings != null && settings.Footer != null)
			{
				var footer = settings.Footer;
				if (footer.Parent == null)
				{
					footer.SetBounds(_content.Left, ClientSize.Height - Px(50), _content.Width - Px(106), Px(34));
					footer.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
					footer.TabIndex = 3;
					OptionsStyle.StyleControls(footer);
					Controls.Add(footer);
				}
				footer.Show();
			}
			if (panel.Parent == null)
			{
				panel.Visible = false;
				panel.BackColor = OptionsStyle.Surface;
				panel.ForeColor = OptionsStyle.Ink;
				panel.Font = panel is SettingsPage ? OptionsStyle.Body : OptionsStyle.Small;
				OptionsStyle.StyleControls(panel);
				_content.Controls.Add(panel);
				if (!(panel is SettingsPage))
					panel.MinimumSize = new Size(Px(555), panel.Controls.OfType<DataGridView>().Any() ? Px(220) : panel.Height);
			}
			panel.Location = Point.Empty;
			SizePage();
			panel.Show();
			_content.ResumeLayout(true);
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			base.OnFormClosing(e);
			if (!e.Cancel && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None))
				e.Cancel = _content.Controls.OfType<SettingsPage>().Any(page => !page.ConfirmClose());
		}

		void SizePage()
		{
			if (_current == null) return;
			int width = _content.Width - SystemInformation.VerticalScrollBarWidth - Px(3);
			_current.Width = Math.Max(_current.MinimumSize.Width, width);
			if (!(_current is SettingsPage))
				_current.Height = Math.Max(_current.MinimumSize.Height, _content.ClientSize.Height - SystemInformation.HorizontalScrollBarHeight);
		}
	}
}
