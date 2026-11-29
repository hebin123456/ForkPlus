// v5.6.5：音视频解码卡死导致 ForkPlus 假死的宿主侧防护回归。
// 三道防线：
//   ① DiffViewContentFingerprint 对 >8MB 大流改「长度 + 头/中/尾采样」哈希，避免 UI 线程
//      对大视频/音频做全量 SHA-256（历史 bug：全量哈希 100MB 两侧字节，文件越大越卡）；
//   ② PluginDiffViewControl.IsOversizedMedia：音视频插件单侧 >300MB 直接门禁，不进入解码；
//   ③ SetContent 异常隔离：插件解码抛异常不得冒泡到 UI 线程（由生产路径 try/catch 保证，
//      本文件用会抛异常的假视图经 UpdateDiff 验证不抛出）。
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Plugins.Abstractions;
using ForkPlus.UI.Plugins;
using ForkPlus.UI.UserControls.BinaryDiff;
using Xunit;

namespace ForkPlus.Tests
{
	// 与所有 headless UI 用例同集合串行：本类大流哈希测试会分配多 MB 字节并做 SHA-256，
	// 脱离集合并行时曾疑似拖慢 CustomWindow 截图用例的轮询、触发窗口看门狗竞态。
	[Collection("HeadlessAvalonia")]
	public class MediaDecodeGuardTests
	{
		private static byte[] Bytes(int count, int seed)
		{
			byte[] data = new byte[count];
			for (int i = 0; i < count; i++)
			{
				data[i] = (byte)((i * seed + seed * 7 + 13) % 251);
			}
			return data;
		}

		private static DiffViewContext Context(string path, byte[] srcBytes, byte[] dstBytes)
		{
			DiffSideContent src = srcBytes == null ? null
				: new DiffSideContent(path, true, srcBytes.Length, () => new MemoryStream(srcBytes));
			DiffSideContent dst = dstBytes == null ? null
				: new DiffSideContent(path, true, dstBytes.Length, () => new MemoryStream(dstBytes));
			return new DiffViewContext(path, true, src, dst, DiffSideRole.Old, DiffSideRole.New,
				new SolidColorBrush(Colors.Red), new SolidColorBrush(Colors.Green));
		}

		// ---------- ① 大流采样哈希 ----------

		[Fact]
		public void LargeStream_SampledHash_EqualForEquivalentContent()
		{
			// 9MB > 8MB 阈值：走采样分支。相同内容应判等价（刷新不误重建）。
			byte[] a = Bytes(9 * 1024 * 1024, 3);
			Assert.Equal(
				DiffViewContentFingerprint.Create("forkplus.video", Context("v.mp4", a, null)),
				DiffViewContentFingerprint.Create("forkplus.video", Context("v.mp4", a, null)));
		}

		[Fact]
		public void LargeStream_SampledHash_DetectsTailChange()
		{
			byte[] a = Bytes(9 * 1024 * 1024, 3);
			byte[] b = (byte[])a.Clone();
			b[b.Length - 1] ^= 0xFF; // 尾部采样窗口内的改动必须被检出，避免漏刷新
			Assert.NotEqual(
				DiffViewContentFingerprint.Create("forkplus.video", Context("v.mp4", a, null)),
				DiffViewContentFingerprint.Create("forkplus.video", Context("v.mp4", b, null)));
		}

		[Fact]
		public void LargeStream_SampledHash_DetectsLengthChange()
		{
			byte[] a = Bytes(9 * 1024 * 1024, 3);
			byte[] b = Bytes(9 * 1024 * 1024 + 1, 3);
			Assert.NotEqual(
				DiffViewContentFingerprint.Create("forkplus.video", Context("v.mp4", a, null)),
				DiffViewContentFingerprint.Create("forkplus.video", Context("v.mp4", b, null)));
		}

		// ---------- ② 超大媒体门禁 ----------

