using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ForkPlus.Git.Commands
{
	// Manual, automatic and workspace fetches can update the same refs through
	// different worktree paths. Keep a gate only while it has owners or waiters.
	internal sealed class FetchGate : IDisposable
	{
		private static readonly Dictionary<string, (SemaphoreSlim Gate, int Count)> Active = new(WorkspaceScanner.PathComparer);
		private readonly string _path;
		private readonly SemaphoreSlim _gate;
		private int _disposed;

		private FetchGate(string common)
		{
			_path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(common));
			lock (Active)
			{
				var current = Active.GetValueOrDefault(_path);
				_gate = current.Gate ?? new SemaphoreSlim(1, 1);
				Active[_path] = (_gate, current.Count + 1);
			}
		}

		internal static async Task<FetchGate> EnterAsync(string common, CancellationToken token)
		{
			var lease = new FetchGate(common);
			try
			{
				await lease._gate.WaitAsync(token).ConfigureAwait(false);
				return lease;
			}
			catch
			{
				lease.DropReference();
				throw;
			}
		}

		private void DropReference()
		{
			lock (Active)
			{
				int remaining = Active[_path].Count - 1;
				if (remaining > 0)
					Active[_path] = (_gate, remaining);
				else
				{
					Active.Remove(_path);
					_gate.Dispose();
				}
			}
		}

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
			_gate.Release();
			DropReference();
		}
	}
}
