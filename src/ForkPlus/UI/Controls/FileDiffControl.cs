using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Diff;
using ForkPlus.Git.Diff.Parsing;
using ForkPlus.Git.Diff.Presentation;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls.Editor;
using ForkPlus.UI.Controls.Editor.Diff;
using ForkPlus.UI.Controls.Editor.Diff.LineBlame;
using ForkPlus.Plugins.BuiltIn.HexDiff;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.BinaryDiff;
using ForkPlus.UI.Plugins;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Helpers;
using ForkPlus.Services;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.Controls
{
	public class FileDiffControl : DiffControlContainer
	{
		protected struct ParsedLfsDiff
		{
			[Null]
			public LfsPointer SrcPointer;

			[Null]
			public LfsPointer DstPointer;

			public ParsedLfsDiff(LfsPointer srcPointer, LfsPointer dstPointer)
			{
				SrcPointer = srcPointer;
				DstPointer = dstPointer;
			}
		}

		public EventHandler ShowLargeUntrackedChanges;

		public static readonly FileDiffControlCommands Commands = new FileDiffControlCommands();

		protected static readonly PatchParser Parser = new PatchParser();

		protected readonly CodeEditorScrollPositionCache _positionCache = new CodeEditorScrollPositionCache();

		[Null]
		protected Job _activeRefreshJob;

		public static readonly global::Avalonia.StyledProperty<RepositoryUserControl> RepositoryUserControlProperty =
    global::Avalonia.AvaloniaProperty.Register<FileDiffControl, RepositoryUserControl>("RepositoryUserControl", null);

		public static readonly global::Avalonia.StyledProperty<FileDiffControlTarget> TargetProperty =
    global::Avalonia.AvaloniaProperty.Register<FileDiffControl, FileDiffControlTarget>("Target");

		public static readonly global::Avalonia.StyledProperty<bool> SubControlModeProperty =
    global::Avalonia.AvaloniaProperty.Register<FileDiffControl, bool>("SubControlMode", false);

		public static readonly global::Avalonia.StyledProperty<GitCommandResult<DiffContent>> ContentProperty =
    global::Avalonia.AvaloniaProperty.Register<FileDiffControl, GitCommandResult<DiffContent>>("Content", null);

		private static readonly Regex SubmoduleChangesMergeRegEx = new Regex("(\\b[0-9a-f]{40}),(\\b[0-9a-f]{40})", RegexOptions.Multiline | RegexOptions.Compiled);

		protected int MaxDiffSize
		{
			get
			{
				if (!SubControlMode)
				{
					return 1048576;
				}
				return 102400;
			}
		}

		public RepositoryUserControl RepositoryUserControl
		{
			get
			{
				return (RepositoryUserControl)GetValue(RepositoryUserControlProperty);
			}
			set
			{
				SetValue(RepositoryUserControlProperty, value);
			}
		}

		public FileDiffControlTarget Target
		{
			get
			{
				return (FileDiffControlTarget)GetValue(TargetProperty);
			}
			set
			{
				SetValue(TargetProperty, value);
			}
		}

		public bool SubControlMode
		{
			get
			{
				return (bool)GetValue(SubControlModeProperty);
			}
			set
			{
				SetValue(SubControlModeProperty, value);
			}
		}

		public GitCommandResult<DiffContent> Content
		{
			get
			{
				return (GitCommandResult<DiffContent>)GetValue(ContentProperty);
			}
			set
			{
				SetValue(ContentProperty, value);
			}
		}

		/// <summary>
		/// 当前 diff 两侧对应的 git 版本信息，由使用方在设置 Content 前赋值。
		/// null = 按工作区 diff 处理（未暂存/已暂存/未跟踪，旧一侧为 HEAD）。
		/// </summary>
		[Null]
		public LineBlameInfo LineBlame { get; set; }

		/// <summary>根据当前变更文件构造行号 blame 上下文。</summary>
		protected LineBlameContext CreateLineBlameContext(ChangedFile changedFile, GitModule gitModule)
		{
			LineBlameInfo info = LineBlame ?? LineBlameInfo.WorkingTree(changedFile.Staged, !changedFile.Tracked || changedFile.New, null);
			if (info.Mode == LineBlameMode.Disabled)
			{
				return null;
			}
			return new LineBlameContext(gitModule, RepositoryUserControl, changedFile.Path, changedFile.OldPath, info);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Key == Key.V && KeyboardHelper.IsCtrlDown && !(Keyboard.FocusedElement is TextBox))
			{
				RepositoryUserControl repositoryUserControl = RepositoryUserControl;
				if (repositoryUserControl != null)
				{
					string text = ServiceLocator.Clipboard.GetText();
					if (text != null && (text.StartsWith("diff ") || text.StartsWith("From ")))
					{
						e.Handled = true;
						byte[] bytes = Encoding.UTF8.GetBytes(text);
						new ShowApplyPatchWindowCommand().Execute(repositoryUserControl, bytes);
						return;
					}
				}
			}
			base.OnKeyDown(e);
		}

		protected override void OnPropertyChanged(global::Avalonia.AvaloniaPropertyChangedEventArgs e)
		{
			base.OnPropertyChanged(e);
			if (e.Property == ContentProperty)
			{
				Content = e.NewValue as GitCommandResult<DiffContent>;
				UpdateView();
			}
			else if (e.Property == TargetProperty)
			{
				base.Header.Target = (FileDiffControlTarget)e.NewValue;
			}
		}

		protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
		{
			base.OnAttachedToVisualTree(e);
			// v5.6.0：用户切换「结构化视图 / 文本视图」后重建当前 diff 视图。
			base.Header.PreferTextDiffChanged -= Header_PreferTextDiffChanged;
			base.Header.PreferTextDiffChanged += Header_PreferTextDiffChanged;
		}

		protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
		{
			base.Header.PreferTextDiffChanged -= Header_PreferTextDiffChanged;
			base.OnDetachedFromVisualTree(e);
		}

		private void Header_PreferTextDiffChanged(object sender, EventArgs e)
		{
			UpdateView();
		}

		/// <summary>
		/// v5.6.0：若该文本文件被对比视图插件认领，则在 header 显示「文本视图 / 结构化视图」切换按钮。
		/// 供文本视图分支与插件视图分支共同调用。
		/// </summary>
		protected void ShowClaimedViewToggle(FileControlHeaderUserControl header, ChangedFile changedFile)
		{
			bool claimed = changedFile != null && DiffViewPluginRegistry.ResolveClaimed(changedFile.Path) != null;
			if (header != null)
			{
				header.ShowClaimedViewToggle = claimed;
			}
		}

		protected virtual void UpdateView(bool loadLargeDiff = false)
		{
			RepositoryUserControl repositoryUserControl = RepositoryUserControl;
			_activeRefreshJob?.Monitor.Cancel();
			_activeRefreshJob = null;
			if (Content == null)
			{
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
				});
				return;
			}
			if (!Content.Succeeded)
			{
				ShowErrorView(Content.Error);
				return;
			}
			ChangedFile changedFile = Content.Result.ChangedFile;
			DiffContent result = Content.Result;
			ParsedDiffContent parsedDiffContent = result as ParsedDiffContent;
			if (parsedDiffContent != null)
			{
				Diff diff2 = parsedDiffContent.Diff;
			if (diff2 == null)
			{
				// v3.8.1：开启"显示完整工作目录"时，未变更文件无 diff，改为显示从 HEAD 读取的完整文件内容（只读）
				if (changedFile.ChangeType == ChangeType.Unchanged)
				{
					LoadUnchangedFileContent(repositoryUserControl, changedFile);
					return;
				}
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
					c.FallbackMessage = PreferencesLocalization.Current("File has no changes");
				});
			}
				else if (diff2.Type == Diff.FileType.Text)
				{
					SubmoduleChangedFile submoduleChangedFile2 = changedFile as SubmoduleChangedFile;
					if (submoduleChangedFile2 != null)
					{
						_activeRefreshJob = repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Loading submodule content for '{0}'", changedFile.Path), delegate(JobMonitor monitor)
						{
							GitCommandResult<SubmoduleDiffContent> submoduleDiffContentResult2 = LoadSubmoduleDiffContent(diff2, parsedDiffContent.GitModule, submoduleChangedFile2, monitor);
							base.Dispatcher.Post(delegate
							{
								if (!monitor.IsCanceled)
								{
									_activeRefreshJob = null;
									if (!submoduleDiffContentResult2.Succeeded)
									{
										ShowErrorView(submoduleDiffContentResult2.Error);
									}
									else
									{
										ShowSubView(() => new SubmoduleDiffUserControl(), delegate(SubmoduleDiffUserControl c, FileControlHeaderUserControl h)
										{
											if (SubControlMode)
											{
												c.RevisionListViewPreviewMouseWheel += SubmoduleDiffUserControl_RevisionListView_PreviewMouseWheel;
											}
											c.Update(repositoryUserControl, submoduleDiffContentResult2.Result);
											ShowHeaderIfAllowed(h, changedFile);
										});
									}
								}
							});
						}, JobFlags.Hidden);
						return;
					}
					if (IsLfsContent(diff2))
					{
						ParsedLfsDiff? parsedLfsDiff2 = AsLFSContent(diff2);
						if (parsedLfsDiff2.HasValue)
						{
							ParsedLfsDiff parsedLfsDiff = parsedLfsDiff2.GetValueOrDefault();
							ShowSubView(() => new PluginDiffViewControl(), delegate(PluginDiffViewControl c, FileControlHeaderUserControl h)
							{
								c.DiffImageSourceChanged += delegate(object s, bool diffImageExists)
								{
									h.HighlightPixelsToggleButtonEnabled = diffImageExists;
								};
								BinaryFileType binaryFileType = ((!PathHelper.IsImagePath(changedFile.Path)) ? BinaryFileType.LfsBinaryFile : BinaryFileType.LfsImage);
								LfsDiffContent diffContent = new LfsDiffContent(repositoryUserControl.GitModule, parsedDiffContent.ChangedFile, binaryFileType, parsedLfsDiff.SrcPointer, parsedLfsDiff.DstPointer);
								c.UpdateDiff(repositoryUserControl, diffContent);
								FileControlHeaderMode mode = (PathHelper.IsImagePath(changedFile.Path) ? FileControlHeaderMode.Image : FileControlHeaderMode.None);
								ShowHeaderIfAllowed(h, changedFile, mode);
							});
							return;
						}
					}
					// v5.0.5：插件显式认领（用户绑定 / 精确扩展名，如 .json / .dbc / .cer）时，
					// 文本差异同样转交插件对比视图；无人认领则继续走内置文本编辑器。
					if (TryShowClaimedPluginDiffView(repositoryUserControl, diff2, parsedDiffContent.GitModule, changedFile))
					{
						return;
					}
					if (!loadLargeDiff && IsLargeOrMinified(diff2))
					{
						ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
						{
							c.ResetEvents();
							c.FallbackMessage = PreferencesLocalization.Current("Changes are too large to display");
							c.Button1Title = PreferencesLocalization.Current("Load Diff");
							c.Button1Click += delegate
							{
								UpdateView(loadLargeDiff: true);
							};
							h.Collapse();
						});
						return;
					}
					ShowSubView(delegate
					{
						TextDiffControl textDiffControl3 = new TextDiffControl(Target);
						if (SubControlMode)
						{
							textDiffControl3.VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
							textDiffControl3.AddHandler(global::Avalonia.Input.InputElement.PointerWheelChangedEvent,DiffCodeEditor_PreviewMouseWheel,global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
						}
						textDiffControl3.PositionCache = _positionCache;
						return textDiffControl3;
					}, delegate(TextDiffControl c, FileControlHeaderUserControl h)
					{
						c.EditorContextMenuOpening += delegate(object s, global::Avalonia.Input.ContextRequestedEventArgs e)
						{
							DiffCodeEditor diffCodeEditor = e.Source as DiffCodeEditor ?? s as DiffCodeEditor;
							if (diffCodeEditor == null)
							{
								e.Handled = true;
								return;
							}
							ContextMenu contextMenu = diffCodeEditor.ContextMenu;
							contextMenu.Items.Clear();
							Commands.OpenFileInExternalEditor.AddMenuItems(repositoryUserControl, diffCodeEditor, contextMenu, changedFile.Path);
							contextMenu.AddSeparatorIfNeeded();
							Commands.HunkHistory.AddMenuItems(repositoryUserControl, diffCodeEditor, changedFile.Path, contextMenu);
							contextMenu.Items.Add(new Separator());
						Commands.Copy.AddMenuItems(diffCodeEditor, contextMenu);
						Commands.CopyAsPatch.AddMenuItems(diffCodeEditor, contextMenu);
						contextMenu.Items.Add(new Separator());
						Commands.HunkAttribution.AddMenuItems(diffCodeEditor, contextMenu, changedFile.Path);
					};
						c.SetLineBlameContext(CreateLineBlameContext(changedFile, parsedDiffContent.GitModule));
						c.SetDiff(diff2, parsedDiffContent.TabWidth, parsedDiffContent.EntireFile, DiffLocation.Revision);
						ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Text);
					});
				}
				else if (diff2.Type == Diff.FileType.Binary)
				{
					if (PathHelper.IsImagePath(changedFile.Path))
					{
						_activeRefreshJob = repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Loading image content for '{0}'", changedFile.Path), delegate(JobMonitor monitor)
						{
							GitCommandResult<BinaryDiffContent> binaryDiffContentResult = LoadBinaryDiffContent(diff2, repositoryUserControl.GitModule, changedFile, monitor);
							base.Dispatcher.Post(delegate
							{
								if (!monitor.IsCanceled)
								{
									_activeRefreshJob = null;
									if (!binaryDiffContentResult.Succeeded)
									{
										ShowErrorView(binaryDiffContentResult.Error);
									}
									else
									{
										BinaryDiffContent binaryDiffContent = binaryDiffContentResult.Result;
										ShowSubView(() => new PluginDiffViewControl(), delegate(PluginDiffViewControl c, FileControlHeaderUserControl h)
										{
											c.DiffImageSourceChanged += delegate(object s, bool diffImageExists)
											{
												h.HighlightPixelsToggleButtonEnabled = diffImageExists;
											};
											c.UpdateDiff(repositoryUserControl, binaryDiffContent);
											ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Image);
										});
									}
								}
							});
						}, JobFlags.Hidden);
						return;
					}
					_activeRefreshJob = repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Loading binary info for '{0}'", changedFile.Path), delegate(JobMonitor monitor)
				{
					GitCommandResult<UnknownBinaryDiffContent> unknownBinaryDiffContentResult = LoadUnknownBinaryDiffContent(diff2, parsedDiffContent.GitModule, changedFile, new JobMonitor());
					// v3.1.0：当两侧大小均不超过阈值时，额外加载字节用于 Hex Diff 视图
					GitCommandResult<HexDiffContent> hexDiffContentResult = null;
					if (unknownBinaryDiffContentResult.Succeeded && CanLoadHexDiff(unknownBinaryDiffContentResult.Result))
					{
						hexDiffContentResult = LoadHexDiffContent(diff2, parsedDiffContent.GitModule, changedFile, monitor);
					}
					base.Dispatcher.Post(delegate
					{
					if (!monitor.IsCanceled)
					{
						_activeRefreshJob = null;
						if (!unknownBinaryDiffContentResult.Succeeded)
						{
							ShowErrorView(unknownBinaryDiffContentResult.Error);
						}
						else
						{
							UnknownBinaryDiffContent unknownBinaryDiffContent2 = unknownBinaryDiffContentResult.Result;
							// v3.7.2（"OTF 变更没有 hex 对比 + 缺 not LFS 徽章"）：二进制默认
							// 卡片视图（旧/新 + LFS 徽章），后台预载的两侧字节传给
							// PluginDiffViewControl 供底部 Hex 切换（Side-by-Side + Hex 两个按钮，
							// 图片场景另有 Swipe/Onion Skin）；>100MB 无字节时其 Hex 按钮自动隐藏。
							// 对齐 3.13.2：徽章与 hex 对比入口并存。
							HexDiffContent hexDiffContent2 = ((hexDiffContentResult != null && hexDiffContentResult.Succeeded) ? hexDiffContentResult.Result : null);
							ShowSubView(() => new PluginDiffViewControl(), delegate(PluginDiffViewControl c, FileControlHeaderUserControl h)
							{
								c.UpdateDiff(repositoryUserControl, unknownBinaryDiffContent2, true, hexDiffContent2);
								ShowHeaderIfAllowed(h, changedFile);
							});
						}
					}
					});
				}, JobFlags.Hidden);
				}
				else
				{
					if (diff2.Type != Diff.FileType.Submodule)
					{
						return;
					}
					SubmoduleChangedFile submoduleChangedFile = changedFile as SubmoduleChangedFile;
					if (submoduleChangedFile != null)
					{
						_activeRefreshJob = repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Loading submodule content for '{0}'", changedFile.Path), delegate(JobMonitor monitor)
						{
							GitCommandResult<SubmoduleDiffContent> submoduleDiffContentResult = LoadSubmoduleDiffContent(diff2, parsedDiffContent.GitModule, submoduleChangedFile, monitor);
							base.Dispatcher.Post(delegate
							{
								if (!monitor.IsCanceled)
								{
									_activeRefreshJob = null;
									if (!submoduleDiffContentResult.Succeeded)
									{
										ShowErrorView(submoduleDiffContentResult.Error);
									}
									else
									{
										ShowSubView(() => new SubmoduleDiffUserControl(), delegate(SubmoduleDiffUserControl c, FileControlHeaderUserControl h)
										{
											if (SubControlMode)
											{
												c.RevisionListViewPreviewMouseWheel += SubmoduleDiffUserControl_RevisionListView_PreviewMouseWheel;
											}
											c.Update(repositoryUserControl, submoduleDiffContentResult.Result);
											ShowHeaderIfAllowed(h, changedFile);
										});
									}
								}
							});
						}, JobFlags.Hidden);
						return;
					}
					ShowSubView(delegate
					{
						TextDiffControl textDiffControl2 = new TextDiffControl(Target);
						if (SubControlMode)
						{
							textDiffControl2.VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
							textDiffControl2.AddHandler(global::Avalonia.Input.InputElement.PointerWheelChangedEvent,DiffCodeEditor_PreviewMouseWheel,global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
						}
						textDiffControl2.PositionCache = _positionCache;
						return textDiffControl2;
					}, delegate(TextDiffControl c, FileControlHeaderUserControl h)
					{
						c.SetLineBlameContext(CreateLineBlameContext(changedFile, parsedDiffContent.GitModule));
						c.SetDiff(diff2, parsedDiffContent.TabWidth, parsedDiffContent.EntireFile, DiffLocation.Revision);
						ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Text);
					});
				}
				return;
			}
			result = Content.Result;
			TextDiffContent textContent = result as TextDiffContent;
			if (textContent != null)
			{
				GitCommandResult<Patch> gitCommandResult = Parser.Parse(textContent.Text);
				if (!gitCommandResult.Succeeded)
				{
					return;
				}
				Diff diff = gitCommandResult.Result.Diffs.FirstItem();
				if (!loadLargeDiff && (textContent.Text.Length > MaxDiffSize || diff.IsMinified))
				{
					ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
					{
						c.ResetEvents();
						c.FallbackMessage = PreferencesLocalization.Current("Changes are too large to display");
						c.Button1Title = PreferencesLocalization.Current("Load Diff");
						c.Button1Click += delegate
						{
							UpdateView(loadLargeDiff: true);
						};
						h.Collapse();
					});
					return;
				}
				ShowSubView(delegate
				{
					TextDiffControl textDiffControl = new TextDiffControl(Target);
					if (SubControlMode)
					{
						textDiffControl.VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden;
						textDiffControl.AddHandler(global::Avalonia.Input.InputElement.PointerWheelChangedEvent,DiffCodeEditor_PreviewMouseWheel,global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
					}
					textDiffControl.PositionCache = _positionCache;
					return textDiffControl;
				}, delegate(TextDiffControl c, FileControlHeaderUserControl h)
				{
					if (RepositoryUserControl?.GitModule != null)
					{
						c.SetLineBlameContext(CreateLineBlameContext(changedFile, RepositoryUserControl.GitModule));
					}
					c.SetDiff(diff, textContent.TabWidth, textContent.EntireFile, DiffLocation.Revision);
					ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Text);
				});
				return;
			}
			result = Content.Result;
			BinaryDiffContent imageDiffContent = result as BinaryDiffContent;
			if (imageDiffContent != null)
			{
				ShowSubView(() => new PluginDiffViewControl(), delegate(PluginDiffViewControl c, FileControlHeaderUserControl h)
				{
					c.DiffImageSourceChanged += delegate(object s, bool diffImageExists)
					{
						h.HighlightPixelsToggleButtonEnabled = diffImageExists;
					};
					c.UpdateDiff(repositoryUserControl, imageDiffContent);
					ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Image);
				});
				return;
			}
			result = Content.Result;
			UnknownBinaryDiffContent unknownBinaryDiffContent = result as UnknownBinaryDiffContent;
			if (unknownBinaryDiffContent != null)
			{
				ShowSubView(() => new PluginDiffViewControl(), delegate(PluginDiffViewControl c, FileControlHeaderUserControl h)
				{
					c.UpdateDiff(repositoryUserControl, unknownBinaryDiffContent);
					ShowHeaderIfAllowed(h, changedFile);
				});
				return;
			}
			result = Content.Result;
			LfsDiffContent lfsDiffContent = result as LfsDiffContent;
			if (lfsDiffContent != null)
			{
				ShowSubView(() => new PluginDiffViewControl(), delegate(PluginDiffViewControl c, FileControlHeaderUserControl h)
				{
					c.DiffImageSourceChanged += delegate(object s, bool diffImageExists)
					{
						h.HighlightPixelsToggleButtonEnabled = diffImageExists;
					};
					c.UpdateDiff(repositoryUserControl, lfsDiffContent);
					PathHelper.IsImagePath(changedFile.Path);
					ShowHeaderIfAllowed(h, changedFile);
				});
				return;
			}
			result = Content.Result;
			SubmoduleDiffContent submoduleContent = result as SubmoduleDiffContent;
			if (submoduleContent != null)
			{
				ShowSubView(() => new SubmoduleDiffUserControl(), delegate(SubmoduleDiffUserControl c, FileControlHeaderUserControl h)
				{
					c.Update(repositoryUserControl, submoduleContent);
					ShowHeaderIfAllowed(h, changedFile);
				});
			}
		}

		protected void ShowErrorView(GitCommandError error)
		{
			ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
			{
				c.FallbackTitle = PreferencesLocalization.Current("Error");
				c.FallbackMessage = error.FriendlyDescription;
				h.Collapse();
			});
		}

		/// <summary>v3.8.1：未变更文件（"显示完整工作目录"开启时）从 HEAD 读取并显示完整文件内容（只读）。</summary>
		private void LoadUnchangedFileContent(RepositoryUserControl repositoryUserControl, ChangedFile changedFile)
		{
			// v3.8.3：repositoryUserControl 来自 DependencyProperty，可能为 null
			if (repositoryUserControl == null)
			{
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
					c.FallbackMessage = PreferencesLocalization.Current("File has no changes");
				});
				return;
			}
			GitModule gitModule = repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
					c.FallbackMessage = PreferencesLocalization.Current("File has no changes");
				});
				return;
			}
			_activeRefreshJob?.Monitor.Cancel();
			_activeRefreshJob = repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Loading file content for '{0}'", changedFile.Path), delegate(JobMonitor monitor)
			{
				// 优先用已加载的 RepositoryData.HeadSha；空仓库/未加载时回退 git rev-parse HEAD
				Sha? headShaNullable = repositoryUserControl.RepositoryData?.References?.HeadSha;
				if (!headShaNullable.HasValue)
				{
					string headShaStr = ReadHeadSha(gitModule);
					if (headShaStr != null)
					{
						headShaNullable = Sha.Parse(headShaStr);
					}
				}
				GitCommandResult<Content> fileContentResult;
				if (!headShaNullable.HasValue)
				{
					fileContentResult = GitCommandResult<Content>.Failure(new GitCommandError.Bug("Cannot resolve HEAD"));
				}
				else
				{
					fileContentResult = new GetFileContentGitCommand().Execute(gitModule, headShaNullable.GetValueOrDefault(), changedFile.Path);
				}
				GitCommandResult<Content> result = fileContentResult;
				base.Dispatcher.Post(delegate
				{
					if (!monitor.IsCanceled)
					{
						_activeRefreshJob = null;
						if (!result.Succeeded)
						{
							ShowErrorView(result.Error);
							return;
						}
						ShowUnchangedFileContentView(result.Result, gitModule, changedFile);
					}
				});
			}, JobFlags.Hidden);
		}

		/// <summary>v3.8.1：渲染未变更文件的完整内容。顺序与 FileContentControl.UpdateView 保持一致：Hex → Binary(含 Image/Lfs) → Text。</summary>
		private void ShowUnchangedFileContentView(Content content, GitModule gitModule, ChangedFile changedFile)
		{
			// v3.8.3：RepositoryUserControl 可能在异步加载期间被清空
			RepositoryUserControl repositoryUserControl = RepositoryUserControl;
			if (repositoryUserControl == null)
			{
				return;
			}
			HexContent hexContent = content as HexContent;
			if (hexContent != null)
			{
				ShowSubView(() => new HexContentControl(), delegate(HexContentControl c, FileControlHeaderUserControl h)
				{
					c.SetContent(hexContent.Path, hexContent.Data);
					ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Hex);
				});
				return;
			}
			BinaryContent binaryContent = content as BinaryContent;
			if (binaryContent != null)
			{
				ShowSubView(() => new BinaryFileContentControl(), delegate(BinaryFileContentControl c, FileControlHeaderUserControl h)
				{
					c.SetContent(gitModule, binaryContent);
					ShowHeaderIfAllowed(h, changedFile);
				});
				return;
			}
			TextContent textContent = content as TextContent;
			if (textContent != null)
			{
				ShowSubView(delegate
				{
					TextContentControl textContentControl = new TextContentControl();
					textContentControl.PositionCache = _positionCache;
					textContentControl.ContextMenu = new ContextMenu();
					global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AddContextMenuClosingHandler(textContentControl,delegate
					{
						textContentControl.ContextMenu.Items.Clear();
					});
					return textContentControl;
				}, delegate(TextContentControl c, FileControlHeaderUserControl h)
				{
					global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AddContextMenuOpeningHandler(c,delegate(object s, global::ForkPlus.UI.WpfCompat.ContextMenuEventArgs e)
					{
						if (e.Source is TextContentControl { ContextMenu: var contextMenu } textContentControl)
						{
							contextMenu.Items.Clear();
							FileContentControl.Commands.OpenFileInExternalEditor.AddMenuItems(repositoryUserControl, textContentControl, contextMenu, textContent.Path);
							contextMenu.AddSeparatorIfNeeded();
							FileContentControl.Commands.Copy.AddMenuItems(textContentControl, contextMenu);
						}
					});
					c.SetContent(textContent);
					ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Text);
				});
			}
		}

		/// <summary>读取当前 HEAD 的 commit sha（40 字符），失败返回 null。</summary>
		private static string ReadHeadSha(GitModule gitModule)
		{
			try
			{
				GitRequestResult r = new GitRequest(gitModule).Command("rev-parse", "--verify", "HEAD^{commit}").Execute(silent: true);
				if (!r.Success)
				{
					return null;
				}
				string s = r.Stdout?.Trim() ?? "";
				return s.Length == 40 ? s : null;
			}
			catch
			{
				return null;
			}
		}

		private static GitCommandResult<BinaryDiffContent> LoadBinaryDiffContent(Diff diff, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
		{
			string srcObject = diff.SrcObject;
			if (srcObject != null)
			{
				Sha? sha = Sha.Parse(srcObject);
				if (sha.HasValue)
				{
					Sha valueOrDefault = sha.GetValueOrDefault();
					string dstObject = diff.DstObject;
					if (dstObject != null)
					{
						sha = Sha.Parse(dstObject);
						if (sha.HasValue)
						{
							Sha valueOrDefault2 = sha.GetValueOrDefault();
							return LoadBinaryDiffContent(valueOrDefault, valueOrDefault2, gitModule, changedFile, monitor);
						}
					}
				}
			}
			return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in binary diff"));
		}

		protected static GitCommandResult<BinaryDiffContent> LoadUnmergedBinaryDiffContent(string diffString, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
		{
			MatchCollection matchCollection = GetFileChangesGitCommand.BinaryFileMergeRegEx.Matches(diffString);
			if (matchCollection.Count == 1)
			{
				string value = matchCollection[0].Groups[1].Value;
				if (value != null)
				{
					Sha? sha = Sha.Parse(value);
					if (sha.HasValue)
					{
						Sha valueOrDefault = sha.GetValueOrDefault();
						string value2 = matchCollection[0].Groups[2].Value;
						if (value2 != null)
						{
							sha = Sha.Parse(value2);
							if (sha.HasValue)
							{
								Sha valueOrDefault2 = sha.GetValueOrDefault();
								return LoadBinaryDiffContent(valueOrDefault2, valueOrDefault, gitModule, changedFile, monitor);
							}
						}
					}
				}
			}
			return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in binary merge diff"));
		}

		private static GitCommandResult<BinaryDiffContent> LoadBinaryDiffContent(Sha srcSha, Sha dstSha, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
		{
			if (monitor.IsCanceled)
			{
				return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			GitCommandResult<MemoryStream> gitCommandResult = new GetBlobGitCommand().Execute(gitModule, new BlobTarget.Blob(srcSha));
			if (monitor.IsCanceled)
			{
				return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<BinaryDiffContent>.Failure(gitCommandResult.Error);
			}
			BlobTarget target = ((!changedFile.Tracked || !changedFile.Staged) ? ((BlobTarget)new BlobTarget.Unstaged(changedFile.Path)) : ((BlobTarget)new BlobTarget.Blob(dstSha)));
			GitCommandResult<MemoryStream> gitCommandResult2 = new GetBlobGitCommand().Execute(gitModule, target);
			if (monitor.IsCanceled)
			{
				return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult2.Succeeded)
			{
				return GitCommandResult<BinaryDiffContent>.Failure(gitCommandResult2.Error);
			}
			return GitCommandResult<BinaryDiffContent>.Success(new BinaryDiffContent(changedFile, gitCommandResult.Result, gitCommandResult2.Result));
		}

		private static GitCommandResult<UnknownBinaryDiffContent> LoadUnknownBinaryDiffContent(Diff diff, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
		{
			string srcObject = diff.SrcObject;
			if (srcObject != null)
			{
				Sha? sha = Sha.Parse(srcObject);
				if (sha.HasValue)
				{
					Sha valueOrDefault = sha.GetValueOrDefault();
					string dstObject = diff.DstObject;
					if (dstObject != null)
					{
						sha = Sha.Parse(dstObject);
						if (sha.HasValue)
						{
							Sha valueOrDefault2 = sha.GetValueOrDefault();
							return LoadUnknownBinaryDiffContent(valueOrDefault, valueOrDefault2, gitModule, changedFile, monitor);
						}
					}
				}
			}
			return GitCommandResult<UnknownBinaryDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in binary diff"));
		}

		protected static GitCommandResult<UnknownBinaryDiffContent> LoadUnmergedUnknownBinaryDiffContent(string diffString, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
		{
			MatchCollection matchCollection = GetFileChangesGitCommand.BinaryFileMergeRegEx.Matches(diffString);
			if (matchCollection.Count == 1)
			{
				string value = matchCollection[0].Groups[1].Value;
				if (value != null)
				{
					Sha? sha = Sha.Parse(value);
					if (sha.HasValue)
					{
						Sha valueOrDefault = sha.GetValueOrDefault();
						string value2 = matchCollection[0].Groups[2].Value;
						if (value2 != null)
						{
							sha = Sha.Parse(value2);
							if (sha.HasValue)
							{
								Sha valueOrDefault2 = sha.GetValueOrDefault();
								return LoadUnknownBinaryDiffContent(valueOrDefault2, valueOrDefault, gitModule, changedFile, monitor);
							}
						}
					}
				}
			}
			return GitCommandResult<UnknownBinaryDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in binary merge diff"));
		}

		private static GitCommandResult<UnknownBinaryDiffContent> LoadUnknownBinaryDiffContent(Sha srcSha, Sha dstSha, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
		{
			if (monitor.IsCanceled)
			{
				return GitCommandResult<UnknownBinaryDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			GitCommandResult<long?> gitCommandResult = new GetBlobSizeGitCommand().Execute(gitModule, new BlobTarget.Blob(srcSha));
			if (monitor.IsCanceled)
			{
				return GitCommandResult<UnknownBinaryDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<UnknownBinaryDiffContent>.Failure(gitCommandResult.Error);
			}
			BlobTarget target = ((!changedFile.Tracked || !changedFile.Staged) ? ((BlobTarget)new BlobTarget.Unstaged(changedFile.Path)) : ((BlobTarget)new BlobTarget.Blob(dstSha)));
			GitCommandResult<long?> gitCommandResult2 = new GetBlobSizeGitCommand().Execute(gitModule, target);
			if (monitor.IsCanceled)
			{
				return GitCommandResult<UnknownBinaryDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			if (!gitCommandResult2.Succeeded)
			{
				return GitCommandResult<UnknownBinaryDiffContent>.Failure(gitCommandResult2.Error);
			}
			return GitCommandResult<UnknownBinaryDiffContent>.Success(new UnknownBinaryDiffContent(changedFile, gitCommandResult.Result, gitCommandResult2.Result));
	}

	/// <summary>v3.1.0：Hex Diff 自动加载阈值。两侧 blob 大小均不超过此值时自动加载字节并启用 Hex Diff 视图。
	/// v3.7.2：10MB→50MB。OTF/字体等常见二进制资产普遍在 10–40MB（实测 13MB OTF 曾被
	/// 误判回退 BinaryDiff 双栏卡片视图且无 Hex 入口）；HexDiffUserControl 为增量渲染（首屏 16KB、
	/// 按需加载更多、MD5 后台计算），不会卡 UI，仅内存常驻两侧字节数组。
	/// v5.0.5：50MB→100MB。该阈值同时是非图片二进制（压缩包/Office/PDF 等）插件视图的
	/// 字节供给开关——50MB 时常见压缩包超限即整侧「内容不可用」，提高到 100MB。</summary>
	private const long MaxHexDiffSize = 100 * 1024 * 1024;

	/// <summary>v3.1.0：判断 UnknownBinaryDiffContent 是否可以升级为 HexDiffContent（两侧大小均不超过阈值且非空）。</summary>
	private static bool CanLoadHexDiff(UnknownBinaryDiffContent content)
	{
		if (content == null) return false;
		long? src = content.SrcSize;
		long? dst = content.DstSize;
		// 纯新增/纯删除文件（一侧为 0 或 null）也允许，另一侧只要不超过阈值即可
		if (src.HasValue && src.Value > MaxHexDiffSize) return false;
		if (dst.HasValue && dst.Value > MaxHexDiffSize) return false;
		return true;
	}

	/// <summary>v3.1.0：加载两侧 blob 字节，构造 HexDiffContent。
	/// 复用 LoadUnknownBinaryDiffContent 里 src/dst BlobTarget 的判定逻辑。</summary>
	private static GitCommandResult<HexDiffContent> LoadHexDiffContent(Diff diff, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
	{
		string srcObject = diff.SrcObject;
		string dstObject = diff.DstObject;
		Sha? srcSha = srcObject != null ? Sha.Parse(srcObject) : (Sha?)null;
		Sha? dstSha = dstObject != null ? Sha.Parse(dstObject) : (Sha?)null;
		if (srcSha == null && dstSha == null)
		{
			return GitCommandResult<HexDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in binary diff for hex view"));
		}

		MemoryStream srcData = null;
		MemoryStream dstData = null;
		try
		{
			// src 侧：通过 BlobTarget.Blob(srcSha) 加载；srcSha 为 null 时（纯新增）跳过
			if (srcSha.HasValue && srcSha.GetValueOrDefault() != Sha.Zero)
			{
				if (monitor.IsCanceled) return GitCommandResult<HexDiffContent>.Failure(new GitCommandError.Cancelled());
				GitCommandResult<MemoryStream> srcResult = new GetBlobGitCommand().Execute(gitModule, new BlobTarget.Blob(srcSha.GetValueOrDefault()));
				if (!srcResult.Succeeded) return GitCommandResult<HexDiffContent>.Failure(srcResult.Error);
				srcData = srcResult.Result;
			}

			// dst 侧：复用 LoadUnknownBinaryDiffContent 的 BlobTarget 选择逻辑
			if (dstSha.HasValue)
			{
				if (monitor.IsCanceled) return GitCommandResult<HexDiffContent>.Failure(new GitCommandError.Cancelled());
				BlobTarget dstTarget = (!changedFile.Tracked || !changedFile.Staged)
					? (BlobTarget)new BlobTarget.Unstaged(changedFile.Path)
					: (BlobTarget)new BlobTarget.Blob(dstSha.GetValueOrDefault());
				GitCommandResult<MemoryStream> dstResult = new GetBlobGitCommand().Execute(gitModule, dstTarget);
				if (!dstResult.Succeeded) return GitCommandResult<HexDiffContent>.Failure(dstResult.Error);
				dstData = dstResult.Result;
			}
			return GitCommandResult<HexDiffContent>.Success(new HexDiffContent(changedFile, srcData, dstData));
		}
		catch (Exception ex)
		{
			srcData?.Dispose();
			dstData?.Dispose();
			return GitCommandResult<HexDiffContent>.Failure(ex);
		}
	}

	/// <summary>
	/// v5.0.5：为「文本差异被插件显式认领」的场景加载两侧内容。复用 <see cref="LoadHexDiffContent"/>
	/// 的 BlobTarget 判定（staged → 目标 blob；否则读工作区文件；纯新增/纯删除的一侧跳过，保持 null），
	/// 产出 <see cref="BinaryDiffContent"/> 交给 <see cref="PluginDiffViewControl"/>——其 BuildContext
	/// 会把字节投影为插件侧 DiffSideContent（非 LFS 文本不会被误判成 LFS 指针，解析失败即走普通字节侧）。
	/// </summary>
	private static GitCommandResult<BinaryDiffContent> LoadClaimedDiffContent(Diff diff, GitModule gitModule, ChangedFile changedFile, JobMonitor monitor)
	{
		string srcObject = diff.SrcObject;
		string dstObject = diff.DstObject;
		Sha? srcSha = srcObject != null ? Sha.Parse(srcObject) : (Sha?)null;
		Sha? dstSha = dstObject != null ? Sha.Parse(dstObject) : (Sha?)null;
		if ((srcSha == null || srcSha.GetValueOrDefault() == Sha.Zero) && (dstSha == null || dstSha.GetValueOrDefault() == Sha.Zero))
		{
			return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in diff for plugin view"));
		}
		MemoryStream srcData = null;
		MemoryStream dstData = null;
		try
		{
			if (srcSha.HasValue && srcSha.GetValueOrDefault() != Sha.Zero)
			{
				if (monitor.IsCanceled) return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.Cancelled());
				GitCommandResult<MemoryStream> srcResult = new GetBlobGitCommand().Execute(gitModule, new BlobTarget.Blob(srcSha.GetValueOrDefault()));
				if (!srcResult.Succeeded) return GitCommandResult<BinaryDiffContent>.Failure(srcResult.Error);
				srcData = srcResult.Result;
			}
			if (dstSha.HasValue && dstSha.GetValueOrDefault() != Sha.Zero)
			{
				if (monitor.IsCanceled) return GitCommandResult<BinaryDiffContent>.Failure(new GitCommandError.Cancelled());
				BlobTarget dstTarget = (!changedFile.Tracked || !changedFile.Staged)
					? (BlobTarget)new BlobTarget.Unstaged(changedFile.Path)
					: (BlobTarget)new BlobTarget.Blob(dstSha.GetValueOrDefault());
				GitCommandResult<MemoryStream> dstResult = new GetBlobGitCommand().Execute(gitModule, dstTarget);
				if (!dstResult.Succeeded) return GitCommandResult<BinaryDiffContent>.Failure(dstResult.Error);
				dstData = dstResult.Result;
			}
			return GitCommandResult<BinaryDiffContent>.Success(new BinaryDiffContent(changedFile, srcData, dstData));
		}
		catch (Exception ex)
		{
			srcData?.Dispose();
			dstData?.Dispose();
			return GitCommandResult<BinaryDiffContent>.Failure(ex);
		}
	}

	/// <summary>
	/// v5.0.5：文本差异的插件接管入口。插件经 <see cref="DiffViewPluginRegistry.ResolveClaimed"/>
	/// 显式认领该文件（用户绑定或精确扩展名声明，如 .json → 结构化对比、.dbc → DBC 对比、
	/// .cer → 证书对比）时，后台加载两侧字节并转由 <see cref="PluginDiffViewControl"/> 渲染，
	/// 返回 true（调用方不再走文本编辑器）。无人认领、宿主上下文缺失或 gitModule 为空时返回
	/// false，调用方继续内置文本视图；字节加载失败则按既有二进制路径同款 ShowErrorView 呈现。
	/// </summary>
	protected bool TryShowClaimedPluginDiffView(RepositoryUserControl repositoryUserControl, Diff diff, GitModule gitModule, ChangedFile changedFile)
	{
		if (repositoryUserControl == null || gitModule == null || changedFile == null)
		{
			return false;
		}
		// v5.6.0：用户偏好内置文本视图（保留「部分暂存 / Stage 选中行」）时，不接管该文件，
		// 让调用方继续走内置 CommitTextDiffControl / TextDiffControl 路径。
		if (ForkPlusSettings.Default.PreferTextDiffForClaimedFiles)
		{
			return false;
		}
		if (DiffViewPluginRegistry.ResolveClaimed(changedFile.Path) == null)
		{
			return false;
		}
		_activeRefreshJob?.Monitor.Cancel();
		_activeRefreshJob = repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Loading content for '{0}'", changedFile.Path), delegate (JobMonitor monitor)
		{
			GitCommandResult<BinaryDiffContent> claimedContentResult = LoadClaimedDiffContent(diff, gitModule, changedFile, monitor);
			base.Dispatcher.Post(delegate
			{
				if (!monitor.IsCanceled)
				{
					_activeRefreshJob = null;
					if (!claimedContentResult.Succeeded)
					{
						ShowErrorView(claimedContentResult.Error);
					}
					else
					{
						BinaryDiffContent claimedContent = claimedContentResult.Result;
						ShowSubView(() => new PluginDiffViewControl(), delegate (PluginDiffViewControl c, FileControlHeaderUserControl h)
						{
							c.UpdateDiff(repositoryUserControl, claimedContent);
							ShowHeaderIfAllowed(h, changedFile);
							// v5.6.0：插件视图下也显示切换按钮，用户可切到文本视图用部分暂存。
							ShowClaimedViewToggle(h, changedFile);
						});
					}
				}
			});
		}, JobFlags.Hidden);
		return true;
	}

	private static GitCommandResult<SubmoduleDiffContent> LoadSubmoduleDiffContent(Diff diff, GitModule gitModule, SubmoduleChangedFile submoduleChangedFile, JobMonitor monitor)
		{
			string[] lines = diff.Lines;
			GitCommandResult<Sha?> gitCommandResult = ParseSubmoduleSha(diff, diff.Chunks.FirstItem()?.SubChunks.FirstItem()?.Deleted);
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(gitCommandResult.Error);
			}
			Sha sha = gitCommandResult.Result ?? Sha.Zero;
			GitCommandResult<Sha?> gitCommandResult2 = ParseSubmoduleSha(diff, diff.Chunks.FirstItem()?.SubChunks.FirstItem()?.Added);
			if (!gitCommandResult2.Succeeded)
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(gitCommandResult.Error);
			}
			Sha sha2 = gitCommandResult2.Result ?? Sha.Zero;
			if (sha == Sha.Zero && sha2 == Sha.Zero)
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(new GitCommandError.ParseError("Cannot find chunk ranges in submodule diff"));
			}
			bool isSubmoduleWorkingDirectoryDirty = false;
			Range? range = diff.Chunks.FirstItem()?.SubChunks.FirstItem()?.Added;
			if (range.HasValue)
			{
				Range valueOrDefault = range.GetValueOrDefault();
				if (!valueOrDefault.IsEmpty)
				{
					isSubmoduleWorkingDirectoryDirty = lines[valueOrDefault.Start].TrimEnd().EndsWith("-dirty");
				}
			}
			if (monitor.IsCanceled)
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			GitCommandResult<GitModule> gitCommandResult3 = new OpenGitRepositoryGitCommand().Execute(gitModule, submoduleChangedFile.Submodule);
			if (gitCommandResult3.Succeeded)
			{
				GitModule result = gitCommandResult3.Result;
				if (result != null)
				{
					GitCommandResult<SubmoduleDiffContent> gitCommandResult4 = new GetSubmoduleDiffContentGitCommand().Execute(result, gitModule, sha, sha2, isSubmoduleWorkingDirectoryDirty, submoduleChangedFile, monitor);
					if (monitor.IsCanceled)
					{
						return GitCommandResult<SubmoduleDiffContent>.Failure(new GitCommandError.Cancelled());
					}
					if (gitCommandResult4.Succeeded)
					{
						SubmoduleDiffContent result2 = gitCommandResult4.Result;
						if (result2 != null)
						{
							return GitCommandResult<SubmoduleDiffContent>.Success(result2);
						}
					}
					Log.Warn("Can't read submodule diff content '" + submoduleChangedFile.Submodule.Path + "'");
					return GitCommandResult<SubmoduleDiffContent>.Failure(gitCommandResult4.Error);
				}
			}
			Log.Warn("Can't open submodule '" + submoduleChangedFile.Submodule.Path + "'");
			return GitCommandResult<SubmoduleDiffContent>.Failure(gitCommandResult3.Error);
		}

		private static GitCommandResult<Sha?> ParseSubmoduleSha(Diff diff, Range? lineRange)
		{
			if (lineRange.HasValue)
			{
				Range valueOrDefault = lineRange.GetValueOrDefault();
				if (valueOrDefault.IsEmpty)
				{
					return GitCommandResult<Sha?>.Success(null);
				}
				string text = "Subproject commit ";
				if (!diff.Lines[valueOrDefault.Start].StartsWith(text))
				{
					return GitCommandResult<Sha?>.Failure(new GitCommandError.ParseError("Cannot find src/dst in submodule diff"));
				}
				string text2 = diff.Lines[valueOrDefault.Start].Substring(text.Length);
				if (text2.Length >= 40)
				{
					Sha? sha = Sha.Parse(text2.Substring(0, 40));
					if (sha.HasValue)
					{
						Sha valueOrDefault2 = sha.GetValueOrDefault();
						return GitCommandResult<Sha?>.Success(valueOrDefault2);
					}
				}
				return GitCommandResult<Sha?>.Failure(new GitCommandError.ParseError("Can not parse src/dst in submodule diff"));
			}
			return GitCommandResult<Sha?>.Success(null);
		}

		protected static GitCommandResult<SubmoduleDiffContent> LoadUnmergedSubmoduleDiffContent(string diffString, GitModule gitModule, SubmoduleChangedFile submoduleChangedFile, JobMonitor monitor)
		{
			if (monitor.IsCanceled)
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(new GitCommandError.Cancelled());
			}
			if (!TryParseMergeSubmoduleChange(diffString, out var src, out var dst))
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(new GitCommandError.ParseError("Can not find src/dst in submodule merge diff"));
			}
			GitCommandResult<GitModule> gitCommandResult = new OpenGitRepositoryGitCommand().Execute(gitModule, submoduleChangedFile.Submodule);
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<SubmoduleDiffContent>.Failure(gitCommandResult.Error);
			}
			return new GetSubmoduleDiffContentGitCommand().Execute(gitCommandResult.Result, gitModule, dst, src, isSubmoduleWorkingDirectoryDirty: false, submoduleChangedFile, new JobMonitor());
		}

		private static bool TryParseMergeSubmoduleChange(string output, out Sha src, out Sha dst)
		{
			MatchCollection matchCollection = SubmoduleChangesMergeRegEx.Matches(output);
			if (matchCollection.Count != 1)
			{
				src = (dst = Sha.Zero);
				return false;
			}
			if (!Sha.TryParse(matchCollection[0].Groups[1].Value, out var result) || !Sha.TryParse(matchCollection[0].Groups[2].Value, out var result2))
			{
				src = (dst = Sha.Zero);
				return false;
			}
			src = result;
			dst = result2;
			return true;
		}

		protected void ShowHeaderIfAllowed(FileControlHeaderUserControl header, ChangedFile changedFile, FileControlHeaderMode mode = FileControlHeaderMode.None)
		{
			if (SubControlMode)
			{
				header.Collapse();
			}
			else
			{
				header.Show(changedFile.Path, changedFile.OldPath, mode);
				// v5.6.0：文本视图下，若该文件被对比视图插件认领，显示「文本视图 / 结构化视图」切换按钮，
				// 让用户能在需要部分暂存时切到文本视图、需要结构化对比时切回插件视图。
				if (mode == FileControlHeaderMode.Text)
				{
					ShowClaimedViewToggle(header, changedFile);
				}
			}
		}

		protected void DiffCodeEditor_PreviewMouseWheel(object sender, global::Avalonia.Input.PointerWheelEventArgs e)
		{
			if (sender is TextDiffControl && !e.Handled)
			{
				e.Handled = true;
				// Migration note：WPF new MouseWheelEventArgs(...) 转发 → Avalonia 12 构造器参数复杂，复用原事件参数转发到父级。
				global::Avalonia.Controls.Control parent = ((global::Avalonia.Controls.Control)sender).Parent as global::Avalonia.Controls.Control;
				if (parent != null)
				{
					e.Handled = false;
					parent.RaiseEvent(e);
					e.Handled = true;
				}
			}
		}

		protected void SubmoduleDiffUserControl_RevisionListView_PreviewMouseWheel(object sender, global::Avalonia.Input.PointerWheelEventArgs e)
		{
			if (sender is NoUIAutomationListView && !e.Handled)
			{
				e.Handled = true;
				// Migration note：WPF new MouseWheelEventArgs(...) 转发 → Avalonia 12 构造器参数复杂，复用原事件参数转发到父级。
				global::Avalonia.Controls.Control parent = ((global::Avalonia.Controls.Control)sender).Parent as global::Avalonia.Controls.Control;
				if (parent != null)
				{
					e.Handled = false;
					parent.RaiseEvent(e);
					e.Handled = true;
				}
			}
		}

		protected bool IsLargeOrMinified(Diff diff)
		{
			if (diff.IsMinified)
			{
				return true;
			}
			int num = 0;
			string[] lines = diff.Lines;
			foreach (string text in lines)
			{
				num += text.Length;
			}
			return num > MaxDiffSize;
		}

		protected static bool IsLfsContent(Diff diff)
		{
			if (diff.Lines.Length == 0 || diff.Lines.Length > 6)
			{
				return false;
			}
			if (!diff.Lines[0].StartsWith("version https://git-lfs.github.com/spec/v1"))
			{
				return false;
			}
			return true;
		}

		[Null]
		protected static ParsedLfsDiff? AsLFSContent(Diff diff)
		{
			SubChunk subChunk = diff.Chunks.FirstItem()?.SubChunks.FirstItem();
			if (subChunk == null)
			{
				Log.Warn("Cannot parse LFS diff. Diff has no subchunks");
				return null;
			}
			LfsPointer srcPointer = null;
			LfsPointer dstPointer = null;
			if (subChunk.PreContext.Length != 0 && subChunk.Deleted.Length == 2 && subChunk.Added.Length == 2)
			{
				srcPointer = LfsPointer.Parse(diff.Lines[subChunk.Deleted.Start], diff.Lines[subChunk.Deleted.Start + 1]);
				dstPointer = LfsPointer.Parse(diff.Lines[subChunk.Added.Start], diff.Lines[subChunk.Added.Start + 1]);
			}
			else if (subChunk.PreContext.Length != 0 && subChunk.Deleted.Length == 1 && subChunk.Added.Length == 1 && subChunk.PostContext.Length == 1)
			{
				srcPointer = LfsPointer.Parse(diff.Lines[subChunk.Deleted.Start], diff.Lines[subChunk.PostContext.Start]);
				dstPointer = LfsPointer.Parse(diff.Lines[subChunk.Added.Start], diff.Lines[subChunk.PostContext.Start]);
			}
			else if (subChunk.Added.Length == 3)
			{
				dstPointer = LfsPointer.Parse(diff.Lines[subChunk.Added.Start + 1], diff.Lines[subChunk.Added.Start + 2]);
			}
			else
			{
				if (subChunk.Deleted.Length != 3)
				{
					Log.Error($"Cannot parse LFS diff. {subChunk.PreContext.Length} -{subChunk.Deleted.Length} +{subChunk.Added.Length}");
					return null;
				}
				srcPointer = LfsPointer.Parse(diff.Lines[subChunk.Deleted.Start + 1], diff.Lines[subChunk.Deleted.Start + 2]);
			}
			return new ParsedLfsDiff(srcPointer, dstPointer);
		}
	}
}
