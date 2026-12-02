using System;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// v5.7.1：偏好设置「通用」页底部"最新版本获取地址 + 禁用更新"的 headless 截图证据。
	/// 切 zh-Hans 验证 i18n；勾选禁用后验证地址框置灰；截图存 docs/evidence/e2e/update-settings/。
	/// </summary>
	[Collection("HeadlessAvalonia")]
	public class GeneralUpdateSettingsScreenshotTests
	{
		private const string ModuleDir = "update-settings";

		[Fact]
		public void GeneralPage_UpdateSettings_RendersLocalizedAndDisablesCorrectly()
		{
			Dispatcher.UIThread.Invoke(() =>
			{
				string originalLanguage = ForkPlusSettings.Default.UiLanguage;
				string originalUrl = ForkPlusSettings.Default.UpdateCheckUrl;
				bool originalDisabled = ForkPlusSettings.Default.DisableUpdateCheck;
				ForkPlusSettings.Default.UiLanguage = "zh-Hans";
				try
				{
					var control = new GeneralUserControl();
					control.Initialize(null);
					Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);

					var urlBox = control.FindControl<TextBox>("UpdateUrlTextBox");
					var disableBox = control.FindControl<CheckBox>("DisableUpdateCheckBox");
					var validation = control.FindControl<TextBlock>("UpdateUrlValidationTextBlock");
					Assert.NotNull(urlBox);
					Assert.NotNull(disableBox);
					Assert.NotNull(validation);

					// i18n：中文界面文案
					Assert.Equal("禁用更新", disableBox.Content as string);

					// 默认地址显示、未禁用时地址框可用
					Assert.Equal(ForkPlusSettings.DefaultUpdateCheckUrl, urlBox.Text);
					Assert.True(urlBox.IsEnabled);
					Assert.False(validation.IsVisible);

					// 宿主一个窗口承载截图
					var window = new Window { Width = 560, Height = 760, Content = control };
					window.Show();
					Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
					ScreenshotHelper.Snap(window, "01-general-update-settings", ModuleDir);

					// 勾选"禁用更新"：地址框置灰
					disableBox.IsChecked = true;
					Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
					Assert.False(urlBox.IsEnabled);
					ScreenshotHelper.Snap(window, "02-general-update-disabled", ModuleDir);

					window.Close();
				}
				finally
				{
					ForkPlusSettings.Default.UiLanguage = originalLanguage;
					ForkPlusSettings.Default.UpdateCheckUrl = originalUrl;
					ForkPlusSettings.Default.DisableUpdateCheck = originalDisabled;
				}
			});
		}
	}
}
