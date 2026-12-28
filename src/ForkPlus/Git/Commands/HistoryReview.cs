using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;

namespace ForkPlus.Git.Commands
{
	internal static class HistoryReview
	{
		internal const int Limit = 512 * 1024;
		internal const string InvalidRange = "Check both ranges. Each must contain 1–500 non-merge commits.";
		internal const string Unavailable = "Comparison unavailable";

		private static async Task<string> Read(string path, CancellationToken token, params string[] args)
		{
			var command = new GitCommand("-c", "core.quotePath=false", "-c", "log.showSignature=false", "--no-pager");
			command.AddRange(args);
			var result = await WorkspaceFetch.GitAsync(path, command, token, raw: true, outputLimit: Limit + 1, localOnly: true);
			return result.ExitCode == 0 ? result.Output.TrimEnd('\r', '\n') : null;
		}

		private static bool IsId(string id) => id is { Length: 40 or 64 } && id.All(Uri.IsHexDigit);

		internal static async Task<string> CommonBase(string path, string from, string to, CancellationToken token)
		{
			if (!IsId(from) || !IsId(to)) return null;
			string id = await Read(path, token, "merge-base", from, to);
			return IsId(id) ? id : null;
		}

		internal static async Task<string> Resolution(string path, string id, CancellationToken token)
		{
			if (!IsId(id)) return null;
			string parents = await Read(path, token, "rev-list", "--parents", "-1", id, "--");
			if (parents?.Split(' ').Length != 3) return null;
			return await Read(path, token, "show", "--remerge-diff", "--format=", "--no-notes", "--no-show-signature",
				"--no-color", "--no-ext-diff", "--no-textconv", id, "--");
		}

		internal static async Task<(string Output, string Error)> Compare(string path, string oldBase, string oldTip,
			string newBase, string newTip, CancellationToken token)
		{
			// Resolve editable expressions individually. Only fixed object IDs reach range-diff.
			async Task<string> Range(string start, string end)
			{
				async Task<string> Resolve(string value)
				{
					if (string.IsNullOrWhiteSpace(value) || value.Length > 1024 || value.IndexOf('\0') >= 0) return null;
					return await Read(path, token, "rev-parse", "--verify", "--end-of-options", value.Trim() + "^{commit}");
				}
				var a = await Resolve(start);
				var b = await Resolve(end);
				if (!IsId(a) || !IsId(b) || a == b) return null;
				string range = a + ".." + b;
				string count = await Read(path, token, "rev-list", "--count", "--no-merges", "--max-count=501", range, "--");
				return int.TryParse(count, out int n) && n is > 0 and <= 500 ? range : null;
			}

			var left = await Range(oldBase, oldTip);
			var right = await Range(newBase, newTip);
			if (left == null || right == null) return (null, InvalidRange);
			var output = await Read(path, token, "range-diff", "--no-color", "--no-notes", "--no-ext-diff", "--no-textconv", left, right);
			return (output, output == null ? Unavailable : null);
		}
	}
}
