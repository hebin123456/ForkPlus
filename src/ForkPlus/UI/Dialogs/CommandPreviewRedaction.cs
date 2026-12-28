using System.Text.RegularExpressions;

namespace ForkPlus.UI.Dialogs
{
	// For presentation and copying only. The executable and its arguments must
	// always come from the original input, never by parsing this display string.
	internal static class CommandPreviewRedaction
	{
		private const RegexOptions Options =
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;

		private static readonly Regex UserInfo = new(
			@"((?:https?|git|ssh|ftps?)://)[^\s/?#]+@", Options);
		private static readonly Regex Parameters = new(
			"""((?:[?&;]|\b|--)(?:pass(?:word|wd)?|token|access[_-]token|refresh[_-]token|private[_-]token|api[_-]?key|client[_-]secret|auth|signature|x-amz-signature)\s*=|--(?:password|token|api-key)\s+)\s*(?:"[^"]*"|'[^']*'|[^\s&;"'#]+)""", Options);
		private static readonly Regex Authorization = new(
			"""(\bauthorization:\s*(?:(?:basic|bearer|token)\s+)?)[^\s"']+""", Options);
		private static readonly Regex AccessToken = new(
			@"\b(?:gh[pousr]_|github_pat_|glpat-)[A-Za-z0-9_-]{10,}", Options);

		internal static string ForDisplay(string text)
		{
			if (string.IsNullOrEmpty(text)) return text;
			text = UserInfo.Replace(text, "$1***@");
			text = Parameters.Replace(text, "$1***");
			text = Authorization.Replace(text, "$1***");
			return AccessToken.Replace(text, "***");
		}
	}
}
