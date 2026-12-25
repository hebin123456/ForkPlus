using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.Styling;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls
{
	public partial class GitMmUserControl
	{
		private const int MaxOutputLineCount = 4000;

		private static readonly Regex UrlRegex = new Regex(@"https?://[^\s<>""']+", RegexOptions.Compiled);

		// v4.0.12（2026-09-12，"git mm 输出一堆不可见字符被当成乱码"）：原正则只匹配 CSI
		// 序列（ESC[...终符），git mm 经管道输出时常见的其他 ANSI/控制字符全部漏网——
		// 用户看到 ESC、BEL 等以乱码/豆腐块渲染。完整覆盖：
		//   ① CSI：ESC [ 参数 中间 终符（原有，SGR/光标移动/私有序列 ?25l 等）
		//   ② OSC：ESC ] ... BEL 或 ST(ESC \)——设置终端标题/超链接等，未终结（行截断）也吞
		//   ③ 字符集指定：ESC ( B / ESC ) 0 / ESC # 8 等——吃掉 ESC + 指定符 + 终结符
		//   ④ 其他两字符转义：ESC 7 / ESC = / ESC M 等（ESC 后跟任意非 [ ] 字符）
		private static readonly Regex AnsiEscapeRegex = new Regex(
			@"\x1B(?:\[[0-?]*[ -/]*[@-~]|\][^\x07\x1B]*(?:\x07|\x1B\\)?|[()#%][0-9A-B]?|.)",
			RegexOptions.Compiled);

		// ①~④ 之外的 C0 控制字符（BEL/BS/VT/FF/CR/SO/SI 等）与 DEL：不可渲染，直接删除。
		// 保留 \t（0x09）——制表符有排版意义。\r 虽在 AppendOutputText 分行处理，但 git
		// 进度条类输出（"45%\r78%\r100%"）的行内 CR 会残留——ReadLine 只按 \n 分行，行内
		// \r 一并删除（终端 CR=行首重绘语义，GUI 文本取最终文本即可）。
		// 注意顺序：先删转义序列再删残余控制字符（②④ 未配对吞掉的孤立 ESC 也在此兜底）。
		private static readonly Regex ControlCharRegex = new Regex(
			@"[\x00-\x08\x0B-\x1F\x7F]", RegexOptions.Compiled);

		private readonly object _outputLock = new object();

		// 活动管理器轮询纯文本。只在输出改变后拼接一次，不再为隐藏面板构建 Inline。
		private readonly Queue<string> _outputLines = new Queue<string>();
		private string _outputText = string.Empty;

		private readonly DispatcherTimer _uploadLinksAutoHideTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(30.0)
		};

		private string[] _latestUploadLinks = new string[0];

		internal void AppendOutput(string text)
		{
			string line = StripAnsiEscapes(text ?? string.Empty);
			lock (_outputLock)
			{
				if (_outputLines.Count == MaxOutputLineCount)
				{
					_outputLines.Dequeue();
				}
				_outputLines.Enqueue(line);
				_outputText = null;
			}
		}

		private void AppendOutputText(string text)
		{
			foreach (ReadOnlySpan<char> line in text.AsSpan().EnumerateLines())
			{
				if (!line.IsEmpty)
				{
					AppendOutput(line.ToString());
				}
			}
		}

		internal static string StripAnsiEscapes(string text)
		{
			if (string.IsNullOrEmpty(text))
			{
				return text;
			}
			string withoutEscapes = AnsiEscapeRegex.Replace(text, "");
			return ControlCharRegex.Replace(withoutEscapes, "");
		}

		internal void ClearOutput()
		{
			lock (_outputLock)
			{
				_outputLines.Clear();
				_outputText = string.Empty;
			}
		}

		public string GetOutputText()
		{
			lock (_outputLock)
			{
				return _outputText ??= string.Join("\n", _outputLines);
			}
		}

		/// <summary>当前是否有命令输出（活动管理器 git-mm 视图据此决定是否显示空态占位）。</summary>
		public bool HasOutput
		{
			get
			{
				lock (_outputLock)
				{
					return _outputLines.Count > 0;
				}
			}
		}

		private static string TrimUrl(string value, out string trailingText)
		{
			value = value ?? "";
			string url = value.TrimEnd('.', ',', ';', ':', ')', ']', '\'', '"');
			trailingText = value.Substring(url.Length);
			return url;
		}

		private static string CleanUrl(string value)
		{
			string text = StripAnsiEscapes(value ?? "").Trim().Trim('\'', '"');
			return TrimUrl(text, out _);
		}

		private static bool TryCreateHttpUri(string link, out Uri uri)
		{
			uri = null;
			string cleaned = CleanUrl(link);
			return Uri.TryCreate(cleaned, UriKind.Absolute, out uri)
				&& (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
		}

		private static void OpenUrl(string link)
		{
			if (!TryCreateHttpUri(link, out Uri uri))
			{
				Log.Warn("Ignoring invalid upload URL: " + link);
				return;
			}
			try
			{
				uri.OpenInBrowser();
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to open upload URL: " + uri, ex);
			}
		}


		private static string[] ExtractUrls(string text)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return new string[0];
			}
			return UrlRegex.Matches(text)
				.OfType<Match>()
				.Select((Match match) => CleanUrl(match.Value))
				.Where((string url) => TryCreateHttpUri(url, out _))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}

		private void RefreshUploadLinksPanel(string[] links)
		{
			RefreshUploadLinksPanel(links, autoHide: true);
		}

		private void RefreshUploadLinksPanel(string[] links, bool autoHide)
		{
			_uploadLinksAutoHideTimer.Stop();
			_uploadLinksAutoHideTimer.Tick -= UploadLinksAutoHideTimer_Tick;
			_uploadLinksAutoHideTimer.Tick += UploadLinksAutoHideTimer_Tick;
			_latestUploadLinks = (links ?? new string[0])
				.Select(CleanUrl)
				.Where((string link) => TryCreateHttpUri(link, out _))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToArray();
			UploadLinksPanel.Children.Clear();
		if (_latestUploadLinks.Length == 0)
		{
			UploadLinksContainer.Collapse();
			return;
		}
		UploadLinksContainer.Show();
			foreach (string link in _latestUploadLinks.Subsequence(0, 5))
			{
				Button button = global::ForkPlus.UI.WpfCompat.StyleCompat.WithStyle(global::ForkPlus.UI.WpfCompat.ToolTipCompat.WithTip(new Button
				{
					Content = new TextBlock
					{
						Text = UploadLinkTitle(link),
						TextTrimming = TextTrimming.CharacterEllipsis,
						MaxWidth = 260.0
					},					Foreground = Application.Current.TryFindResource("AccentBrush") as global::Avalonia.Media.IBrush,					FontSize = 12.0,					Padding = new Thickness(6.0, 1.0, 6.0, 1.0),					Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
				},link),global::ForkPlus.UI.Theme.TransparentButtonStyle);
				button.Click += delegate
				{
					OpenUrl(link);
				};
				UploadLinksPanel.Children.Add(button);
			}
			if (autoHide)
			{
				_uploadLinksAutoHideTimer.Start();
			}
		}

		private void HideUploadLinksButton_Click(object sender, RoutedEventArgs e)
		{
			HideUploadLinksPanel();
		}

		private static string UploadLinkTitle(string link)
		{
			if (TryCreateHttpUri(link, out var uri))
			{
				string path = uri.AbsolutePath.Trim('/');
				if (!string.IsNullOrWhiteSpace(path))
				{
					return uri.Host + "/" + path;
				}
				return uri.Host;
			}
			return link;
		}

		private void UploadLinksAutoHideTimer_Tick(object sender, EventArgs e)
		{
			HideUploadLinksPanel();
		}

		private void HideUploadLinksPanel()
		{
			HideUploadLinksPanel(save: true);
		}

		private void HideUploadLinksPanel(bool save)
	{
		_uploadLinksAutoHideTimer.Stop();
		UploadLinksContainer.Collapse();
		if (save && _latestUploadLinks.Length > 0)
		{
			SaveUploadLinksCollapsed(isCollapsed: true);
		}
	}
	}
}
