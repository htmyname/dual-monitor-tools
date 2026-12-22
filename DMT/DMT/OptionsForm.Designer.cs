namespace DMT
{
	partial class OptionsForm
	{
		private System.ComponentModel.IContainer components = null;

		protected override void Dispose(bool disposing)
		{
			if (disposing && components != null)
			{
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		private void InitializeComponent()
		{
			components = new System.ComponentModel.Container();
			var resources = new System.ComponentModel.ComponentResourceManager(typeof(OptionsForm));
			AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
			Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
			MinimizeBox = false;
			Name = "OptionsForm";
			StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
			Text = "Dual Monitor Tools";
		}
	}
}
