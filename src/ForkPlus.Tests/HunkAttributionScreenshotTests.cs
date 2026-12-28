using System;
using System.Linq;
using Avalonia.Controls;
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
	/// v5.7.0-feature：hunk 级归属的 headless 实际操作 + 截图证据。
	/// 真实走一遍：多 hunk diff → 按 hunk 提取 patch → 打两个标签加入 → 分组展示 → 生成合并 patch。
	/// 截图存 docs/evidence/e2e/hunk-attribution/。
	/// </summary>
	[Collection("HeadlessAvalonia")]
	public class HunkAttributionScreenshotTests
	{
		private const string ModuleDir = "hunk-attribution";

		/// <summary>构造一个含两个改动块（hunk）的 diff：一处修 bug，一处新功能。</summary>
		private static Diff MakeMultiHunkDiff()
		{
			string[] lines =
			{
				"using System;\n",                              // 0
				"\n",                                           // 1
				"public class OrderService\n",                  // 2
				"{\n",                                          // 3
				"    public decimal Total(Order order)\n",       // 4
				"    {\n",                                      // 5
				"        if (order == null) return 0;\n",        // 6  hunk1 新增
				"        return order.Amount;\n",                // 7
				"    }\n",                                      // 8
				"\n",                                           // 9
				"    public decimal Discount(Order order)\n",    // 10
				"    {\n",                                      // 11
				"        return order.Amount * 0.9m;\n",         // 12 hunk2 新增
				"    }\n",                                      // 13
				"}\n"                                           // 14
			};
			var sub1 = new SubChunk(new Range(0, 0), new Range(0, 0), new Range(6, 7), new Range(0, 0), NoNewLineAtEndOfFile.None);
			var chunk1 = new Chunk(6, 0, 6, 1, null, new[] { sub1 });
			var sub2 = new SubChunk(new Range(0, 0), new Range(0, 0), new Range(12, 13), new Range(0, 0), NoNewLineAtEndOfFile.None);
			var chunk2 = new Chunk(12, 0, 12, 1, null, new[] { sub2 });
			return new Diff("OrderService.cs", "OrderService.cs", new FileMode(100644), new FileMode(100644), "aaa", "bbb", lines, new[] { chunk1, chunk2 }, null, Diff.FileType.Text, false);
		}

		[Fact]
		public void HunkAttribution_RealInteraction_ScreenshotEvidence()
		{
				HeadlessAppBootstrap.EnsureStarted();
			HeadlessAppBootstrap.Run(() =>
			{
				// 截图切到简体中文，验证 i18n 生效（原来写死中文原文，切换语言无效）。
				string originalLanguage = ForkPlusSettings.Default.UiLanguage;
				ForkPlusSettings.Default.UiLanguage = "zh-Hans";
				try
				{
				Diff diff = MakeMultiHunkDiff();
				var editor = new CommitCodeEditor(DiffViewMode.Split);
				editor.VisualPatch = VisualPatch.CreateVisualPatch(diff, false, DiffLocation.Unstaged);
				editor.IsStaged = false;
				Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);

				var service = new HunkAttributionService();

				// 操作 1：从第一个 hunk 提取 patch（与"选中行→Copy as Patch/加入归属"同一 ExtractPatch 核心），
				//         打标签 fix/bug 加入
				string patch1 = CopyAsPatchCommand.GetPatchStringForLineIndexes(diff, new[] { 6 });
				Assert.False(string.IsNullOrWhiteSpace(patch1));
				Assert.NotNull(service.Add("fix/bug", "OrderService.cs", patch1, 1));

				// 操作 2：第二个 hunk → 标签 feat/coupon 加入
				string patch2 = CopyAsPatchCommand.GetPatchStringForLineIndexes(diff, new[] { 12 });
				Assert.False(string.IsNullOrWhiteSpace(patch2));
				Assert.NotNull(service.Add("feat/coupon", "OrderService.cs", patch2, 1));

				// 操作 3：同文件再补一条 fix/bug（模拟另一处小修），验证同标签合并
				string patch3 = CopyAsPatchCommand.GetPatchStringForLineIndexes(diff, new[] { 6 });
				Assert.NotNull(service.Add("fix/bug", "OrderService.cs", patch3, 1));

				// 断言：3 条记录、2 个标签；每组导出独立 patch
				Assert.Equal(3, service.Count);
				Assert.Equal(new[] { "fix/bug", "feat/coupon" }, service.GetLabels());
				string bugPatch = service.BuildGroupPatch("fix/bug");
				string featPatch = service.BuildGroupPatch("feat/coupon");
				Assert.Contains("OrderService.cs", bugPatch);
				Assert.Contains("OrderService.cs", featPatch);
				Assert.NotEqual(bugPatch, featPatch);
				// fix/bug 组含两条 patch（两个 diff --git 头）
				Assert.Equal(2, bugPatch.Split(new[] { "diff --git" }, StringSplitOptions.None).Length - 1);

				// 打开归属管理器窗口（真实窗口、真实服务数据），截图
				var window = new HunkAttributionWindow(service, editor, "OrderService.cs");
				window.Show();
				Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
				// v5.7.0-feature：验证新增的 AI 按钮已国际化（zh-Hans 下应为中文，不再是英文原文）。
				var aiSuggestButton = window.FindControl<Button>("AiSuggestLabelButton");
				var aiGroupButton = window.FindControl<Button>("AiGroupButton");
				Assert.NotNull(aiSuggestButton);
				Assert.NotNull(aiGroupButton);
				Assert.Equal("AI 建议标签", Assert.IsAssignableFrom<Panel>(aiSuggestButton.Content).Children.OfType<TextBlock>().Single().Text);
				Assert.Equal("AI 智能分组", Assert.IsAssignableFrom<Panel>(aiGroupButton.Content).Children.OfType<TextBlock>().Single().Text);
				ScreenshotHelper.Snap(window, "01-hunk-attribution-manager", ModuleDir);

				// 再截一张：只留一个标签组的明细选中态（点选分组列表首项）
				var groupList = window.FindControl<ListBox>("GroupListBox");
				Assert.NotNull(groupList);
				groupList.SelectedIndex = 0;
				Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
				ScreenshotHelper.Snap(window, "02-hunk-attribution-group-detail", ModuleDir);

				window.Close();
				}
				finally
				{
					ForkPlusSettings.Default.UiLanguage = originalLanguage;
				}
			});
		}
	}
}
