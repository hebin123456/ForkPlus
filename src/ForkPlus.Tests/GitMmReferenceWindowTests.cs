using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class GitMmReferenceWindowTests
	{
		private static string Body(GitMmReferenceWindow window) =>
			string.Join("\n", window.ManualWebView.GetVisualDescendants().OfType<TextBlock>()
				.Select(block => block.Text ?? block.Inlines?.Text));

		private static void Show(GitMmReferenceWindow window)
		{
			window.Show();
			Assert.True(UiClick.WaitFor(() => window.ManualWebView.Content is ScrollViewer || window.ManualFallback.IsVisible));
			Dispatcher.UIThread.RunJobs();
		}

		[Theory]
		[InlineData("zh-Hans", "git mm 命令参考")]
		[InlineData("zh-Hant", "git mm 命令參考")]
		[InlineData("en", "git mm Command Reference")]
		[InlineData("ja-JP", "git mm コマンドリファレンス")]
		[InlineData("ko-KR", "git mm 명령 참조")]
		[InlineData("de-DE", "git mm Befehlsreferenz")]
		[InlineData("fr-FR", "Référence des commandes git mm")]
		[InlineData("es-ES", "Referencia de comandos git mm")]
		public void BuiltInManual_MatchesInterfaceLanguage(string code, string heading)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				string original = settings.UiLanguage;
				try
				{
					settings.UiLanguage = code;
					var window = new GitMmReferenceWindow();
					try
					{
						Show(window);
						Assert.Equal(code, Assert.IsType<ListBoxItem>(window.ManualLanguages.SelectedItem).Tag);
						Assert.Contains(heading, Body(window));
						Assert.DoesNotContain("README.", Body(window));
					}
					finally { window.Close(); }
				}
				finally { settings.UiLanguage = original; }
			});
		}

		[Fact]
		public void LanguageBar_ClickThroughAllDocumentsAndBack_StaysInDialog()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string original = ForkPlusSettings.Default.UiLanguage;
				var window = new GitMmReferenceWindow { Width = 560, Height = 450 };
				try
				{
					Show(window);
					var items = window.ManualLanguages.Items.Cast<ListBoxItem>().ToArray();
					Assert.Equal(8, items.Length);
					Assert.Equal(new[] { 4, 4 }, items.GroupBy(x => x.Bounds.Y).Select(row => row.Count()));
					var start = Assert.IsType<ListBoxItem>(window.ManualLanguages.SelectedItem);
					foreach (var item in items.Where(item => item != start).Append(start))
					{
						var viewer = Assert.IsType<ScrollViewer>(window.ManualWebView.Content);
						viewer.ScrollToEnd();
						Dispatcher.UIThread.RunJobs();
						Assert.True(viewer.Offset.Y > 0);
						var point = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), window).Value;
						window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
						window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
						Dispatcher.UIThread.RunJobs();
						Assert.Same(item, window.ManualLanguages.SelectedItem);
						string path = GitMmReferenceWindow.ManualPath(Path.Combine(AppContext.BaseDirectory, "Docs"), (string)item.Tag);
						string heading = File.ReadLines(path).First(line => line.StartsWith("# ", StringComparison.Ordinal))[2..];
						string body = Body(window);
						Assert.Contains(heading, body);
						Assert.Contains("git mm sync", body);
						Assert.DoesNotContain("README.", body);
						Assert.DoesNotContain("English |", body);
						Assert.Equal(0, viewer.Offset.Y);
						Assert.True(window.IsVisible);
						Assert.Equal(original, ForkPlusSettings.Default.UiLanguage);
					}
					WorkspaceNavigationTests.SaveWorkspace(window, "gitmm-manual-compact");
					window.Width = 860;
					window.Height = 680;
					window.ManualLanguages.SelectedItem = items.Single(x => (string)x.Tag == "en");
					Dispatcher.UIThread.RunJobs();
					Assert.Single(items.GroupBy(x => x.Bounds.Y));
					E2e24AiTests.CheckInDarkTheme(window, "gitmm-manual", () => Assert.Contains("git mm Command Reference", Body(window)));
				}
				finally { window.Close(); }
			});
		}

		[Fact]
		public void LanguageBar_KeyboardMovesAcrossRowsAndBack()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				string original = ForkPlusSettings.Default.UiLanguage;
				var window = new GitMmReferenceWindow { Width = 560, Height = 420 };
				try
				{
					Show(window);
					window.ManualLanguages.SelectedIndex = 0;
					var first = Assert.IsType<ListBoxItem>(window.ManualLanguages.SelectedItem);
					Assert.True(first.Focus(NavigationMethod.Tab));
					void Press(PhysicalKey key)
					{
						window.KeyPressQwerty(key, RawInputModifiers.None);
						window.KeyReleaseQwerty(key, RawInputModifiers.None);
						Dispatcher.UIThread.RunJobs();
					}
					Press(PhysicalKey.ArrowRight);
					Assert.Equal(1, window.ManualLanguages.SelectedIndex);
					Assert.Contains("git mm 命令参考", Body(window));
					Press(PhysicalKey.ArrowDown);
					Assert.Equal(5, window.ManualLanguages.SelectedIndex);
					Assert.True(window.ManualLanguages.IsKeyboardFocusWithin);
					Press(PhysicalKey.ArrowUp);
					Press(PhysicalKey.ArrowLeft);
					Assert.Same(first, window.ManualLanguages.SelectedItem);
					Assert.Contains("git mm Command Reference", Body(window));
					window.Width = 860;
					Dispatcher.UIThread.RunJobs();
					Press(PhysicalKey.End);
					Assert.Contains("Referencia de comandos git mm", Body(window));
					Press(PhysicalKey.Home);
					Assert.Same(first, window.ManualLanguages.SelectedItem);
					Assert.Equal(original, ForkPlusSettings.Default.UiLanguage);
				}
				finally { window.Close(); }
			});
		}

		[Fact]
		public void PartialInstall_FallsBackAndRecoversFromAMissingDocument()
		{
			string root = Directory.CreateTempSubdirectory().FullName;
			try
			{
				File.WriteAllText(Path.Combine(root, "gitmm.en.md"), "# Offline");
				var french = Path.Combine(root, "gitmm.fr.md");
				File.WriteAllText(french, "# Local");
				HeadlessAppBootstrap.Run(() =>
				{
					var settings = ForkPlusSettings.Default;
					string original = settings.UiLanguage;
					var window = new GitMmReferenceWindow(root);
					try
					{
						settings.UiLanguage = "ko-KR";
						Show(window);
						Assert.Equal(2, window.ManualLanguages.ItemCount);
						Assert.Contains("Offline", Body(window));
						File.Delete(french);
						window.ManualLanguages.SelectedIndex = 1;
						Assert.True(window.ManualFallback.IsVisible);
						window.ManualLanguages.SelectedIndex = 0;
						Assert.False(window.ManualFallback.IsVisible);
						Assert.True(window.ManualWebView.IsVisible);
						Assert.Contains("Offline", Body(window));
						Assert.Equal("ko-KR", settings.UiLanguage);
					}
					finally
					{
						window.Close();
						settings.UiLanguage = original;
					}
				});
				Assert.Null(GitMmReferenceWindow.ManualPath(root, "../README"));
			}
			finally { Directory.Delete(root, true); }
		}

		[Fact]
		public void ManualBody_DoesNotStripExampleLinks()
		{
			string markdown = "# Title\n\n## Docs\n[English](README.en.md) | [简体中文](README.md)";
			Assert.Equal(markdown, GitMmReferenceWindow.ManualBody(markdown));
		}

		[Fact]
		public void MarkdownToHtml_RendersPipeTablesAsHtmlTables()
		{
			string markdown = "## Flags\n\n| Flag | Description |\n| --- | --- |\n| `-a` | Fetch all branches. |\n";

			var result = GitMmReferenceWindow.MarkdownToHtml(markdown);

			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.Contains("<table>", result.Result);
			// 迁移修复：原版此断言写错（原仓库就坏，与平台无关）——`-a` 在第三行是数据行
			// （tbody/td），不是表头（thead/th）。实测输出：header 行 → <th>Flag</th>，
			// 数据行 → <td><code>-a</code></td>（代码片段转换正确）。
			Assert.Contains("<th>Flag</th>", result.Result);
			Assert.Contains("<td><code>-a</code></td>", result.Result);
			Assert.DoesNotContain("&lt;table&gt;", result.Result);
		}
	}
}
