using System;
using Xunit;
using ForkPlus.Settings;

namespace ForkPlus.Tests
{
	/// <summary>
	/// v5.7.1：自定义"最新版本获取地址"与禁用更新的单元测试。
	/// 覆盖 URL 合法性校验、默认地址回退、禁用开关对自动检查与手动检查的影响。
	/// </summary>
	// Share the collection with GeneralUpdateSettingsScreenshotTests: all read or change DisableUpdateCheck.
	[Collection("HeadlessAvalonia")]
	public class UpdateUrlSettingsTests
	{
		[Theory]
		[InlineData("https://api.github.com/repos/hebin123456/ForkPlus/releases/latest", true)]
		[InlineData("http://example.com/releases/latest", true)]
		[InlineData("http://127.0.0.1:8080/api/latest", true)]
		[InlineData("https://sub.example.co.uk/v2", true)]
		[InlineData("", false)]
		[InlineData("   ", false)]
		[InlineData(null, false)]
		[InlineData("example.com/releases", false)]
		[InlineData("ftp://example.com/releases", false)]
		[InlineData("file:///tmp/latest.json", false)]
		[InlineData("://not-a-url", false)]
		[InlineData("http://", false)]
		[InlineData("https:// ", false)]
		public void IsValidUpdateUrl_ClassifiesCorrectly(string url, bool expected)
		{
			Assert.Equal(expected, ForkPlus.UpdateChecker.IsValidUpdateUrl(url));
		}

		[Fact]
		public void DefaultUpdateCheckUrl_IsGitHubReleasesApi()
		{
			Assert.Equal("https://api.github.com/repos/hebin123456/ForkPlus/releases/latest", ForkPlusSettings.DefaultUpdateCheckUrl);
		}

		[Fact]
		public void CheckLatestRelease_WhenDisabled_ReturnsDisabledError()
		{
			bool saved = ForkPlusSettings.Default.DisableUpdateCheck;
			try
			{
				ForkPlusSettings.Default.DisableUpdateCheck = true;
				var checker = new ForkPlus.UpdateChecker();
				var info = checker.CheckLatestRelease();
				Assert.False(info.HasUpdate);
				Assert.Equal("Update disabled", info.ErrorMessage);
			}
			finally
			{
				ForkPlusSettings.Default.DisableUpdateCheck = saved;
			}
		}

		[Fact]
		public void ShouldAutoCheck_WhenDisabled_ReturnsFalse()
		{
			bool savedDisable = ForkPlusSettings.Default.DisableUpdateCheck;
			bool savedAuto = ForkPlusSettings.Default.CheckForUpdatesAutomatically;
			try
			{
				ForkPlusSettings.Default.DisableUpdateCheck = true;
				ForkPlusSettings.Default.CheckForUpdatesAutomatically = true;
				Assert.False(ForkPlus.UpdateChecker.ShouldAutoCheck());
			}
			finally
			{
				ForkPlusSettings.Default.DisableUpdateCheck = savedDisable;
				ForkPlusSettings.Default.CheckForUpdatesAutomatically = savedAuto;
			}
		}
	}
}
