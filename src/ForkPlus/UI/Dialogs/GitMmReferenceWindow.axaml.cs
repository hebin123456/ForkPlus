using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup;
using ForkPlus.Biturbo;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Microsoft.Web.WebView2.Core;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitMmReferenceWindow : ForkPlusDialogWindow
	{
		private readonly string _docsDirectory;

		public GitMmReferenceWindow() : this(Path.Combine(AppContext.BaseDirectory, "Docs")) { }

		internal GitMmReferenceWindow(string docsDirectory)
		{
			ShowLogo = false;
			InitializeComponent();
			_docsDirectory = docsDirectory;
			DialogTitle = Translate("git mm Reference");
			DialogDescription = Translate("Command reference for git mm start, sync, and upload.");
			CancelButtonTitle = Translate("Close");
			ShowSubmitButton = false;
			AutomationProperties.SetName(ManualLanguages, Translate("Manual language"));
			ManualLanguages.AddHandler(KeyDownEvent, NavigateLanguages, RoutingStrategies.Tunnel);
			ManualLanguages.SizeChanged += (_, _) => UpdateLanguageColumns();
			Loaded += async (_, _) => await InitializeManualWebView();
		}

		// The GitHub README names and the filenames shipped in Docs are different.
		// Keep the switcher outside the HTML so it also works without a native WebView.
		internal static string ManualPath(string directory, string code)
		{
			string suffix = code switch
			{
				"zh-Hans" or "zh-Hant" or "en" => code,
				"ja-JP" or "ko-KR" or "fr-FR" or "de-DE" or "es-ES" => code[..2],
				_ => null
			};
			return suffix == null ? null : Path.Combine(directory, "gitmm." + suffix + ".md");
		}

		internal static string ManualBody(string markdown)
		{
			// Only remove the language row in the introduction, never README links
			// from the command examples or documentation below it.
			using var reader = new StringReader(markdown);
			var prefix = new StringBuilder();
			while (reader.ReadLine() is string line)
			{
				string text = line.TrimStart('\uFEFF', ' ', '\t');
				if (text.StartsWith("##", StringComparison.Ordinal) || text.StartsWith("```", StringComparison.Ordinal))
					break;
				if (text.Contains("](README.en.md)") && text.Contains("](README.md)") && text.Contains(" | "))
					return prefix.ToString() + reader.ReadToEnd();
				prefix.AppendLine(line);
			}
			return markdown;
		}

		private async System.Threading.Tasks.Task InitializeManualWebView()
		{
			var choices = PreferencesLocalization.GetLanguages()
				.Where(language => File.Exists(ManualPath(_docsDirectory, language.Code))).ToArray();
			ManualLanguages.IsVisible = choices.Length > 1;
			try
			{
				await ManualWebView.EnsureCoreWebView2Async(await WebView2EnvironmentHelper.GetEnvironmentAsync());
				ManualWebView.CoreWebView2.ContextMenuRequested += (_, args) => args.Handled = true;
				if (choices.Length == 0)
				{
					ShowManual(Path.Combine(_docsDirectory, "gitmm.md"));
					return;
				}

				var initial = choices.FirstOrDefault(x => x.Code == ForkPlusSettings.Default.UiLanguage)
					?? choices.FirstOrDefault(x => x.Code == "en")
					?? choices.FirstOrDefault(x => x.Code == "zh-Hans") ?? choices[0];
				foreach (var choice in choices)
				{
					var label = new TextBlock { Text = choice.DisplayName, TextAlignment = Avalonia.Media.TextAlignment.Center };
					PreferencesLocalization.PreserveText(label);
					ManualLanguages.Items.Add(new ListBoxItem { Content = label, Tag = choice.Code });
				}
				UpdateLanguageColumns();
				ManualLanguages.SelectedIndex = Array.IndexOf(choices, initial);
				ManualLanguages.SelectionChanged += (_, _) => ShowSelectedManual();
				ShowSelectedManual();
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to show git mm reference in WebView", ex);
				ShowFallback(ex.Message);
			}
		}

		private void UpdateLanguageColumns()
		{
			if (ManualLanguages.ItemsPanelRoot is not UniformGrid panel) return;
			int count = ManualLanguages.ItemCount;
			panel.Columns = Math.Max(1, count * 82 <= ManualLanguages.Bounds.Width ? count : (count + 1) / 2);
		}

		// UniformGrid does not supply directional ListBox navigation. Match the
		// actual columns after resizing, without taking shortcuts from the reader.
		private void NavigateLanguages(object sender, KeyEventArgs e)
		{
			if (e.Handled || e.KeyModifiers != KeyModifiers.None ||
				ManualLanguages.ItemsPanelRoot is not UniformGrid panel) return;
			int index = ManualLanguages.SelectedIndex;
			int last = ManualLanguages.ItemCount - 1;
			if (index < 0 || last < 1) return;
			int step = panel.Columns > last ? 1 : panel.Columns;
			int next;
			switch (e.Key)
			{
				case Key.Home: next = 0; break;
				case Key.End: next = last; break;
				case Key.Left: next = Math.Max(0, index - 1); break;
				case Key.Right: next = Math.Min(last, index + 1); break;
				case Key.Up: next = index >= step ? index - step : index; break;
				case Key.Down: next = index + step <= last ? index + step : index; break;
				default: return;
			}
			e.Handled = true;
			if (next == index) return;
			ManualLanguages.SelectedIndex = next;
			((ListBoxItem)ManualLanguages.SelectedItem).Focus(NavigationMethod.Directional);
		}

		private void ShowSelectedManual()
		{
			if (ManualLanguages.SelectedItem is ListBoxItem { Tag: string code })
				ShowManual(ManualPath(_docsDirectory, code));
		}

		private void ShowManual(string path)
		{
			if (!File.Exists(path))
			{
				ShowFallback(Translate("git mm reference document was not found."));
				return;
			}
			try
			{
				var html = MarkdownToHtml(ManualBody(File.ReadAllText(path)));
				if (!html.Succeeded)
				{
					ShowFallback(html.Error.FriendlyDescription);
					return;
				}
				ManualFallback.Collapse();
				ManualWebView.Show();
				ManualWebView.NavigateToString(CreateHtmlDocument(html.Result));
				// The fallback renderer reuses one viewer across document changes.
				if (ManualWebView.Content is ScrollViewer viewer) viewer.ScrollToHome();
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to load git mm reference document", ex);
				ShowFallback(ex.Message);
			}
		}

		internal static GitCommandResult<string> MarkdownToHtml(string markdown)
		{
			string[] lines = (markdown ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
			StringBuilder html = new StringBuilder(markdown?.Length ?? 0);
			StringBuilder markdownChunk = new StringBuilder();
			for (int i = 0; i < lines.Length; i++)
			{
				if (IsTableRow(lines[i]) && i + 1 < lines.Length && IsTableSeparator(lines[i + 1]))
				{
					GitCommandResult flushResult = AppendMarkdownChunk(html, markdownChunk);
					if (!flushResult.Succeeded)
					{
						return GitCommandResult<string>.Failure(flushResult.Error);
					}
					List<string[]> rows = new List<string[]>
					{
						SplitTableRow(lines[i])
					};
					i += 2;
					while (i < lines.Length && IsTableRow(lines[i]))
					{
						rows.Add(SplitTableRow(lines[i]));
						i++;
					}
					i--;
					AppendHtmlTable(html, rows);
					continue;
				}
				markdownChunk.AppendLine(lines[i]);
			}
			GitCommandResult finalFlushResult = AppendMarkdownChunk(html, markdownChunk);
			if (!finalFlushResult.Succeeded)
			{
				return GitCommandResult<string>.Failure(finalFlushResult.Error);
			}
			return GitCommandResult<string>.Success(html.ToString());
		}

		private static GitCommandResult AppendMarkdownChunk(StringBuilder html, StringBuilder markdownChunk)
		{
			if (markdownChunk.Length == 0)
			{
				return GitCommandResult.Success();
			}
			GitCommandResult<string> chunkResult = MarkdownChunkToHtml(markdownChunk.ToString());
			if (!chunkResult.Succeeded)
			{
				return GitCommandResult.Failure(chunkResult.Error);
			}
			html.AppendLine(chunkResult.Result);
			markdownChunk.Clear();
			return GitCommandResult.Success();
		}

		private static GitCommandResult<string> MarkdownChunkToHtml(string markdown)
		{
			return BtRequest.Run(() => default(BtMdToHtmlResult), delegate(ref BtMdToHtmlResult result)
			{
				return Bt.bt_md_to_html(markdown, ref result);
			}, delegate(ref BtMdToHtmlResult result)
			{
				return GitCommandResult<string>.Success(result.html.GetUtf8String());
			}, delegate(ref BtMdToHtmlResult result)
			{
				Bt.bt_release_md_to_html(ref result);
			});
		}

		private static bool IsTableRow(string line)
		{
			return !string.IsNullOrWhiteSpace(line)
				&& line.TrimStart().StartsWith("|", StringComparison.Ordinal)
				&& line.TrimEnd().EndsWith("|", StringComparison.Ordinal);
		}

		private static bool IsTableSeparator(string line)
		{
			if (!IsTableRow(line))
			{
				return false;
			}
			string value = line.Replace("|", "").Replace("-", "").Replace(":", "").Trim();
			return value.Length == 0;
		}

		private static string[] SplitTableRow(string line)
		{
			return line.Trim().Trim('|').Split('|');
		}

		private static void AppendHtmlTable(StringBuilder result, List<string[]> rows)
		{
			if (rows.Count == 0)
			{
				return;
			}
			result.AppendLine("<table>");
			result.AppendLine("<thead>");
			AppendHtmlTableRow(result, rows[0], "th");
			result.AppendLine("</thead>");
			if (rows.Count > 1)
			{
				result.AppendLine("<tbody>");
				for (int i = 1; i < rows.Count; i++)
				{
					AppendHtmlTableRow(result, rows[i], "td");
				}
				result.AppendLine("</tbody>");
			}
			result.AppendLine("</table>");
			result.AppendLine();
		}

		private static void AppendHtmlTableRow(StringBuilder result, string[] cells, string cellTag)
		{
			result.AppendLine("<tr>");
			foreach (string cell in cells)
			{
				result.Append('<').Append(cellTag).Append('>');
				result.Append(ConvertInlineMarkdownToHtml(cell.Trim()));
				result.Append("</").Append(cellTag).AppendLine(">");
			}
			result.AppendLine("</tr>");
		}

		private static string ConvertInlineMarkdownToHtml(string text)
		{
			string[] parts = (text ?? "").Split('`');
			StringBuilder result = new StringBuilder();
			for (int i = 0; i < parts.Length; i++)
			{
				string encoded = WebUtility.HtmlEncode(parts[i]);
				if (i % 2 == 1)
				{
					result.Append("<code>").Append(encoded).Append("</code>");
				}
				else
				{
					result.Append(encoded);
				}
			}
			return result.ToString();
		}

		private void ShowFallback(string message)
		{
			ManualWebView.Collapse();
			ManualFallback.Show();
			ManualFallback.FallbackTitle = Translate("Error");
			ManualFallback.FallbackMessage = message;
		}

		private static string CreateHtmlDocument(string bodyHtml)
		{
			// 主题修复（2026-09-07，"AI 输出看不清"批量修复同源问题）：
			// color-scheme 基础值=light、暗色声明进 (prefers-color-scheme: dark) 块——
			// WebView2Stub.ForcePreferredColorScheme 按应用皮肤改写该媒体查询后，
			// UA 默认配色（含表单/画布/默认文字）跟随应用主题而非操作系统；
			// html 显式底色避免原生引擎首帧透明表面呈现为黑。
			return "<!doctype html><html><head><meta charset=\"utf-8\"><style>"
				+ "html{background:#fff;color-scheme:light;}"
				+ "body{font-family:'Segoe UI',Arial,sans-serif;font-size:13px;line-height:1.5;margin:18px;color:#222;background:#fff;}"
				+ "h1{font-size:24px;margin:0 0 16px;}h2{font-size:19px;margin:24px 0 10px;}h3{font-size:16px;margin:18px 0 8px;}"
				+ "pre{background:#f4f4f4;border:1px solid #ddd;border-radius:4px;padding:10px;overflow:auto;}code{font-family:Consolas,monospace;background:#f4f4f4;padding:1px 3px;border-radius:3px;}"
				+ "table{border-collapse:collapse;width:100%;margin:10px 0 18px;}th,td{border-bottom:1px solid #ddd;text-align:left;vertical-align:top;padding:6px 10px;}th{background:#f2f2f2;font-weight:600;}"
				+ "blockquote{border-left:4px solid #ddd;margin-left:0;padding-left:12px;color:#666;}a{color:#2678c8;}"
				+ "@media (prefers-color-scheme: dark){html{background:#1e1e1e;color-scheme:dark;}body{color:#ddd;background:#1e1e1e;}pre,code,th{background:#2d2d2d;}th,td,pre{border-color:#444;}a{color:#6aa9ff;}}"
				+ "</style></head><body>" + bodyHtml + "</body></html>";
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
