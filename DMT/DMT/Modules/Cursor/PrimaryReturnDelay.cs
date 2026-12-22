namespace DMT.Modules.Cursor
{
	using System;
	using System.Diagnostics;

	/// <summary>
	/// Tracks accepted crossings of the primary working area on the hooks thread.
	/// The barriers stay in place, so expiry needs no background timer.
	/// </summary>
	sealed class PrimaryReturnDelay
	{
		readonly Func<long> _timestamp;
		bool _onSecondary;
		long _expiresAt;

		public PrimaryReturnDelay(Func<long> timestamp)
		{
			_timestamp = timestamp;
		}

		public void Reset()
		{
			_onSecondary = false;
			_expiresAt = 0;
		}

		public void Update(bool onPrimary, int seconds)
		{
			if (!onPrimary)
			{
				_expiresAt = 0;
			}
			else if (_onSecondary)
			{
				_expiresAt = _timestamp() + seconds * Stopwatch.Frequency;
			}

			_onSecondary = !onPrimary;
		}

		public bool IsActive
		{
			get
			{
				if (_expiresAt != 0 && _timestamp() >= _expiresAt)
				{
					_expiresAt = 0;
				}
				return _expiresAt != 0;
			}
		}
	}
}
