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
	using System.Security.Cryptography;

	sealed class LatestVersion
	{
		readonly int _size;
		readonly string _sha256;

		public Version Version { get; private set; }
		public string DownloadPage { get; private set; }
		public string MsiInstaller { get; private set; }

		internal LatestVersion(string tag, Version version, string installer, int size, string sha256)
		{
			Version = version;
			DownloadPage = ProjectLinks.Releases + "/tag/" + tag;
			MsiInstaller = installer;
			_size = size;
			_sha256 = sha256;
		}

		public bool IsNewerThan(Version installed)
		{
			// Assembly versions have a fourth field. Tags usually omit a zero revision.
			return Normalize(Version) > Normalize(installed);
		}

		static Version Normalize(Version value)
		{
			return new Version(value.Major, value.Minor, Math.Max(0, value.Build), Math.Max(0, value.Revision));
		}

		public byte[] ReadInstaller(Stream stream)
		{
			if (MsiInstaller == null) throw new InvalidOperationException("No verified installer is available.");
			using (var reader = new BinaryReader(stream))
			using (var hash = SHA256.Create())
			{
				var bytes = reader.ReadBytes(_size);
				if (bytes.Length != _size || stream.ReadByte() != -1)
					throw new InvalidDataException("The installer size does not match the GitHub release.");
				string digest = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
				if (!string.Equals(digest, _sha256, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException("The installer checksum does not match the GitHub release.");
				return bytes;
			}
		}
	}
}
