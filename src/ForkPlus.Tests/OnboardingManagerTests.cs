// 集成测试（新手引导）：OnboardingManager 行为契约——首次启动未完成引导
//（OnboardingCompleted=false）弹向导并置位保存（看过或跳过均算完成，置位在弹窗
// 前——弹窗期间崩溃/断电不会陷入每次启动重弹）；已完成时幂等直接返回；弹窗异常
// 整体吞掉且不影响置位（启动路径装饰性功能不影响主流程）。注入点：
// ShowWindowForTests（用例结束必须复位，静态钩子泄漏会毒化同进程后续用例）。
// 设置自恢复：还原 OnboardingCompleted 单例值与 settings.json 磁盘内容（对齐
// ReleaseNotesManagerTests 的收尾口径）。
// 另含 OnboardingTourWindow UI 冒烟：4 步翻页（Back/Next/Finish 随步骤切换）、
// 步骤指示器与按钮文案的 zh-Hans 本地化、Skip 关窗；以及 headless 看门狗兜底
// 关闭回归（CI 全新 runner 无 settings.json，首开 MainWindow 的用例必触发首启
// 弹窗，模态无人关闭死锁整分片——防线与 ReleaseNotesWindow 同款）。
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using System.Linq;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.Dialogs;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class OnboardingManagerTests
	{
		[Fact]
		public void FirstLaunch_ShowsTourAndMarksCompletedPersistently()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				bool original = ForkPlusSettings.Default.OnboardingCompleted;
				string path = Path.Combine(App.ForkDirectoryPath, "settings.json");
				string originalContent = File.Exists(path) ? File.ReadAllText(path) : null;
				int showCount = 0;
				try
				{
					ForkPlusSettings.Default.OnboardingCompleted = false;
					OnboardingManager.ShowWindowForTests = delegate { showCount++; };
					OnboardingManager.ShowIfFirstLaunch();
					Assert.Equal(1, showCount);
					Assert.True(ForkPlusSettings.Default.OnboardingCompleted, "看过或跳过均算完成");
					// 持久化验证：settings.json 已带 OnboardingCompleted=true（下次启动不再弹）
					Assert.True(File.Exists(path));
					Assert.True(JObject.Parse(File.ReadAllText(path))["OnboardingCompleted"].Value<bool>());
					// 幂等复核：已完成时第二次调用直接返回
					OnboardingManager.ShowIfFirstLaunch();
					Assert.Equal(1, showCount);
				}
				finally
				{
					OnboardingManager.ShowWindowForTests = null;
					ForkPlusSettings.Default.OnboardingCompleted = original;
					ForkPlusSettings.Default.Save();
					if (originalContent != null)
					{
						File.WriteAllText(path, originalContent);
					}
					else if (File.Exists(path))
					{
						File.Delete(path);
					}
				}
			});
		}

		[Fact]
		public void AlreadyCompleted_NoPopup()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				bool original = ForkPlusSettings.Default.OnboardingCompleted;
				int showCount = 0;
				try
				{
					ForkPlusSettings.Default.OnboardingCompleted = true;
					OnboardingManager.ShowWindowForTests = delegate { showCount++; };
					OnboardingManager.ShowIfFirstLaunch();
					Assert.Equal(0, showCount);
				}
				finally
				{
					OnboardingManager.ShowWindowForTests = null;
					ForkPlusSettings.Default.OnboardingCompleted = original;
				}
			});
		}

		[Fact]
		public void ShowThrows_IsSwallowedFlagStaysSet()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				bool original = ForkPlusSettings.Default.OnboardingCompleted;
				try
				{
					ForkPlusSettings.Default.OnboardingCompleted = false;
					OnboardingManager.ShowWindowForTests = delegate
					{
						throw new InvalidOperationException("ui boom");
					};
					OnboardingManager.ShowIfFirstLaunch(); // 不应抛（装饰性功能不影响主流程）
					// 置位在弹窗前：弹窗异常不影响已完成判定（下次启动不重弹）
					Assert.True(ForkPlusSettings.Default.OnboardingCompleted);
				}
				finally
				{
					OnboardingManager.ShowWindowForTests = null;
					ForkPlusSettings.Default.OnboardingCompleted = original;
				}
			});
		}

		[Fact]
		public void OnboardingTourWindow_StepNavigationAndLocalizedButtons()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				string originalLanguage = ForkPlusSettings.Default.UiLanguage;
				try
				{
					ForkPlusSettings.Default.UiLanguage = "zh-Hans";
					var window = new OnboardingTourWindow();
					window.Show();
					Dispatcher.UIThread.RunJobs();

				// 初始第 1 步：指示器本地化、Back 隐藏、Next 文案本地化
				Assert.Equal(0, window.CurrentStep);
				Assert.Equal(1, window.TourProgress.ColumnDefinitions[0].Width.Value);
				Assert.NotNull(((Border)window.TourProgress.Children[0]).Background);
				Assert.Equal("第 1 步，共 4 步", window.StepIndicatorText);
				Assert.False(window.BackButton.IsVisible, "第一步不应显示 Back");
				Assert.Equal("下一步", window.NextButton.Content as string);

				// Next → 第 2 步：Back 出现、指示器前进
				window.NextButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(1, window.CurrentStep);
				Assert.True(window.BackButton.IsVisible);
				Assert.Equal("第 2 步，共 4 步", window.StepIndicatorText);

				// Back → 回到第 1 步
				window.BackButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
				Dispatcher.UIThread.RunJobs();
				Assert.Equal(0, window.CurrentStep);
				Assert.False(window.BackButton.IsVisible);

				// 连点 Next 走到最后一步：末步 Next 变 Finish（zh-Hans = "完成"，既有键）
				for (int i = 0; i < 3; i++)
				{
					window.NextButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
					Dispatcher.UIThread.RunJobs();
				}
				Assert.Equal(3, window.CurrentStep);
				Assert.Equal(4, window.TourProgress.ColumnDefinitions[0].Width.Value);
				Assert.Equal(0, window.TourProgress.ColumnDefinitions[1].Width.Value);
				Assert.Equal("完成", window.NextButton.Content as string);
				Assert.Equal("第 4 步，共 4 步", window.StepIndicatorText);

					// 末步再点 Next → CloseWithOk 关窗
					window.NextButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
					Dispatcher.UIThread.RunJobs();
					Assert.False(window.IsVisible);
				}
				finally
				{
					ForkPlusSettings.Default.UiLanguage = originalLanguage;
				}
			});
		}

		[Theory]
		[InlineData("de-DE")]
		[InlineData("fr-FR")]
		[InlineData("zh-Hans")]
		[InlineData("ja-JP")]
		[InlineData("en")]
		[InlineData("ko-KR")]
		[InlineData("es-ES")]
		[InlineData("zh-Hant")]
		public void Tour_PagingKeepsNavigationInPlace(string language)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var saved = ForkPlusSettings.Default.UiLanguage;
				OnboardingTourWindow window = null;
				try
				{
					ForkPlusSettings.Default.UiLanguage = language;
					window = new OnboardingTourWindow();
					window.Show();
					Dispatcher.UIThread.RunJobs();
					foreach (bool compact in new[] { false, true })
					{
						if (compact)
						{
							window.Width = window.MinWidth;
							window.Height = window.MinHeight;
							Dispatcher.UIThread.RunJobs();
						}
						var next = window.NextButton.TranslatePoint(default, window).Value;
						for (int index = 0; index < 4; index++)
						{
							Assert.Equal(index, window.CurrentStep);
							foreach (var route in new[] { window.SingleRoute, window.MultiRoute })
							{
								UiClick.Click(route);
								Assert.Equal(route == window.MultiRoute, window.IsMultiRepository);
								Assert.Equal(next.Y, window.NextButton.TranslatePoint(default, window).Value.Y);
								Assert.True(next.Y + window.NextButton.Bounds.Height <= window.ClientSize.Height);
								Assert.True(window.StepScroll.Extent.Width <= window.StepScroll.Viewport.Width + 1);
								Assert.True(window.StepScroll.Viewport.Height > 95);
								Assert.True(window.MultiRoute.TranslatePoint(default, window).Value.X + window.MultiRoute.Bounds.Width
									<= window.StepIndicatorTextBlock.TranslatePoint(default, window).Value.X, language);
								Assert.False(string.IsNullOrEmpty(window.StepTitle.Text));
								if (index == 0)
								{
									foreach (var card in new[] { window.RepositorySample, window.WorkspaceSample })
									{
										var labels = card.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).ToList();
										Assert.True(labels.Count >= 3);
										foreach (var label in labels)
										{
											Point origin = label.TranslatePoint(default, card).Value;
											Assert.InRange(origin.Y, 4, card.Bounds.Height - label.Bounds.Height - 4);
											Assert.InRange(origin.X, 4, card.Bounds.Width - label.Bounds.Width - 4);
											Assert.True(label.Bounds.Height >= label.FontSize);
										}
									}
								}
								if (index == 0 && language == "zh-Hans")
									Assert.Equal(route == window.SingleRoute ? "欢迎使用 ForkPlus" : "打开工作区根目录", window.StepTitle.Text);
							}
							if (index < 3) UiClick.Click(window.NextButton);
						}
						while (window.CurrentStep > 0) UiClick.Click(window.BackButton);
					}
				}
				finally
				{
					window?.Close();
					ForkPlusSettings.Default.UiLanguage = saved;
				}
			});
		}

		[Fact]
		public void Tour_ExamplesRememberDraftSelectionsAndNeverChangeFirstLaunchSettings()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var settings = ForkPlusSettings.Default;
				var saved = (settings.UiLanguage, settings.OnboardingCompleted);
				settings.UiLanguage = "zh-Hans";
				settings.OnboardingCompleted = false;
				var window = new OnboardingTourWindow(true);
				try
				{
					HeadlessAppBootstrap.TestOwnedTour = window;
					window.Show();
					Dispatcher.UIThread.RunJobs();
					Assert.True(window.IsMultiRepository);
					WorkspaceNavigationTests.SaveWorkspace(window, "intro-workspace");
					UiClick.Click(window.RepositorySample);
					Assert.False(window.IsMultiRepository);
					WorkspaceNavigationTests.SaveWorkspace(window, "intro-open");
					void KeyPress(Key key)
					{
						window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });
						Dispatcher.UIThread.RunJobs();
					}
					KeyPress(Key.Right);
					Assert.True(window.CommitSample.IsEffectivelyVisible);
					UiClick.Click(window.DocsCommit);
					Assert.Equal("README.md", window.CommitPath.Text);
					Assert.Contains("Release", window.AfterLine.Text);
					WorkspaceNavigationTests.SaveWorkspace(window, "intro-history");
					UiClick.Click(window.MultiRoute);
					Assert.True(window.StartSample.IsEffectivelyVisible);
					Assert.False(window.CommitSample.IsEffectivelyVisible);
					Assert.Equal("git mm start feature/search -j 4 client", window.StartCommand.Text);
					window.CoreRepo.IsChecked = true;
					Dispatcher.UIThread.RunJobs();
					Assert.EndsWith(" client core", window.StartCommand.Text);
					WorkspaceNavigationTests.SaveWorkspace(window, "intro-start");
					window.CoreRepo.IsChecked = false;
					window.ClientRepo.IsChecked = false;
					Assert.DoesNotContain("git mm", window.StartCommand.Text);
					window.DocsRepo.IsChecked = true;
					UiClick.Click(window.NextButton);
					Assert.Equal("git mm sync", window.MmAction.Text);
					UiClick.Click(window.UploadOption);
					Assert.Equal("git mm upload", window.MmAction.Text);
					E2e24AiTests.CheckInDarkTheme(window, "intro-upload", () => Assert.True(window.SyncSample.IsEffectivelyVisible));
					KeyPress(Key.Left);
					Assert.EndsWith(" docs", window.StartCommand.Text);
					UiClick.Click(window.SingleRoute);
					Assert.Equal("README.md", window.CommitPath.Text);
					UiClick.Click(window.NextButton);
					UiClick.Click(window.StageSource);
					Assert.Equal("已暂存", window.SourceState.Text);
					Assert.Equal("未暂存", window.DocsState.Text);
					WorkspaceNavigationTests.SaveWorkspace(window, "intro-stage");
					UiClick.Click(window.StageSource);
					Assert.Equal("未暂存", window.SourceState.Text);
					UiClick.Click(window.NextButton);
					string firstTopic = window.TopicText.Text;
					UiClick.Click(window.Topics.Children.OfType<Button>().Last());
					Assert.NotEqual(firstTopic, window.TopicText.Text);
					KeyPress(Key.Right);
					Assert.True(window.IsVisible);
					Assert.Equal(3, window.CurrentStep);
					KeyPress(Key.Escape);
					Assert.False(window.IsVisible);
					Assert.False(settings.OnboardingCompleted);
				}
				finally
				{
					HeadlessAppBootstrap.TestOwnedTour = null;
					window.Close();
					(settings.UiLanguage, settings.OnboardingCompleted) = saved;
				}
			});
		}

		[Fact]
		public void OnboardingTourWindow_SkipButtonClosesImmediately()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var window = new OnboardingTourWindow();
				window.Show();
				Dispatcher.UIThread.RunJobs();
				Assert.True(window.IsVisible);
				window.SkipButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
				Dispatcher.UIThread.RunJobs();
				Assert.False(window.IsVisible);
				Assert.True(window.CurrentStep == 0, "Skip 不推进步骤，直接关窗");
			});
		}

		[Fact]
		public void VisibleOnboardingTourWindow_IsAutoClosedByWatchdog_AfterGracePeriod()
		{
			// 回归防线（对齐 ReleaseNotesWindow 看门狗用例）：CI 全新 runner 无
			// settings.json，首开 MainWindow 的用例必触发首启引导弹窗，模态
			// ShowDialog 在 headless 下无人点 Close → PushFrame 永不退出 → UI
			// 线程死锁。看门狗 3s 宽限 + Run 收尾 immediate 兜底关闭。断言：
			// ①宽限期内不误关；②func 返回后收尾关闭；③步骤指示器文本被捕获可断言。
			// 窗口在 UI 线程创建/读取（Avalonia 线程归属铁律），故终态经第二个 Run 复核。
			var holder = new OnboardingTourWindow[1];
			HeadlessAppBootstrap.Run(delegate
			{
				HeadlessAppBootstrap.ClearCapturedOnboardingTours();
				var window = new OnboardingTourWindow();
				holder[0] = window;
				window.Show();
				Dispatcher.UIThread.RunJobs();
				Assert.True(window.IsVisible, "宽限期内不应被关闭（首见只记时间戳）");
				// 故意不关窗口：func 返回后的 Run 收尾扫描（immediate）负责兜底关闭
			});
			bool closed = false;
			HeadlessAppBootstrap.Run(delegate
			{
				closed = !holder[0].IsVisible; // UI 线程复核终态（首个 Run 的收尾已执行）
			});
			Assert.True(closed, "Run 收尾应兜底关闭泄漏的 OnboardingTourWindow（模态场景 UI 线程即由此解锁）");
			Assert.Contains(HeadlessAppBootstrap.PeekCapturedOnboardingTours(),
				delegate (string t) { return t != null && t.Contains("1"); });
		}
	}
}
