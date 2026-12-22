namespace DMT.Modules.General
{
	using System.Drawing;
	using System.Windows.Forms;

	partial class CheckUpdatesForm
	{
		Label labelStatus;
		Button buttonOpenDownload;
		Button buttonInstall;
		Button buttonCancel;

		void InitializeComponent()
		{
			SuspendLayout();
			AutoScaleMode = AutoScaleMode.None;
			Font = OptionsStyle.Body;
			BackColor = OptionsStyle.Surface;
			ForeColor = OptionsStyle.Ink;
			ClientSize = new Size(OptionsStyle.Px(448), OptionsStyle.Px(166));
			FormBorderStyle = FormBorderStyle.FixedDialog;
			MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
			StartPosition = FormStartPosition.CenterParent;
			Name = "CheckUpdatesForm";
			Text = "Dual Monitor Tools updates";

			var heading = new Label { Text = "GitHub releases", Font = OptionsStyle.Heading };
			heading.Bounds = BoundsFor(20, 18, 408, 24);
			labelStatus = new Label { Name = "labelStatus", Text = "Checking for updates…",
				AutoEllipsis = true, UseMnemonic = false, Bounds = BoundsFor(20, 48, 408, 54) };
			buttonOpenDownload = new Button { Name = "buttonOpenDownload", Text = "All releases",
				Bounds = BoundsFor(20, 112, 124, 34) };
			buttonInstall = new Button { Name = "buttonInstall", Text = "Download and install",
				Bounds = BoundsFor(154, 112, 168, 34), Visible = false };
			buttonCancel = new Button { Name = "buttonCancel", Text = "Cancel", DialogResult = DialogResult.Cancel,
				Bounds = BoundsFor(332, 112, 96, 34) };
			CancelButton = buttonCancel;
			buttonOpenDownload.Click += buttonOpenDownload_Click;
			buttonInstall.Click += buttonInstall_Click;
			Controls.AddRange(new Control[] { heading, labelStatus, buttonOpenDownload, buttonInstall, buttonCancel });
			OptionsStyle.StyleControls(this);
			ResumeLayout(false);
		}

		static Rectangle BoundsFor(int x, int y, int width, int height)
		{
			return new Rectangle(OptionsStyle.Px(x), OptionsStyle.Px(y), OptionsStyle.Px(width), OptionsStyle.Px(height));
		}
	}
}
