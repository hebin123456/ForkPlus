// 诊断复现（2026-09-07，"Linux 持久化失效（每次启动弹引导）"）：
// 核心链路 round-trip：设置 Guid（欢迎窗口完成时的生产调用序）→ Save()（AtomicWrite）→
// 文件真实落盘（~/.local/share/ForkPlus/settings.json，App.ForkDirectoryPath）→ Load() 回读。
// 已排除项：Encode/Decode 键对齐（Guid 两侧都有）；Avalonia 12.1.1 Design.IsDesignMode 仅
// Previewer 注入（internal setter，正常运行恒 false）；MigrateLegacyAppData 只拷贝不删除；
// WriteFile 已跨平台（Unix 走 File.Replace/File.Move）。
// 测试自恢复：结束还原 settings.json 原内容与 Default.Guid 原值，避免污染同进程后续测试。
using System;
using System.IO;
using ForkPlus.Settings;
using ForkPlus.UI;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class SettingsPersistenceRoundTripTests
	{
		private readonly ITestOutputHelper _output;

		public SettingsPersistenceRoundTripTests(ITestOutputHelper output)
		{
			_output = output;
		}

		[Theory]
		[InlineData("v6.6.4", false)]
		[InlineData("v7.0.0", true)]
		[InlineData("v7.0.1", true)]
		[InlineData("v10.0.0", true)]
		public void PreviewCanUpdateToStableRelease(string latest, bool update)
		{
			Assert.Equal(update, UpdateChecker.IsNewerVersion(latest, "7.0.0-preview.1"));
		}

		[Fact]
		public void AdaptiveHistory_MigratesTheOldDefaultAndRoundTripsManualLayouts()
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var legacy = new JObject { ["RevisionListOrientation"] = (int)RevisionListOrientation.Horizontal };
				var settings = ForkPlusSettings.Decode(legacy);
				Assert.Equal(RevisionListOrientation.Automatic, settings.RevisionListOrientation);
				Assert.Equal(248, settings.SidebarColumnWidth);
				legacy["RevisionListOrientation"] = (int)RevisionListOrientation.Vertical;
				Assert.Equal(RevisionListOrientation.Vertical, ForkPlusSettings.Decode(legacy).RevisionListOrientation);
				settings.InspectorWidth = 461;
				settings.CommitSidebarWidth = 392;
				settings.CommitViewColumnWidth = 255;
				foreach (var mode in Enum.GetValues<RevisionListOrientation>())
				{
					settings.RevisionListOrientation = mode;
					var encoded = ForkPlusSettings.Encode(settings);
					Assert.InRange((int)encoded["RevisionListOrientation"], 0, 1);
					var copy = ForkPlusSettings.Decode(encoded);
					Assert.Equal(mode, copy.RevisionListOrientation);
					Assert.Equal(461, copy.InspectorWidth);
					Assert.Equal(392, copy.CommitSidebarWidth);
					Assert.Equal(255, copy.CommitViewColumnWidth);
				}
			});
		}

		[Fact]
		public void SettingsSave_WritesFileAndLoadRoundTripsGuid()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				string path = Path.Combine(App.ForkDirectoryPath, "settings.json");
				string? originalContent = File.Exists(path) ? File.ReadAllText(path) : null;
				string? originalGuid = ForkPlusSettings.Default.Guid;
				bool rail = ForkPlusSettings.Default.ShowNavigationRail;
				bool compact = ForkPlusSettings.Default.CompactMenu;
				try
				{
					// 生产调用序（WelcomeWindow.OnSubmit 完成）：赋 Guid + Save
					string marker = "e2e-persist-roundtrip-" + Guid.NewGuid().ToString("N").Substring(0, 8);
					ForkPlusSettings.Default.Guid = marker;
					ForkPlusSettings.Default.ShowNavigationRail = !rail;
					ForkPlusSettings.Default.CompactMenu = !compact;
					ForkPlusSettings.Default.Save();

					Assert.True(File.Exists(path), "settings.json 应落盘（Linux 写路径验证）");
					string content = File.ReadAllText(path);
					Assert.Contains(marker, content);
					_output.WriteLine($"saved-to={path}, len={content.Length}, marker-ok");

					// 回读（下次启动的 Load 路径）
					ForkPlusSettings reloaded = ForkPlusSettings.Load();
					Assert.Equal(marker, reloaded.Guid);
					Assert.Equal(!rail, reloaded.ShowNavigationRail);
					Assert.Equal(!compact, reloaded.CompactMenu);
					_output.WriteLine($"reload-guid={reloaded.Guid}");
				}
				finally
				{
					// 还原：文件内容 + 单例状态（进程内共享，避免污染同进程其他测试）
					if (originalContent != null)
					{
						File.WriteAllText(path, originalContent);
					}
					else if (File.Exists(path))
					{
						File.Delete(path);
					}
					ForkPlusSettings.Default.Guid = originalGuid;
					ForkPlusSettings.Default.ShowNavigationRail = rail;
					ForkPlusSettings.Default.CompactMenu = compact;
				}
			});
		}
	}
}
