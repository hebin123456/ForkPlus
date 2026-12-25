using System;
using System.Timers;
using ForkPlus.Services;

namespace ForkPlus
{
	/// <summary>连续请求只执行最后一次。定时器到期后将回调投递到 UI 线程。</summary>
	public class DelayedAction<T> : IDisposable
	{
		private readonly Timer _timer;
		private readonly Action<T> _action;
		private readonly Action<Action> _post;
		private readonly object _lock = new object();
		private T _parameter;
		private long _generation;
		private bool _pending;
		private bool _disposed;

		public DelayedAction(Action<T> action, double delaySeconds = 0.01)
			: this(action, delaySeconds, callback => ServiceLocator.Dispatcher?.Post(callback))
		{
		}

		internal DelayedAction(Action<T> action, double delaySeconds, Action<Action> post)
		{
			_timer = new Timer(delaySeconds * 1000.0) { AutoReset = false };
			_timer.Elapsed += Timer_Elapsed;
			_action = action;
			_post = post;
		}

		public void InvokeWithDelay(T parameter)
		{
			lock (_lock)
			{
				if (_disposed)
				{
					return;
				}
				_timer.Stop();
				_parameter = parameter;
				_generation++;
				_pending = true;
				_timer.Start();
			}
		}

		public void InvokeNow(T parameter)
		{
			lock (_lock)
			{
				if (_disposed)
				{
					return;
				}
				CancelPending();
				_parameter = parameter;
			}
			_action(parameter);
		}

		public void ReinvokeNow()
		{
			T parameter;
			lock (_lock)
			{
				if (_disposed)
				{
					return;
				}
				CancelPending();
				parameter = _parameter;
			}
			_action(parameter);
		}

		public void Cancel()
		{
			lock (_lock)
			{
				if (!_disposed)
				{
					CancelPending();
				}
			}
		}

		private void CancelPending()
		{
			_pending = false;
			_timer.Stop();
		}

		private void Timer_Elapsed(object sender, ElapsedEventArgs e)
		{
			long generation;
			lock (_lock)
			{
				// 单次定时器触发时已自动停止。若已重新启动，这是上一轮的事件。
				if (!_pending || _timer.Enabled)
				{
					return;
				}
				generation = _generation;
			}
			_post(() =>
			{
				T parameter;
				lock (_lock)
				{
					// Stop 无法撤回已排队的 UI 回调。旧回调不能抢跑或停止新定时器。
					if (!_pending || generation != _generation)
					{
						return;
					}
					_pending = false;
					parameter = _parameter;
				}
				_action(parameter);
			});
		}

		public void Dispose()
		{
			lock (_lock)
			{
				if (_disposed)
				{
					return;
				}
				_disposed = true;
				_pending = false;
				_timer.Dispose();
			}
		}
	}
}
