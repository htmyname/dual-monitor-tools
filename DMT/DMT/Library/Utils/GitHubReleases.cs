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

namespace DMT.Library.Utils
{
	using System;
	using System.IO;
	using System.Linq;
	using System.Net;
	using System.Runtime.Serialization;
	using System.Runtime.Serialization.Json;

	static class GitHubReleases
	{
		[DataContract]
		sealed class Release
		{
			[DataMember(Name = "tag_name", IsRequired = true)] public string Tag { get; set; }
			[DataMember(Name = "draft", IsRequired = true)] public bool Draft { get; set; }
			[DataMember(Name = "prerelease", IsRequired = true)] public bool Prerelease { get; set; }
			[DataMember(Name = "assets")] public Asset[] Assets { get; set; }
		}

		[DataContract]
		sealed class Asset
		{
			[DataMember(Name = "name")] public string Name { get; set; }
			[DataMember(Name = "state")] public string State { get; set; }
			[DataMember(Name = "size")] public long Size { get; set; }
			[DataMember(Name = "digest")] public string Digest { get; set; }
		}

		public static HttpWebRequest CreateRequest(string url)
		{
			var request = (HttpWebRequest)WebRequest.Create(url);
			request.UserAgent = "DualMonitorTools/" + typeof(GitHubReleases).Assembly.GetName().Version.ToString(3);
			request.Accept = url == ProjectLinks.LatestReleaseApi ? "application/vnd.github+json" : "application/octet-stream";
			request.Timeout = request.ReadWriteTimeout = 30000;
			request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
			request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
			return request;
		}

		public static LatestVersion ReadLatest(Stream stream)
		{
			var release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
			if (release == null || release.Draft || release.Prerelease || string.IsNullOrEmpty(release.Tag))
				throw new InvalidDataException("GitHub did not return a stable release.");

			string tag = release.Tag;
			string number = tag.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? tag.Substring(1) : tag;
			Version version;
			if (!Version.TryParse(number, out version) || version.Build < 0 || version.ToString() != number)
				throw new InvalidDataException("Unrecognized GitHub release tag.");

			// Keep the release page usable if an MSI is missing or cannot be verified.
			string name = "DualMonitorTools-" + number + ".msi";
			var asset = (release.Assets ?? new Asset[0]).FirstOrDefault(a => a != null &&
				a.Name == name && a.State == "uploaded" && a.Size > 0 && a.Size <= 64 * 1024 * 1024 &&
				a.Digest != null && a.Digest.Length == 71 && a.Digest.StartsWith("sha256:", StringComparison.Ordinal) &&
				a.Digest.Skip(7).All(Uri.IsHexDigit));
			if (asset == null) return new LatestVersion(tag, version, null, 0, null);

			// Never launch an arbitrary URL from a release response.
			string url = ProjectLinks.Releases + "/download/" + tag + "/" + name;
			return new LatestVersion(tag, version, url, (int)asset.Size, asset.Digest.Substring(7));
		}
	}
}
