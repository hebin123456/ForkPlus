using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace ForkPlus.Git.Commands
{
	internal sealed record GitMmSyncRun(Guid Id, DateTimeOffset Completed, string Command,
		int ExitCode, bool Canceled, int Changed, int Total)
	{
		internal string ResultKey => Canceled ? "Canceled" : ExitCode == 0 ? "Command succeeded" : "Command failed";
		internal string FileName => $"{Completed.UtcTicks:D19}-{Id:N}.jsonl";

		internal static GitMmSyncRun Create(string[] args, int exitCode, bool canceled, SyncChange[] rows)
		{
			// Never persist command arguments, URLs, stdout or stderr. History isn't a replay mechanism.
			string command = args[0] is "pull" or "update" ? args[0] : "sync";
			if (args.Any(x => x is "-l" or "--local-only")) command += " -l";
			if (args.Any(x => x is "-n" or "--network-only")) command += " -n";
			return new GitMmSyncRun(Guid.NewGuid(), DateTimeOffset.UtcNow, command, exitCode, canceled,
				rows.Count(x => x.Changed), rows.Length);
		}
	}

	// Each file has one summary line followed by one pair of local observations per repository.
	// Listing runs never materializes the worktrees or reads Git objects.
	internal sealed class GitMmSyncHistory
	{
		internal const int Limit = 20;
		private const int MaxBytes = 32 * 1024 * 1024;
		private readonly string _root;
		private readonly string _directory;

		internal GitMmSyncHistory(string root, string dataDirectory)
		{
			_root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
			string key = OperatingSystem.IsWindows() ? _root.ToUpperInvariant() : _root;
			string folder = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
			_directory = Path.Combine(dataDirectory, "GitMmSyncHistory", "v1", folder);
		}

		private sealed record Entry(string Path, SavedState Before, SavedState After);
		internal sealed record SavedState(string Branch, string Upstream, string Head, bool HasTrackingCounts,
			int Ahead, int Behind, int Staged, int Unstaged,
			int Untracked, int Conflicts, int Changed, bool Hidden, bool Unavailable, string Operation, string ChangeSignature)
		{
			internal static SavedState From(SyncSnapshot snapshot)
			{
				if (snapshot == null) return null;
				var s = snapshot.Status;
				return new(s.Branch, s.Upstream, snapshot.Head, s.HasTrackingCounts, s.Ahead, s.Behind,
					s.Staged, s.Unstaged, s.Untracked, s.Conflicts,
					s.Changed, snapshot.Hidden, snapshot.Unavailable, snapshot.Operation, s.ChangeSignature);
			}

			internal SyncSnapshot Restore(WorkspaceEntry repo)
			{
				if (Head != null && (Head.Length is not (40 or 64) || !Head.All(char.IsAsciiHexDigit)))
					throw new InvalidDataException();
				if (Ahead < 0 || Behind < 0 || Staged < 0 || Unstaged < 0 || Untracked < 0 || Conflicts < 0 || Changed < 0)
					throw new InvalidDataException();
				return new SyncSnapshot(WorkspaceStatus.FromHistory(repo, this), Hidden, Operation);
			}
		}

		private static bool IsRunFile(string path)
		{
			var name = Path.GetFileNameWithoutExtension(path.AsSpan());
			return name.Length == 52 && name[19] == '-' && name[..19].IndexOfAnyExceptInRange('0', '9') < 0 &&
				Guid.TryParseExact(name[20..], "N", out _);
		}

		private string[] Files() => !Directory.Exists(_directory) ? [] :
			Directory.EnumerateFiles(_directory, "*.jsonl").Where(IsRunFile).OrderDescending(StringComparer.Ordinal).ToArray();

		private static StreamReader Open(string path)
		{
			if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException();
			return File.OpenText(path);
		}

		private static GitMmSyncRun Header(StreamReader input, string path)
		{
			var run = JsonSerializer.Deserialize<GitMmSyncRun>(input.ReadLine() ?? "");
			if (run == null || run.FileName != Path.GetFileName(path) || run.Changed < 0 ||
				run.Total < run.Changed || run.Total > 100000 || run.Id == Guid.Empty ||
				run.Command is not ("sync" or "sync -l" or "sync -n" or "pull" or "pull -l" or "pull -n" or "update" or "update -l" or "update -n"))
				throw new InvalidDataException();
			return run;
		}

		internal GitMmSyncRun[] Recent()
		{
			var runs = new List<GitMmSyncRun>();
			try
			{
				foreach (string path in Files().Take(Limit))
				{
					try
					{
						using var input = Open(path);
						runs.Add(Header(input, path));
					}
					catch (Exception ex) when (IsStorageError(ex)) { /* Skip a broken entry independently. */ }
				}
			}
			catch (Exception ex) when (IsStorageError(ex)) { Log.Warn("Git MM sync history is unavailable."); }
			return runs.ToArray();
		}

		// Run on the sync worker, never on the dispatcher. Only publish complete snapshots.
		internal bool Save(GitMmSyncRun run, SyncChange[] rows)
		{
			string path = Path.Combine(_directory, run.FileName);
			string temporary = path + ".tmp";
			try
			{
				Directory.CreateDirectory(_directory);
				using (var writer = new StreamWriter(new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)))
				{
					writer.WriteLine(JsonSerializer.Serialize(run));
					foreach (var row in rows)
					{
						string relative = Path.GetRelativePath(_root, row.Current.Path);
						Resolve(relative);
						writer.WriteLine(JsonSerializer.Serialize(new Entry(relative,
							SavedState.From(row.Before), SavedState.From(row.After))));
					}
				}
				if (new FileInfo(temporary).Length > MaxBytes) throw new InvalidDataException();
				File.Move(temporary, path);
			}
			catch (Exception ex) when (IsStorageError(ex))
			{
				try { File.Delete(temporary); } catch (Exception e) when (IsStorageError(e)) { }
				return false;
			}

			try
			{
				foreach (string expired in Files().Skip(Limit)) File.Delete(expired);
			}
			catch (Exception ex) when (IsStorageError(ex)) { Log.Warn("Unable to prune Git MM sync history."); }
			return true;
		}

		internal SyncChange[] Read(GitMmSyncRun run, CancellationToken cancellation)
		{
			try
			{
				string path = Path.Combine(_directory, run.FileName);
				using var input = Open(path);
				if (Header(input, path) != run) return null;
				var rows = new List<SyncChange>();
				var seen = new HashSet<string>(WorkspaceScanner.PathComparer);
				while (input.ReadLine() is { } line)
				{
					cancellation.ThrowIfCancellationRequested();
					var entry = JsonSerializer.Deserialize<Entry>(line);
					if (entry?.Before == null && entry?.After == null || rows.Count >= run.Total) return null;
					var repo = new WorkspaceEntry(Resolve(entry.Path), entry.Path);
					if (!seen.Add(repo.Path)) return null;
					rows.Add(new SyncChange(entry.Before?.Restore(repo), entry.After?.Restore(repo)));
				}
				return rows.Count == run.Total && rows.Count(x => x.Changed) == run.Changed ? rows.ToArray() : null;
			}
			catch (Exception ex) when (IsStorageError(ex)) { return null; }
		}

		private string Resolve(string relative)
		{
			if (string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative) || relative.IndexOfAny(['\0', '\r', '\n']) >= 0)
				throw new InvalidDataException();
			string absolute = Path.GetFullPath(relative, _root);
			if (relative != "." && !GitMmSyncReview.InsideWorkspace(_root, absolute)) throw new InvalidDataException();
			if (Path.GetRelativePath(_root, absolute) != relative) throw new InvalidDataException();
			return absolute;
		}

		private static bool IsStorageError(Exception ex) => ex is IOException or UnauthorizedAccessException
			or InvalidDataException or JsonException or ArgumentException or NotSupportedException;
	}
}
