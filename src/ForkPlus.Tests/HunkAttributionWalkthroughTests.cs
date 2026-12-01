using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ForkPlus.Git.Diff;
using ForkPlus.Git.Diff.Presentation;
using ForkPlus.UI.Controls.Commands;
using ForkPlus.UI.Controls.Editor.Diff;
using ForkPlus.UI.Dialogs;
using ForkPlus.Settings;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// v5.7.0-feature：hunk 归属功能的「场景化分步演示」截图。
	/// 用一个 OrderService.cs 同时改了 3 处（修 bug / 新功能 / 重构）的真实场景，
	/// 逐帧记录：diff 全貌 → 选中 bug 段 → 右键菜单 → 打标签加入 → 分组 → 导出结果。
	/// 所有帧均为 Avalonia.Headless 真实窗口渲染，切到 zh-Hans。
	/// 截图存 docs/evidence/e2e/hunk-attribution-walkthrough/。
	/// </summary>
	[Collection("HeadlessAvalonia")]
	public class HunkAttributionWalkthroughTests
	{
		private const string ModuleDir = "hunk-attribution-walkthrough";
		private const string Font = "Microsoft YaHei";

		/// <summary>含 3 个真实 hunk 的 diff：修 bug / 新功能 / 重构。</summary>
		private static Diff MakeScenarioDiff()
		{
			string[] lines =
			{
				"using System;\n",                                  // 0
				"\n",                                               // 1
				"public class OrderService\n",                      // 2
				"{\n",                                              // 3
				"    public decimal Total(Order order)\n",           // 4
				"    {\n",                                          // 5
				"        if (order == null) return 0;\n",            // 6  hunk1: 修 bug
				"        return order.Amount;\n",                    // 7
				"    }\n",                                          // 8
				"\n",                                               // 9
				"    public decimal Discount(Order order)\n",        // 10
				"    {\n",                                          // 11
				"        return order.Amount * 0.9m;\n",             // 12 hunk2: 新功能（折扣）
				"    }\n",                                          // 13
				"\n",                                               // 14
				"    public void Log(Order order)\n",                // 15
				"    {\n",                                          // 16
				"        Console.WriteLine($\"Order {order.Id}\");\n",// 17 hunk3: 重构（结构化日志）
				"    }\n",                                          // 18
				"}\n"                                               // 19
			};
			var sub1 = new SubChunk(new Range(0, 0), new Range(0, 0), new Range(6, 7), new Range(0, 0), NoNewLineAtEndOfFile.None);
			var chunk1 = new Chunk(6, 0, 6, 1, null, new[] { sub1 });
			var sub2 = new SubChunk(new Range(0, 0), new Range(0, 0), new Range(12, 13), new Range(0, 0), NoNewLineAtEndOfFile.None);
			var chunk2 = new Chunk(12, 0, 12, 1, null, new[] { sub2 });
			var sub3 = new SubChunk(new Range(0, 0), new Range(0, 0), new Range(17, 18), new Range(0, 0), NoNewLineAtEndOfFile.None);
			var chunk3 = new Chunk(17, 0, 17, 1, null, new[] { sub3 });
			return new Diff("OrderService.cs", "OrderService.cs", new FileMode(100644), new FileMode(100644), "aaa", "bbb", lines, new[] { chunk1, chunk2, chunk3 }, null, Diff.FileType.Text, false);
		}

		private static CommitCodeEditor CreateEditor(Diff diff)
		{
			var editor = new CommitCodeEditor(DiffViewMode.Split);
			editor.VisualPatch = VisualPatch.CreateVisualPatch(diff, false, DiffLocation.Unstaged);
			editor.IsStaged = false;
			Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
			return editor;
		}

		private static void SelectText(CommitCodeEditor editor, string needle)
		{
			int start = editor.Text.IndexOf(needle, StringComparison.Ordinal);
			Assert.True(start >= 0, "diff 文本中找不到: " + needle);
			editor.Select(start, needle.Length);
			Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
		}

		private static TextBlock Label(string text, double size, FontStyle style = FontStyle.Normal)
		{
			return new TextBlock
			{
				Text = text,
				FontSize = size,
				FontFamily = new FontFamily(Font),
				FontStyle = style,
				Foreground = Brushes.Black,
				TextWrapping = TextWrapping.Wrap
			};
		}

		[Fact]
		public void Walkthrough_ScenarioFrames()
		{
			HeadlessAppBootstrap.EnsureStarted();
			HeadlessAppBootstrap.Run(() =>
			{
				string originalLanguage = ForkPlusSettings.Default.UiLanguage;
				ForkPlusSettings.Default.UiLanguage = "zh-Hans";
				try
				{
					Diff diff = MakeScenarioDiff();

					// ===== 帧1：场景全貌——一个文件 3 处改动 =====
					{
						var editor = CreateEditor(diff);
						var header = Label("场景：OrderService.cs 同时改了 3 处 —— ① 修 bug  ② 新功能  ③ 重构", 14);
						var sceneGrid = new Grid { Margin = new Thickness(0) };
						sceneGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
						sceneGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
						sceneGrid.Children.Add(new Border { Child = header, Padding = new Thickness(14, 10, 14, 6) });
						sceneGrid.Children.Add(editor);
						Grid.SetRow(editor, 1);
						var win = new Window
						{
							Width = 960, Height = 520, Title = "场景",
							Background = Brushes.White,
							Content = sceneGrid
						};
						win.Show();
						Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
						ScreenshotHelper.Snap(win, "01-scenario-diff", ModuleDir);
						win.Close();
					}

					// ===== 帧2：选中 bug 段 + 右键菜单 =====
					{
						var editor = CreateEditor(diff);
						SelectText(editor, "if (order == null) return 0;");
						var ctx = new ContextMenu();
						ctx.Items.Add(new MenuItem { Header = "复制" });
						ctx.Items.Add(new MenuItem { Header = "复制为补丁" });
						ctx.Items.Add(new Separator());
						ctx.Items.Add(new MenuItem { Header = "Hunk 归属…  (Ctrl+Shift+A)" });
						editor.ContextMenu = ctx;

						var header = Label("第 1 步：选中「修 bug」这段改动 → 右键，选「Hunk 归属…」", 14);
						var hint = Label("选区按意图打标签，这样同文件里的 3 处改动就能分开处理，不用 stash 反复切分支。", 12);
						var menuPanel = new Border
						{
							BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
							Background = Brushes.WhiteSmoke, Padding = new Thickness(8, 4),
							Child = new StackPanel
							{
								Children =
								{
									Label("复制", 13), Label("复制为补丁  (Ctrl+Shift+C)", 13),
									Label("——————————————————", 12),
									Label("Hunk 归属…  (Ctrl+Shift+A)", 13, FontStyle.Italic)
								}
							}
						};
						var grid = new Grid { Margin = new Thickness(10) };
						grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
						grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
						grid.Children.Add(new StackPanel { Children = { header, hint } });
						var inner = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }, new ColumnDefinition { Width = GridLength.Auto } } };
						inner.Children.Add(editor);
						Grid.SetColumn(editor, 0);
						Grid.SetColumn(menuPanel, 1);
						inner.Children.Add(menuPanel);
						grid.Children.Add(inner);
						Grid.SetRow(inner, 1);
						var win = new Window { Width = 1040, Height = 540, Title = "选中并右键", Background = Brushes.White, Content = grid };
						win.Show();
						Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
						ScreenshotHelper.Snap(win, "02-select-and-menu", ModuleDir);
						win.Close();
					}

					// ===== 帧3-5：管理器操作（真实窗口 + 真实服务） =====
					var service = new HunkAttributionService();
					string patchBug = CopyAsPatchCommand.GetPatchStringForLineIndexes(diff, new[] { 6 });
					string patchFeat = CopyAsPatchCommand.GetPatchStringForLineIndexes(diff, new[] { 12 });
					string patchRefactor = CopyAsPatchCommand.GetPatchStringForLineIndexes(diff, new[] { 17 });

					// 帧3：加入 fix/bug 后
					service.Add("fix/bug", "OrderService.cs", patchBug, 1);
					{
						var win = new HunkAttributionWindow(service, CreateEditor(diff), "OrderService.cs");
						win.Show();
						Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
						ScreenshotHelper.Snap(win, "03-add-fix-bug", ModuleDir);
						win.Close();
					}

					// 帧4：再加入新功能和重构两个标签
					service.Add("feat/discount", "OrderService.cs", patchFeat, 1);
					service.Add("refactor/log", "OrderService.cs", patchRefactor, 1);
					{
						var win = new HunkAttributionWindow(service, CreateEditor(diff), "OrderService.cs");
						win.Show();
						Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
						ScreenshotHelper.Snap(win, "04-three-groups", ModuleDir);
						win.Close();
					}

					// 帧5：导出结果——把生成的 patch 内容展示在只读窗口
					{
						IDictionary<string, string> patches = service.BuildAllGroupPatches();
						Assert.Equal(3, patches.Count);
						var sb = new System.Text.StringBuilder();
						foreach (var kvp in patches)
						{
							string safe = kvp.Key.Replace('/', '_');
							sb.AppendLine("===== hunk-" + safe + ".patch =====");
							sb.AppendLine(kvp.Value.TrimEnd());
							sb.AppendLine();
						}
						var header = Label("第 5 步：按标签全部导出 → 每个标签一个独立 .patch，可分别 git apply / 单独提交", 14);
						var code = new TextBox
						{
							Text = sb.ToString(), IsReadOnly = true, AcceptsReturn = true,
							FontFamily = new FontFamily("Consolas"), FontSize = 12
						};
						ScrollViewer.SetVerticalScrollBarVisibility(code, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);
						var grid = new Grid { Margin = new Thickness(10) };
						grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
						grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
						grid.Children.Add(header);
						grid.Children.Add(code);
						Grid.SetRow(code, 1);
						var win = new Window { Width = 900, Height = 560, Title = "导出结果", Background = Brushes.White, Content = grid };
						win.Show();
						Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
						ScreenshotHelper.Snap(win, "05-export-result", ModuleDir);
						win.Close();
					}
				}
				finally
				{
					ForkPlusSettings.Default.UiLanguage = originalLanguage;
				}
			});
		}
	}
}
