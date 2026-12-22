// Part of the independent Dual Monitor Tools fork. GPL-3.0-or-later.
namespace DMT.UnitTests
{
	using System;
	using System.Collections.ObjectModel;
	using System.IO;
	using System.Runtime.Serialization;
	using System.Text;
	using DMT.Library.Utils;
	using DMT.Modules.Launcher;
	using NUnit.Framework;

	[TestFixture]
	public class GitHubReleases_Test
	{
		const string Tag = "v2.13.13";
		const string Installer = "DualMonitorTools-2.13.13.msi";
		const string Digest = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

		static MemoryStream Bytes(string text)
		{
			return new MemoryStream(Encoding.UTF8.GetBytes(text));
		}

		static LatestVersion Parse(string tag = Tag, string name = Installer, string digest = Digest,
			string state = "uploaded", string flags = "\"draft\":false,\"prerelease\":false")
		{
			using (var stream = Bytes("{\"tag_name\":\"" + tag + "\"," + flags +
				",\"html_url\":\"https://example.invalid/\",\"assets\":[" +
				"{\"name\":\"other.msi\"},{\"name\":\"" + name + "\",\"state\":\"" + state +
				"\",\"browser_download_url\":\"https://example.invalid/bad.msi\",\"size\":3,\"digest\":\"" +
				digest + "\"}]}"))
				return GitHubReleases.ReadLatest(stream);
		}

		[Test]
		public void UsesOnlyTheForkAndTheMatchingVersionedAsset()
		{
			var request = GitHubReleases.CreateRequest(ProjectLinks.LatestReleaseApi);
			Assert.AreEqual("https://api.github.com/repos/htmyname/dual-monitor-tools/releases/latest", request.RequestUri.AbsoluteUri);
			StringAssert.StartsWith("DualMonitorTools/", request.UserAgent);
			var release = Parse();
			Assert.AreEqual("https://github.com/htmyname/dual-monitor-tools/releases/tag/v2.13.13", release.DownloadPage);
			Assert.AreEqual(ProjectLinks.Releases + "/download/" + Tag + "/" + Installer, release.MsiInstaller);
			CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("abc"), release.ReadInstaller(Bytes("abc")));
		}

		[TestCase("v2.13.13", "2.13.9.0", true)]
		[TestCase("2.13.13", "2.13.13.0", false)]
		[TestCase("v2.13.13.0", "2.13.13", false)]
		[TestCase("v2.13.13.1", "2.13.13.0", true)]
		[TestCase("v2.13.13", "2.13.14.0", false)]
		public void ComparesNumericVersions(string tag, string installed, bool newer)
		{
			Assert.AreEqual(newer, Parse(tag).IsNewerThan(new Version(installed)));
		}

		[TestCase("v2.13")]
		[TestCase("v2.13.14-rc1")]
		[TestCase("v2.13.14/other")]
		[TestCase("")]
		public void RejectsNonReleaseTags(string tag)
		{
			Assert.Throws<InvalidDataException>(() => Parse(tag));
		}

		[Test]
		public void SkipsDraftsPreviewsAndIncompleteResponses()
		{
			Assert.Throws<InvalidDataException>(() => Parse(flags: "\"draft\":true,\"prerelease\":false"));
			Assert.Throws<InvalidDataException>(() => Parse(flags: "\"draft\":false,\"prerelease\":true"));
			Assert.Throws<SerializationException>(() => GitHubReleases.ReadLatest(Bytes("{}")));
			Assert.IsNull(GitHubReleases.ReadLatest(Bytes("{\"tag_name\":\"v2.13.13\",\"draft\":false,\"prerelease\":false}")).MsiInstaller);
		}

		[Test]
		public void KeepsOnlyTheReleasePageWhenAnAssetCannotBeVerified()
		{
			foreach (var release in new[] { Parse(name: "DualMonitorTools-2.13.12.msi"),
				Parse(digest: ""), Parse(digest: "sha256:" + new string('n', 64)), Parse(state: "starter") })
			{
				Assert.IsNull(release.MsiInstaller);
				Assert.AreEqual(ProjectLinks.Releases + "/tag/" + Tag, release.DownloadPage);
				Assert.Throws<InvalidOperationException>(() => release.ReadInstaller(Bytes("abc")));
			}
		}

		[TestCase("ab")]
		[TestCase("abc!")]
		[TestCase("abd")]
		public void RejectsIncompleteExtendedOrChangedInstallers(string body)
		{
			Assert.Throws<InvalidDataException>(() => Parse().ReadInstaller(Bytes(body)));
		}

		[Test]
		public void MigratesOnlyTheOriginalHelpShortcut()
		{
			const string old = "http://dualmonitortool.sourceforge.net";
			var shortcuts = new Collection<MagicWord> {
				new MagicWord("Help", old), new MagicWord("Help", old + "/manual.html"),
				new MagicWord("Help", "https://example.org"), new MagicWord("Other", old),
				new MagicWord("Help", old) { Parameters = "custom" }
			};
			new MagicWords(null).Merge(shortcuts);
			Assert.AreEqual(ProjectLinks.Help, shortcuts[0].Filename);
			Assert.AreEqual(old + "/manual.html", shortcuts[1].Filename);
			Assert.AreEqual("https://example.org", shortcuts[2].Filename);
			Assert.AreEqual(old, shortcuts[3].Filename);
			Assert.AreEqual(old, shortcuts[4].Filename);
		}
	}
}