		[Fact]
		public void OversizedMedia_OnlyForAudioVideoPlugins()
		{
			long over = 301L * 1024L * 1024L;
			DiffViewContext video = new DiffViewContext("big.mp4", true,
				new DiffSideContent("big.mp4", true, over, null), null,
				DiffSideRole.Old, DiffSideRole.New, null, null);

			Assert.True(PluginDiffViewControl.IsOversizedMedia("forkplus.video", video));
			Assert.True(PluginDiffViewControl.IsOversizedMedia("FORKPLUS.VIDEO", video)); // 大小写不敏感
			Assert.True(PluginDiffViewControl.IsOversizedMedia("forkplus.audio", video));
			Assert.False(PluginDiffViewControl.IsOversizedMedia("forkplus.hex", video)); // Hex 不受门禁
			Assert.False(PluginDiffViewControl.IsOversizedMedia("forkplus.image", video));
		}

		[Fact]
		public void OversizedMedia_UnderThreshold_OrNoSize_NotGated()
		{
			long under = 299L * 1024L * 1024L;
			DiffViewContext small = new DiffViewContext("v.mp4", true,
				new DiffSideContent("v.mp4", true, under, null), null,
				DiffSideRole.Old, DiffSideRole.New, null, null);
			Assert.False(PluginDiffViewControl.IsOversizedMedia("forkplus.video", small));

			DiffViewContext unknown = new DiffViewContext("v.mp4", true,
				new DiffSideContent("v.mp4", true, null, null), null,
				DiffSideRole.Old, DiffSideRole.New, null, null);
			Assert.False(PluginDiffViewControl.IsOversizedMedia("forkplus.video", unknown));
		}
	}

	/// <summary>③ SetContent 异常隔离：假插件解码抛异常，UpdateDiff 不得把异常冒泡到 UI 线程。</summary>
	[Collection("HeadlessAvalonia")]
	public class MediaDecodeIsolationTests
	{
		private const string PluginId = "test.zmedia.throwing";
		private const string Extension = ".zmedia";

		private sealed class ThrowingView : IDiffView
		{
			public Control View => new TextBlock { Text = "dummy" };
			public IReadOnlyList<DiffViewMode> Modes => Array.Empty<DiffViewMode>();
			public event EventHandler<bool> HighlightPixelsAvailableChanged { add { } remove { } }
			public void SetContent(DiffViewContext context, IDiffViewHost host) => throw new InvalidOperationException("simulated decode crash");
			public void SetMode(string modeId) { }
			public void Activate() { }
			public void Deactivate() { }
			public void ApplyLocalization() { }
			public void Release() { }
		}

		private sealed class ThrowingPlugin : IDiffViewPlugin
		{
			public string Id => PluginId;
			public string DisplayNameKey => PluginId;
			public int Priority => 20000;
			public IReadOnlyList<string> FileExtensions => new[] { Extension };
			public bool CanHandle(DiffViewRequest request) => true;
			public IDiffView CreateView() => new ThrowingView();
		}

		[Fact]
		public void UpdateDiff_PluginThrows_DoesNotBubble()
		{
			HeadlessAppBootstrap.EnsureStarted();
			DiffViewPluginRegistry.Register(new ThrowingPlugin());
			try
			{
				Exception captured = Dispatcher.UIThread.InvokeAsync(delegate
				{
					try
					{
						var control = new PluginDiffViewControl();
						byte[] bytes = MediaDecodeGuardTests_Bytes(1024);
						var content = new ChangedFile("clip" + Extension, StatusType.Modified);
						var diffContent = new BinaryDiffContent(content, new MemoryStream(bytes), new MemoryStream(bytes));
						control.UpdateDiff(null, diffContent);
						return null;
					}
					catch (Exception ex)
					{
						return ex;
					}
				}).GetAwaiter().GetResult();

				Assert.Null(captured); // 插件异常必须被 UpdateDiff 内部吞掉，不得冒出
			}
			finally
			{
				DiffViewPluginRegistry.Unregister(PluginId);
			}
		}

		private static byte[] MediaDecodeGuardTests_Bytes(int count)
		{
			byte[] data = new byte[count];
			for (int i = 0; i < count; i++) data[i] = (byte)(i % 251);
			return data;
		}
	}
}
