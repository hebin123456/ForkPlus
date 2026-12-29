using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	internal sealed class WorkspaceEntry
	{
		internal string Path { get; }
		internal string Name { get; }
		internal bool IsLocked { get; set; }
		internal string LockReason { get; set; }
		internal string BranchName { get; set; }
		internal bool IsMain { get; set; }
		internal bool IsPrunable { get; set; }
		internal bool IsBare { get; set; }

		// Resolve locally on a worker: regular repositories only need a directory check.
		// Linked trees and submodules point to their Git directory via a .git file.
		internal string ResolveCommonDirectory()
		{
			string git = System.IO.Path.Combine(Path, ".git");
			if (Directory.Exists(git)) return git;
			if (!File.Exists(git)) return null;
			var result = new ReadGitDirectoryGitCommand().Execute(Path);
			return result.Succeeded ? System.IO.Path.TrimEndingDirectorySeparator(result.Result.commonGitDir) : null;
		}

		internal WorkspaceEntry(string path, string name = null)
		{
			Path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));
			Name = name ?? System.IO.Path.GetFileName(Path);
		}
	}

	internal sealed class WorkspaceStatus
	{
		internal WorkspaceEntry Entry { get; private set; }

		internal WorkspaceStatus ForEntry(WorkspaceEntry entry)
		{
			if (entry == Entry) return this;
			var copy = (WorkspaceStatus)MemberwiseClone();
			copy.Entry = entry;
			return copy;
		}
		internal string CommonDirectory { get; init; }
		internal string Branch { get; private set; }
		internal string Upstream { get; private set; }
		internal string Commit { get; private set; }
		internal int Ahead { get; private set; }
		internal int Behind { get; private set; }
		internal bool HasTrackingCounts { get; private set; }
		internal int Changed { get; private set; }
		internal int Staged { get; private set; }
		internal int Unstaged { get; private set; }
		internal int Untracked { get; private set; }
		internal int Conflicts { get; private set; }
		internal string Error { get; }
		internal bool IsGitMmRoot { get; init; }
		internal bool Strict { get; init; }
		internal bool CanFetch => CanOpen && !IsGitMmRoot;
		internal bool CanOpen => Error == null && !Entry.IsBare && !Entry.IsPrunable;
		internal int Priority => Conflicts > 0 ? 0 : !CanOpen ? 1 : Changed > 0 ? 2 : Ahead + Behind > 0 ? 3 : 4;
		internal string ChangeSignature { get; set; }
		private bool _skipSource;

		internal WorkspaceStatus(WorkspaceEntry entry, string error = null)
		{
			Entry = entry;
			Error = error;
		}

		internal static WorkspaceStatus FromHistory(WorkspaceEntry entry, GitMmSyncHistory.SavedState state) =>
			new(entry, state.Unavailable ? "Repository unavailable" : null)
			{
				Branch = state.Branch, Upstream = state.Upstream, Commit = state.Head, Staged = state.Staged,
				HasTrackingCounts = state.HasTrackingCounts, Ahead = state.Ahead, Behind = state.Behind,
				Unstaged = state.Unstaged, Untracked = state.Untracked, Conflicts = state.Conflicts,
				Changed = state.Changed, ChangeSignature = state.ChangeSignature
			};

		// Porcelain v2 -z emits one path per record except renames/copies, whose
		// second path is a separate, unprefixed field (even if it looks like a header).
		internal void Accept(ReadOnlySpan<char> field) => Accept(field, null);

		internal void Accept(ReadOnlySpan<char> field, IncrementalHash signature)
		{
			if (_skipSource)
			{
				_skipSource = false;
				AppendField(signature, field);
				return;
			}
			if (field.StartsWith("# branch.head ", StringComparison.Ordinal))
				Branch = field[14..].ToString();
			else if (field.StartsWith("# branch.oid ", StringComparison.Ordinal))
				Commit = field[13..].ToString();
			else if (field.StartsWith("# branch.upstream ", StringComparison.Ordinal))
				Upstream = field[18..].ToString();
			else if (field.StartsWith("# branch.ab +", StringComparison.Ordinal))
			{
				int split = field.IndexOf(" -", StringComparison.Ordinal);
				if (split > 13 && int.TryParse(field.Slice(13, split - 13), out int ahead)
					&& int.TryParse(field[(split + 2)..], out int behind))
				{
					Ahead = ahead;
					Behind = behind;
					HasTrackingCounts = true;
				}
			}
			else if (field.Length >= 2 && field[1] == ' ')
			{
				switch (field[0])
				{
					case '1':
					case '2':
						if (field.Length < 5) return;
						_skipSource = field[0] == '2';
						if (field[2] != '.') Staged++;
						if (field[3] != '.') Unstaged++;
						break;
					case 'u': Conflicts++; break;
					case '?':
						// With -uall a trailing slash denotes a nested repository.
						if (!Strict && field[^1] == '/') return;
						Untracked++;
						break;
					default: return;
				}
				Changed++;
				AppendField(signature, field);
			}
		}

		// Only sync reviews compare file records. Preserve NUL boundaries, including
		// the second path of a rename, without retaining paths or reading file contents.
		private static void AppendField(IncrementalHash signature, ReadOnlySpan<char> field)
		{
			if (signature == null) return;
			signature.AppendData(MemoryMarshal.AsBytes(field));
			signature.AppendData("\0\0"u8);
		}

		internal bool Matches(string search) =>
			string.IsNullOrEmpty(search) || Entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
			|| Entry.Path.Contains(search, StringComparison.OrdinalIgnoreCase)
			|| Branch?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
			|| Upstream?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
			|| Commit?.StartsWith(search, StringComparison.OrdinalIgnoreCase) == true;
	}

	internal static class WorkspaceScanner
	{
		internal static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

		internal static async Task<List<WorkspaceEntry>> WorktreesAsync(string path, CancellationToken token)
		{
			var entries = new List<WorkspaceEntry>();
			WorkspaceEntry current = null;
			void Accept(ReadOnlySpan<char> field)
			{
				if (field.StartsWith("worktree ", StringComparison.Ordinal))
				{
					if (!Path.IsPathFullyQualified(field[9..]))
						throw new InvalidDataException("Invalid worktree path");
					current = new WorkspaceEntry(field[9..].ToString()) { IsMain = entries.Count == 0 };
					entries.Add(current);
				}
				else if (current != null)
				{
					if (field.SequenceEqual("bare")) current.IsBare = true;
					if (field.SequenceEqual("locked") || field.StartsWith("locked ", StringComparison.Ordinal))
					{
						current.IsLocked = true;
						if (field.Length > 7) current.LockReason = field[7..].ToString();
					}
					if (field.StartsWith("branch refs/heads/", StringComparison.Ordinal)) current.BranchName = field[18..].ToString();
					if (field.StartsWith("HEAD ", StringComparison.Ordinal) && field.Length >= 13) current.BranchName = field[5..13].ToString();
					if (field.SequenceEqual("prunable") || field.StartsWith("prunable ", StringComparison.Ordinal)) current.IsPrunable = true;
				}
			}

			int exit = await ReadAsync(path, new GitCommand("worktree", "list", "--porcelain", "-z"), Accept, token);
			// Older Git rejects -z with usage error 129. Only fall back on that error.
			if (exit == 129)
			{
				entries.Clear();
				current = null;
				exit = await ReadAsync(path, new GitCommand("worktree", "list", "--porcelain"), Accept, token, legacyLines: true);
			}
			if (exit != 0)
				throw new IOException("git worktree list exited with code " + exit);
			return entries;
		}

		internal static Task ScanAsync(IEnumerable<WorkspaceEntry> entries, Action<WorkspaceStatus> publish, CancellationToken token)
		{
			var options = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token };
			return Parallel.ForEachAsync(entries.DistinctBy(x => x.Path, PathComparer), options, async (entry, ct) =>
			{
				var status = await InspectAsync(entry, ct);
				ct.ThrowIfCancellationRequested();
				publish(status);
			});
		}

		private sealed class PendingStatus
		{
			internal readonly CancellationTokenSource Cancellation = new();
			internal Task<WorkspaceStatus> Task;
			internal int Readers;
		}

		private static readonly Dictionary<string, PendingStatus> Pending = new(PathComparer);

		// Share only concurrent reads. Each subscriber keeps its own row metadata
		// and cancelling one view must not kill another view's Git process.
		internal static async Task<WorkspaceStatus> InspectAsync(WorkspaceEntry entry, CancellationToken token)
		{
			token.ThrowIfCancellationRequested();
			if (entry.IsBare || entry.IsPrunable) return new WorkspaceStatus(entry);
			PendingStatus pending;
			lock (Pending)
			{
				if (!Pending.TryGetValue(entry.Path, out pending) || pending.Task.IsCompleted)
				{
					var request = new PendingStatus();
					request.Task = Task.Run(() => ReadStatusAsync(entry, request.Cancellation.Token));
					Pending[entry.Path] = pending = request;
				}
				pending.Readers++;
			}
			try
			{
				return (await pending.Task.WaitAsync(token).ConfigureAwait(false)).ForEntry(entry);
			}
			finally
			{
				bool last;
				lock (Pending)
				{
					last = --pending.Readers == 0;
					if (last && Pending.GetValueOrDefault(entry.Path) == pending)
						Pending.Remove(entry.Path);
				}
				if (last)
				{
					if (!pending.Task.IsCompleted) pending.Cancellation.Cancel();
					try { await pending.Task.ConfigureAwait(false); }
					catch (OperationCanceledException) { }
					finally { pending.Cancellation.Dispose(); }
				}
			}
		}

		internal static async Task<WorkspaceStatus> ReadStatusAsync(WorkspaceEntry entry, CancellationToken token, bool strict = false, bool trackChanges = false)
		{
			try
			{
				// Never let Git walk up to a parent repository if a subrepo disappeared.
				string common = entry.ResolveCommonDirectory();
				if (common == null)
				{
					if (Directory.Exists(Path.Combine(entry.Path, ".mm")) || Directory.Exists(Path.Combine(entry.Path, ".repo")))
						return new WorkspaceStatus(entry) { IsGitMmRoot = true };
					return new WorkspaceStatus(entry, "Repository unavailable");
				}
				var status = new WorkspaceStatus(entry) { CommonDirectory = common, Strict = strict };
				var command = new GitCommand("-c", "core.fsmonitor=false",
					"-c", "core.untrackedCache=false", "-c", "core.checkStat=default",
					"--no-optional-locks", "status", "--porcelain=v2", "-z", "--branch", "--ahead-behind",
					"--untracked-files=all");
				if (strict) command.Add("--ignore-submodules=none");
				using var signature = trackChanges ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
				int exit = await ReadAsync(entry.Path, command, field => status.Accept(field, signature), token);
				if (signature != null) status.ChangeSignature = Convert.ToHexString(signature.GetHashAndReset());
				return exit != 0 || status.Branch == null ? new WorkspaceStatus(entry, "Status unavailable") : status;
			}
			catch (OperationCanceledException) when (!token.IsCancellationRequested)
			{
				return new WorkspaceStatus(entry, "Timed out");
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				Log.Warn("Workspace status failed: " + ex.Message);
				return new WorkspaceStatus(entry, "Status unavailable");
			}
		}

		// Consume ordinary NUL records directly from the buffer. Only split records
		// need stitching, and the parser retains branch metadata, never the file list.
		internal static async Task<int> ReadAsync(string path, GitCommand command, Action<ReadOnlySpan<char>> accept, CancellationToken token,
			bool legacyLines = false, Func<Stream, CancellationToken, Task> writeInput = null)
		{
			token.ThrowIfCancellationRequested();
			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
			timeout.CancelAfter(TimeSpan.FromSeconds(30));
			var ct = timeout.Token;
			var start = default(GitRequest).Command(command).CreateGitProcessStartInfo(path);
			// These commands pass raw arguments, including formats with spaces and quoted ref names.
			start.Arguments = string.Empty;
			foreach (string arg in command.ToArray()) start.ArgumentList.Add(arg);
			start.Environment["GIT_TERMINAL_PROMPT"] = "0";
			start.Environment["GIT_NO_LAZY_FETCH"] = "1";
			var parent = Directory.GetParent(path);
			if (parent != null) start.Environment["GIT_CEILING_DIRECTORIES"] = parent.FullName;
			using var use = RepositoryUse.TryEnter(path) ?? throw new IOException("Repository is busy");
			using var process = Process.Start(start) ?? throw new IOException("Could not start Git");
			try
			{
				async Task Feed()
				{
					try
					{
						if (writeInput != null) await writeInput(process.StandardInput.BaseStream, ct);
					}
					finally { process.StandardInput.Close(); }
				}
				var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, ct);
				var input = Feed();
				await ReadFieldsAsync(process.StandardOutput, accept, ct, legacyLines).WaitAsync(ct);
				await Task.WhenAll(input, errors, process.WaitForExitAsync(ct)).WaitAsync(ct);
				return process.ExitCode;
			}
			catch
			{
				try
				{
					if (!process.HasExited) process.Kill(entireProcessTree: true);
					await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2));
				}
				catch (Exception ex) { Log.Warn("Could not stop Git status: " + ex.Message); }
				throw;
			}
		}

		internal static async Task ReadFieldsAsync(TextReader reader, Action<ReadOnlySpan<char>> accept, CancellationToken token, bool legacyLines = false)
		{
			if (legacyLines)
			{
				while (await reader.ReadLineAsync(token) is string line)
					accept(line.AsSpan());
				return;
			}
			var buffer = new char[16384];
			var field = new StringBuilder();
			int count;
			while ((count = await reader.ReadAsync(buffer.AsMemory(), token)) != 0)
			{
				int offset = 0;
				while (offset < count)
				{
					int end = Array.IndexOf(buffer, '\0', offset, count - offset);
					if (end < 0)
					{
						if (field.Length > 1024 * 1024)
							throw new InvalidDataException("Git record too large");
						field.Append(buffer, offset, count - offset);
						break;
					}
					if (field.Length == 0)
						accept(buffer.AsSpan(offset, end - offset));
					else
					{
						accept(field.Append(buffer, offset, end - offset).ToString());
						field.Clear();
					}
					offset = end + 1;
				}
			}
			if (field.Length != 0)
				throw new InvalidDataException("Incomplete Git record");
		}
	}
}
