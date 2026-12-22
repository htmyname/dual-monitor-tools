using System.Diagnostics;
using DMT.Modules.Cursor;
using NUnit.Framework;

namespace DMT.UnitTests.Modules.Cursor
{
	[TestFixture]
	public class PrimaryReturnDelay_Test
	{
		long _now;
		PrimaryReturnDelay _delay;

		[SetUp]
		public void SetUp()
		{
			_now = 0;
			_delay = new PrimaryReturnDelay(() => _now);
		}

		[Test]
		public void StartingOnPrimaryDoesNotGrantFreeMovement()
		{
			_delay.Update(true, 10);
			Assert.IsFalse(_delay.IsActive);
		}

		[TestCase(1)]
		[TestCase(10)]
		[TestCase(300)]
		public void ReturnExpiresAtTheConfiguredDeadline(int seconds)
		{
			_delay.Update(false, seconds);
			_delay.Update(true, seconds);
			_now = seconds * Stopwatch.Frequency - 1;
			Assert.IsTrue(_delay.IsActive);
			_now++;
			Assert.IsFalse(_delay.IsActive);
		}

		[Test]
		public void RebuildingBarriersWithinPrimaryDoesNotExtendOrRestartDelay()
		{
			_delay.Update(false, 10);
			_delay.Update(true, 10);
			_now += 9 * Stopwatch.Frequency;
			_delay.Update(true, 10);
			Assert.IsTrue(_delay.IsActive);
			_now += Stopwatch.Frequency;
			Assert.IsFalse(_delay.IsActive);
			_delay.Update(true, 10);
			Assert.IsFalse(_delay.IsActive);
		}

		[Test]
		public void LeavingCancelsDelayAndNextReturnGetsTheFullDuration()
		{
			_delay.Update(false, 10);
			_delay.Update(true, 10);
			_now += 4 * Stopwatch.Frequency;
			_delay.Update(false, 10);
			Assert.IsFalse(_delay.IsActive);
			_delay.Update(false, 10);
			Assert.IsFalse(_delay.IsActive);
			_delay.Update(true, 10);
			_now += 9 * Stopwatch.Frequency;
			Assert.IsTrue(_delay.IsActive);
			_now += Stopwatch.Frequency;
			Assert.IsFalse(_delay.IsActive);
		}

		[Test]
		public void ResetDiscardsBothTheDeadlineAndThePreviousArea()
		{
			_delay.Update(false, 10);
			_delay.Update(true, 10);
			_delay.Reset();
			Assert.IsFalse(_delay.IsActive);
			_delay.Update(false, 10);
			_delay.Reset();
			_delay.Update(true, 10);
			Assert.IsFalse(_delay.IsActive);
		}
	}
}
