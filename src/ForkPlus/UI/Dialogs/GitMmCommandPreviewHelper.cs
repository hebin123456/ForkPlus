using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ForkPlus.UI.Dialogs
{
	internal static class GitMmCommandPreviewHelper
	{
		private const string Prefix = "git mm ";

		public static string Format(string[] args) => Prefix + string.Join(" ", args.Select(QuoteIfNeeded));

		private static string QuoteIfNeeded(string value)
		{
			if (string.IsNullOrEmpty(value)) return "\"\"";
			if (!value.Contains('"') && !value.Any(char.IsWhiteSpace)) return value;
			return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
		}

		// History stores our own quoted text, not a shell command. Undo exactly the two
		// escapes emitted by Format inside quotes. Backslashes outside quotes are literal.
		internal static string[] ParseHistory(string command)
		{
			if (string.IsNullOrWhiteSpace(command)) return Array.Empty<string>();
			var args = new List<string>();
			var buffer = new StringBuilder();
			bool quoted = false, hasArgument = false;
			int start = command.StartsWith(Prefix, StringComparison.Ordinal) ? Prefix.Length : 0;
			for (int i = start; i < command.Length; i++)
			{
				char c = command[i];
				if (quoted && c == '\\' && i + 1 < command.Length && command[i + 1] is '\\' or '"')
					buffer.Append(command[++i]);
				else if (c == '"')
					quoted = !quoted;
				else if (!quoted && char.IsWhiteSpace(c))
				{
					if (hasArgument) args.Add(buffer.ToString());
					buffer.Clear();
					hasArgument = false;
					continue;
				}
				else buffer.Append(c);
				hasArgument = true;
			}
			if (quoted) return Array.Empty<string>();
			if (hasArgument) args.Add(buffer.ToString());
			return args.ToArray();
		}
	}
}
