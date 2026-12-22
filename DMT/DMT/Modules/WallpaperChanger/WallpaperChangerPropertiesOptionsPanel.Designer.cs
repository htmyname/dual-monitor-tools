namespace DMT.Modules.WallpaperChanger
{
	using System.Windows.Forms;
	using DMT.Library.HotKeys;

	partial class WallpaperChangerPropertiesOptionsPanel
	{
		PictureBox picPreview;
		Label labelProperties;
		LinkLabel linkLabelProvider;
		LinkLabel linkLabelPhotographer;
		LinkLabel linkLabelSource;
		LinkLabel linkLabelDetails;
		LinkLabel linkLabelSourceSize;

		private void InitializeComponent()
		{
			labelProperties = Caption("No wallpaper generated yet.");
			AddRow(labelProperties);
			picPreview = new PictureBox { Name = "picPreview", SizeMode = PictureBoxSizeMode.CenterImage };
			AddRow(picPreview, null, 0, 152);
			AddRow("Provider", linkLabelProvider = new LinkLabel(), -148);
			AddRow("Source", linkLabelSource = new LinkLabel(), -148);
			AddRow("Photographer", linkLabelPhotographer = new LinkLabel(), -148);
			AddRow("Details", linkLabelDetails = new LinkLabel(), -148);
			AddRow("Image size", linkLabelSourceSize = new LinkLabel(), -148);
			foreach (var link in new[] { linkLabelProvider, linkLabelSource, linkLabelPhotographer, linkLabelDetails, linkLabelSourceSize })
			{
				link.LinkClicked += linkLabel_LinkClicked;
				link.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
				link.AutoEllipsis = true;
			}
			picPreview.MouseClick += picPreview_MouseClick;
			Load += WallpaperChangerPropertiesOptionsPanel_Load;
		}
	}
}
