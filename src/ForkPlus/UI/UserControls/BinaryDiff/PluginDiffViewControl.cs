using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Avalonia.Controls;
using Avalonia.Layout;
using ForkPlus.Git;
using ForkPlus.Plugins.Abstractions;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Plugins;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.UserControls.BinaryDiff
{
	/// <summary>
	/// v5.0.0：对比视图的宿主适配器（取代原主工程 BinaryDiffUserControl 的对外角色）。
	/// 职责：① 把宿主领域模型（BinaryDiffContent / UnknownBinaryDiffContent / LfsDiffContent +
	/// HexDiffContent 预载字节）压平为插件侧 <see cref="DiffViewContext"/>；② 按文件路径经
	/// <see cref="DiffViewPluginRegistry"/> 路由到对比视图插件并挂载其 View；③ 经
	/// <see cref="DiffViewHostAdapter"/> 向插件供给 LFS/保存/错误弹窗等宿主能力；
	/// ④ 转发宿主生命周期（本地化 / 子视图卸载 / 高亮像素开关可用性）。
	/// UI 逻辑全部在插件内（ForkPlus.Plugins），本类不含渲染代码。
	/// </summary>
	public class PluginDiffViewControl : Grid, ILocalizableControl, DiffControlContainer.IFileDiffControlSubControl
	{
		[Null]
		private IDiffView _view;

		[Null]
		private DiffViewHostAdapter _host;

		[Null]
		private string _currentPluginId;

		/// <summary>v5.1.2：当前已下发内容的指纹——用于跳过「同插件 + 同内容」的重复下发
		///（窗口重新激活等刷新路径），避免 Hex/图片/视频视图被全量重建。</summary>
		[Null]
		private DiffViewContentFingerprint _lastFingerprint;

		/// <summary>「高亮差异像素」可用性变化（原 DiffImageSourceChanged；FileControlHeader 联动开关）。</summary>
		public event EventHandler<bool> DiffImageSourceChanged;

		/// <summary>
		/// 与原 BinaryDiffUserControl.UpdateDiff 同签名：宿主（FileDiffControl / CommitFileDiffControl /
		/// FileMergeControl）下发 DiffContent + 可选的 Hex 预载字节。
		/// </summary>
		public void UpdateDiff(RepositoryUserControl repositoryUserControl, DiffContent diffContent, bool showTitle = true, HexDiffContent hexContent = null)
		{
			if (diffContent == null)
			{
				return;
			}
			ChangedFile changedFile = diffContent.ChangedFile;
			DiffViewContext context = BuildContext(changedFile, diffContent, showTitle, hexContent);
			// 路由：优先目标侧（新路径）——重命名场景下用户看到的是新名字的文件类型。
			string routingPath = context.Dst?.Path ?? context.Src?.Path ?? changedFile.Path;
			IDiffViewPlugin plugin = DiffViewPluginRegistry.Resolve(routingPath, context.Src?.Size, context.Dst?.Size);
			if (plugin == null)
			{
				// 无任何插件认领（注册表被清空的异常场景）：回退到无内容占位。
				ReleaseView();
				ShowNoPluginFallback();
				return;
			}
			// v5.6.5：超大媒体门禁——音视频插件在解码前若声明大小超过阈值，插件自身虽会在后台
			// 渲染前拦截，但其 SetContent 里的签名计算仍会在 UI 线程触碰字节流；宿主侧提前拦下，
			// 直接降级为占位提示，避免个别畸形/超大媒体把 UI 线程拖住。
			if (IsOversizedMedia(plugin.Id, context))
			{
				Log.Warn("PluginDiffViewControl: 跳过超大媒体解码 plugin=" + plugin.Id + " path=" + routingPath);
				ReleaseView();
				ShowFallback(PreferencesLocalization.Current("Media file too large to decode."));
				return;
			}
			try
			{
				if (_view == null || _currentPluginId != plugin.Id)
				{
					ReleaseView();
					_host = new DiffViewHostAdapter(repositoryUserControl);
					_view = plugin.CreateView();
					_currentPluginId = plugin.Id;
					_view.HighlightPixelsAvailableChanged += View_HighlightPixelsAvailableChanged;
					global::Avalonia.Controls.Control viewControl = ((IDiffView)_view).View;
					base.Children.Add(viewControl);
				}
				else if (_host != null && repositoryUserControl != null)
				{
					// 同一插件实例被复用（侧栏切换文件）：刷新宿主桥的仓库上下文。
					_host.UpdateRepository(repositoryUserControl);
				}
				// v5.1.2：同插件 + 同内容（典型：窗口重新激活触发的刷新）直接跳过，避免重内容视图
				// （Hex/图片/视频）被全量重建；指纹能证明等价才跳过，否则照常重新下发。
				DiffViewContentFingerprint fingerprint = DiffViewContentFingerprint.Create(plugin.Id, context);
				if (fingerprint.Equals(_lastFingerprint))
				{
					return;
				}
				_lastFingerprint = fingerprint;
				// v5.6.5：耗时监控——插件 SetContent 若长时间占用 UI 线程，记 Warn 便于定位卡死插件。
				Stopwatch sw = Stopwatch.StartNew();
				_view.SetContent(context, _host);
				sw.Stop();
				if (sw.ElapsedMilliseconds >= SlowContentThresholdMs)
				{
					Log.Warn("PluginDiffViewControl: 插件 SetContent 耗时 " + sw.ElapsedMilliseconds + "ms（UI 线程）plugin=" + plugin.Id + " path=" + routingPath);
				}
			}
			catch (Exception ex)
			{
				// v5.6.5：插件解码/签名抛出的任何异常都在此截断，绝不让第三方插件异常冒泡到
				// UI 线程导致整个 ForkPlus 挂掉。释放坏视图并降级为占位提示。
				Log.Error("PluginDiffViewControl: 插件视图下发失败 plugin=" + plugin.Id + " path=" + routingPath, ex);
				ReleaseView();
				ShowFallback(PreferencesLocalization.Current("The plugin could not decode this file for comparison."));
			}
		}

		/// <summary>v5.6.5：单次 SetContent 超过该毫秒数即记 Warn（UI 线程耗时嫌疑阈值）。</summary>
		private const long SlowContentThresholdMs = 2000;

		/// <summary>v5.6.5：媒体插件单侧大小门禁（与插件侧 MediaLimits.MaxSideBytes 一致：300MB）。
		/// 仅对音视频插件生效——Hex 等文本/二进制视图不受影响。</summary>
		private const long MaxMediaSideBytes = 300L * 1024L * 1024L;

		/// <summary>v5.6.5：判断是否为超大媒体（音视频插件 + 任一侧声明大小超阈值）。internal static 供单测。</summary>
		internal static bool IsOversizedMedia(string pluginId, DiffViewContext context)
		{
			if (context == null || string.IsNullOrEmpty(pluginId))
			{
				return false;
			}
			string id = pluginId.ToLowerInvariant();
			if (id != "forkplus.video" && id != "forkplus.audio")
			{
				return false;
			}
			long? src = context.Src?.Size;
			long? dst = context.Dst?.Size;
			return (src.HasValue && src.Value > MaxMediaSideBytes) || (dst.HasValue && dst.Value > MaxMediaSideBytes);
		}

		private void ShowFallback(string message)
		{
			FallbackUserControl fallback = new FallbackUserControl
			{
				FallbackMessage = message
			};
			base.Children.Add(fallback);
		}

		private void View_HighlightPixelsAvailableChanged(object sender, bool available)
		{
			this.DiffImageSourceChanged?.Invoke(this, available);
		}

		/// <summary>把宿主 DiffContent 领域模型压平为插件侧 DiffViewContext。</summary>
		private static DiffViewContext BuildContext(ChangedFile changedFile, DiffContent diffContent, bool showTitle, [Null] HexDiffContent hexContent)
		{
			MemoryStream hexSrc = null;
			MemoryStream hexDst = null;
			DiffSideContent src = null;
			DiffSideContent dst = null;
			string srcPath = changedFile.OldPath ?? changedFile.Path;
			string dstPath = changedFile.Path;
			if (diffContent is BinaryDiffContent binaryDiffContent)
			{
				hexSrc = binaryDiffContent.SrcData;
				hexDst = binaryDiffContent.DstData;
				if (binaryDiffContent.SrcData != null)
				{
					src = CreateSide(srcPath, changedFile.Tracked, binaryDiffContent.SrcData);
				}
				if (binaryDiffContent.DstData != null)
				{
					dst = CreateSide(dstPath, changedFile.Tracked, binaryDiffContent.DstData);
				}
			}
			else if (diffContent is UnknownBinaryDiffContent unknownBinaryDiffContent)
			{
				// v3.7.2（v5.0.5 阈值提到 100MB）：宿主对 ≤100MB 非 LFS 二进制预载的字节（供 Hex 模式增量渲染）
				if (hexContent != null)
				{
					hexSrc = hexContent.SrcData;
					hexDst = hexContent.DstData;
				}
				if (unknownBinaryDiffContent.SrcSize.HasValue)
				{
					src = new DiffSideContent(srcPath, changedFile.Tracked, unknownBinaryDiffContent.SrcSize, loadData: null);
				}
				if (unknownBinaryDiffContent.DstSize.HasValue)
				{
					dst = new DiffSideContent(dstPath, changedFile.Tracked, unknownBinaryDiffContent.DstSize, loadData: null);
				}
			}
			else if (diffContent is LfsDiffContent lfsDiffContent)
			{
				if (lfsDiffContent.Src != null)
				{
					src = CreateLfsSide(srcPath, changedFile.Tracked, lfsDiffContent.Src, lfsDiffContent.BinaryFileType == BinaryFileType.LfsImage);
				}
				if (lfsDiffContent.Dst != null)
				{
					dst = CreateLfsSide(dstPath, changedFile.Tracked, lfsDiffContent.Dst, lfsDiffContent.BinaryFileType == BinaryFileType.LfsImage);
				}
			}
			// 角色与标题颜色：双侧 old/new；仅左侧 removed；仅右侧 created（与原实现一致）。
			DiffSideRole srcRole = (dst != null) ? DiffSideRole.Old : DiffSideRole.Removed;
			DiffSideRole dstRole = (src != null) ? DiffSideRole.New : DiffSideRole.Created;
			return new DiffViewContext(dstPath, showTitle, src, dst, srcRole, dstRole,
				global::ForkPlus.UI.Theme.Diff.RemovedForegroundBrush, global::ForkPlus.UI.Theme.Diff.AddedForegroundBrush, hexSrc, hexDst);
		}

		/// <summary>有字节的一侧：字节可能是 LFS 指针文本（长度 120–1024 之间先探测），否则按图片字节处理。</summary>
		[Null]
		private static DiffSideContent CreateSide(string path, bool isTracked, MemoryStream data)
		{
			if (CanBeLfs(data))
			{
				LfsPointer lfsPointer = LfsPointer.Parse(Encoding.UTF8.GetString(data.ToArray()));
				if (lfsPointer != null)
				{
					return CreateLfsSide(path, isTracked, lfsPointer, isLfsImage: true);
				}
			}
			return new DiffSideContent(path, isTracked, data.Length, () => data);
		}

		[Null]
		private static DiffSideContent CreateLfsSide(string path, bool isTracked, LfsPointer pointer, bool isLfsImage)
		{
			return new DiffSideContent(path, isTracked, pointer.Size, loadData: null, new LfsRef(pointer.Sha256String, pointer.Size), isLfsImage);
		}

		/// <summary>原 CanBeLfs：LFS 指针文件长度恒在 120–1024 字节之间。</summary>
		private static bool CanBeLfs(MemoryStream memoryStream)
		{
			if (memoryStream.Length <= 120 || memoryStream.Length >= 1024)
			{
				return false;
			}
			return true;
		}

		private void ShowNoPluginFallback()
		{
			ShowFallback(PreferencesLocalization.Current("File has no changes"));
		}

		public void ApplyLocalization()
		{
			_view?.ApplyLocalization();
		}

		/// <summary>宿主（DiffControlContainer）切换子视图时清理：释放插件视图并取消其后台任务。</summary>
		public void ControlWillBeRemovedFromFileDiffControl()
		{
			ReleaseView();
		}

		private void ReleaseView()
		{
			if (_view != null)
			{
				_view.HighlightPixelsAvailableChanged -= View_HighlightPixelsAvailableChanged;
				_view.Release();
				_view = null;
			}
			_currentPluginId = null;
			_lastFingerprint = null;
			_host?.Dispose();
			_host = null;
			base.Children.Clear();
		}
	}
}
