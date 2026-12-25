using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Xunit;

namespace ForkPlus.Tests
{
	public class DelayedActionTests
	{
		[Fact]
		public void StaleUiCallbackCannotRunOrSuppressNewRequest()
		{
			using var queue = new BlockingCollection<Action>();
			var received = new List<string>();
			using var action = new DelayedAction<string>(received.Add, 0.005, queue.Add);
			action.InvokeWithDelay("before");
			Assert.True(queue.TryTake(out var stale, 5000));
			action.InvokeWithDelay("after");
			stale();
			Assert.Empty(received);
			Assert.True(queue.TryTake(out var current, 5000));
			current();
			Assert.Equal(new[] { "after" }, received);
		}

		[Fact]
		public void CancelImmediateAndDisposeInvalidateQueuedWork()
		{
			using var queue = new BlockingCollection<Action>();
			var received = new List<int>();
			using var action = new DelayedAction<int>(received.Add, 0.005, queue.Add);
			Action Schedule(int value)
			{
				action.InvokeWithDelay(value);
				Assert.True(queue.TryTake(out var callback, 5000));
				return callback;
			}

			var canceled = Schedule(1);
			action.Cancel();
			canceled();
			var superseded = Schedule(2);
			action.InvokeNow(3);
			superseded();
			var repeated = Schedule(4);
			action.ReinvokeNow();
			repeated();
			var disposed = Schedule(5);
			action.Dispose();
			disposed();
			Assert.Equal(new[] { 3, 4 }, received);
		}
	}
}
