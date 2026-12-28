using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	// A cone includes the selected subtrees and files directly in their ancestors.
	// Ask Git for the exact match set, including its case sensitivity and path rules.
	internal static class SparseCheckout
	{
		internal const string Unsupported = "This worktree has unsupported sparse rules or paths.";
		internal const string Dirty = "Commit or stash local changes before changing the checkout.";
		internal const string Changed = "Repository changed after preview";
		internal const string Ignored = "Move ignored files outside the affected directories first.";
		internal const string Failed = "Sparse checkout failed. Check the working tree and refresh.";
		internal sealed record Snapshot(string Path, string Common, string GitDir, string Head, string Branch,
			string[] Files, string[] Directories, bool Enabled, string[] Current, string Blocked);
		internal sealed record Preview(Snapshot Source, string[] Selected, int Kept, string[] Included, string[] Excluded);
		internal sealed record Outcome(string Error, string File = null);

		private static async Task<bool> Flag(string path, string key, CancellationToken token)
		{
			var value = await WorkspaceFetch.GitAsync(path, new GitCommand("config", "--bool", "--get", key), token, raw: true);
			if (value.ExitCode == 1) return false;
			if (value.ExitCode != 0) throw new IOException(Unsupported);
			return value.Output.Trim() == "true";
		}

		internal static async Task<Snapshot> ReadAsync(string path, CancellationToken token)
		{
			var entry = new WorkspaceEntry(path);
			var state = await WorkspaceScanner.ReadStatusAsync(entry, token, strict: true);
			if (!state.CanFetch || state.Commit is not { Length: 40 or 64 }) throw new IOException(Unsupported);
			var dirs = new ReadGitDirectoryGitCommand().Execute(path);
			if (!dirs.Succeeded) throw new IOException(Unsupported);
			string gitDir = dirs.Result.worktreeGitDir ?? dirs.Result.commonGitDir;
			string blocked = WorkspaceOperations.OperationInProgress(gitDir) ? "Resolve unfinished operations before syncing."
				: state.Changed > 0 ? Dirty : null;
			bool enabled = await Flag(path, "core.sparseCheckout", token);
			var current = new List<string>();
			if (enabled)
			{
				if (!await Flag(path, "core.sparseCheckoutCone", token)) throw new IOException(Unsupported);
				var list = new GitCommand("-c", "core.quotePath=false", "sparse-checkout", "list");
				if (await WorkspaceScanner.ReadAsync(path, list, line => current.Add(line.ToString()), token, legacyLines: true) != 0)
					throw new IOException(Unsupported);
			}
			var files = new List<string>();
			var folders = new HashSet<string>(StringComparer.Ordinal);
			var index = new GitCommand("--no-optional-locks", "ls-files", "--cached", "--stage", "-z");
			if (await WorkspaceScanner.ReadAsync(path, index, field =>
			{
				int tab = field.IndexOf('\t');
				if (tab < 0 || field.Contains('\uFFFD')) throw new IOException(Unsupported);
				if (field.StartsWith("160000 ")) blocked = Unsupported; // do not touch initialized submodules
				string file = field[(tab + 1)..].ToString();
				files.Add(file);
				for (int i = file.LastIndexOf('/'); i > 0; i = file.LastIndexOf('/', i - 1))
					if (!folders.Add(file[..i])) break;
			}, token) != 0) throw new IOException(Failed);
			if (current.Any(x => !folders.Contains(x) || !Safe(x))) throw new IOException(Unsupported);
			return new(path, state.CommonDirectory, gitDir, state.Commit, state.Branch, files.ToArray(),
				folders.Order(StringComparer.Ordinal).ToArray(), enabled, current.ToArray(), blocked);
		}

		// --stdin takes LF-delimited cone directories, with special handling of quoted names.
		private static bool Safe(string folder) => folder.Length > 0 && !folder.StartsWith('"')
			&& folder.IndexOfAny(['\n', '\r', '\\', '*', '?', '[', ']', '\0']) < 0 && folder == folder.Trim();

		private static string Rules(string[] selection) => string.Join('\n', selection) + "\n";

		internal static async Task<Preview> PreviewAsync(Snapshot source, IEnumerable<string> selected, CancellationToken token)
		{
			var chosen = selected.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
			if (chosen.Length == 0 || chosen.Any(x => !Safe(x) || Array.BinarySearch(source.Directories, x, StringComparer.Ordinal) < 0))
				throw new IOException(Unsupported);
			var included = new List<string>();
			var excluded = new List<string>();
			int cursor = 0, count = 0;
			void Skip()
			{
				if (excluded.Count < 100) excluded.Add(source.Files[cursor]);
				cursor++;
			}
			void Accept(ReadOnlySpan<char> field)
			{
				while (cursor < source.Files.Length && !field.SequenceEqual(source.Files[cursor])) Skip();
				if (cursor == source.Files.Length) throw new IOException(Failed);
				if (included.Count < 100) included.Add(source.Files[cursor]);
				count++;
				cursor++;
			}
			async Task Feed(Stream stream, CancellationToken ct)
			{
				await using var writer = new StreamWriter(stream, new UTF8Encoding(false), 65536, leaveOpen: true);
				foreach (string file in source.Files)
				{
					ct.ThrowIfCancellationRequested();
					await writer.WriteAsync(file);
					await writer.WriteAsync('\0');
				}
			}
			string temp = Path.GetTempFileName();
			try
			{
				await File.WriteAllTextAsync(temp, Rules(chosen), token);
				var command = new GitCommand("sparse-checkout", "check-rules", "--cone", "-z", "--rules-file=" + temp);
				if (await WorkspaceScanner.ReadAsync(source.Path, command, Accept, token, writeInput: Feed) != 0) throw new IOException(Failed);
				while (cursor < source.Files.Length) Skip();
				return new(source, chosen, count, included.ToArray(), excluded.ToArray());
			}
			finally { File.Delete(temp); }
		}

		internal static async Task<Outcome> ApplyAsync(Snapshot source, Preview preview, CancellationToken token)
		{
			bool restore = preview == null;
			if (restore ? !source.Enabled : preview.Source != source || preview.Selected.Length == 0)
				return new(Changed);
			using var gate = await FetchGate.EnterAsync(source.Common, token);
			var now = await ReadAsync(source.Path, token);
			if (now.Blocked != null) return new(now.Blocked);
			if (source.Head != now.Head || source.Branch != now.Branch || source.GitDir != now.GitDir ||
				source.Common != now.Common || source.Enabled != now.Enabled || !source.Current.SequenceEqual(now.Current) ||
				!source.Files.SequenceEqual(now.Files)) return new(Changed);

			// Git can delete ignored files while sparsifying and overwrite them when expanding.
			// Keep only ignored paths that stay inside both the old and the new cone.
			string risk = null;
			var old = source.Current.ToHashSet(StringComparer.Ordinal);
			var next = preview?.Selected.ToHashSet(StringComparer.Ordinal);
			bool Covered(string file, HashSet<string> selection)
			{
				if (file.IndexOf('/') < 0) return true;
				for (int slash = file.LastIndexOf('/'); slash > 0; slash = file.LastIndexOf('/', slash - 1))
					if (selection.Contains(file[..slash])) return true;
				return false;
			}
			var others = new GitCommand("ls-files", "--others", "--directory", "-z");
			if (await WorkspaceScanner.ReadAsync(source.Path, others, field =>
			{
				if (risk != null) return;
				string file = field.ToString();
				if ((source.Enabled && !Covered(file, old)) || (!restore && !Covered(file, next))) risk = file;
			}, token) != 0) return new(Failed);
			if (risk != null) return new(Ignored, risk);
			token.ThrowIfCancellationRequested();
			var command = new GitCommand("-c", "submodule.recurse=false", "sparse-checkout");
			if (restore) command.Add("disable");
			else command.AddRange("set", "--cone", "--stdin");
			// Do not interrupt Git once the index and working tree start changing.
			var result = await WorkspaceFetch.GitAsync(source.Path, command, CancellationToken.None, raw: true,
				localOnly: true, input: restore ? null : Rules(preview.Selected), finishWrite: true);
			return new(result.ExitCode == 0 ? null : Failed);
		}
	}
}
