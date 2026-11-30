using System;
using Avalonia.Controls;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Diff;
using ForkPlus.Git.Diff.Presentation;
using ForkPlus.UI.Controls.Editor.Diff;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.UserControls.BinaryDiff;

namespace ForkPlus.UI.Controls
{
	public class CommitFileDiffControl : FileDiffControl
	{
		public event EventHandler<CommitCodeEditor> ToggleStage;

		public event EventHandler<CommitCodeEditor> Stage;

		public event EventHandler<CommitCodeEditor> UnStage;

		public event EventHandler<CommitCodeEditor> Discard;

		// 修复（2026-09-16，"对 xx 个文件进行代码检视页面屏蔽 暂存/丢弃 浮窗"）：
		// AI 代码检视窗口置 false——文件 diff 选中区域旁不再弹出 Stage/Discard 悬浮按钮。
		// 默认 true 保持提交页原行为。
		public bool ShowStageDiscardButtons { get; set; } = true;

		public CommitFileDiffControl()
		{
			base.Target = FileDiffControlTarget.Commit;
		}

		// Bug 修复（2026-09-04，"右键菜单是另外的行为"）：原版 WPF 的 diff 编辑器右键菜单
		// 只有 OpenFileInExternalEditor / HunkHistory / Copy / CopyAsPatch，Stage/Unstage/Discard
		// 只出现在选中区域旁的悬浮按钮（DiffSelectionLayer.ButtonsAdorner）和键盘快捷键
		// （CommitCodeEditor.OnKeyDown：Return=暂存切换、Delete=丢弃），不在右键菜单里。
		// 此前把这几个入口塞进右键菜单属于迁移偏差，已移除，恢复与原版一致的菜单结构。

		protected override void UpdateView(bool loadLargeDiff)
		{
			RepositoryUserControl repositoryUserControl = base.RepositoryUserControl;
			GitCommandResult<DiffContent> content = base.Content;
			if (base.Content == null)
			{
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
				});
				return;
			}
			if (!base.Content.Succeeded)
			{
				GitCommandError error2 = base.Content.Error;
				GitCommandError.ChangesAreTooLarge error = error2 as GitCommandError.ChangesAreTooLarge;
				if (error != null)
				{
					ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
					{
						c.ResetEvents();
						c.FallbackMessage = PreferencesLocalization.Current("Changes are too large (") + FileHelper.GetReadableFileSize(error.FileSize, addSizeInBytes: false) + ")";
						c.Button1Title = PreferencesLocalization.Current("Load Diff");
						c.Button1Click += delegate
						{
							ShowLargeUntrackedChanges?.Invoke(this, EventArgs.Empty);
						};
						h.Collapse();
					});
				}
				else
				{
					base.UpdateView();
				}
				return;
			}
			ChangedFile changedFile = base.Content.Result.ChangedFile;
			if (changedFile.ChangeType == ChangeType.Unmerged)
			{
				bool resolved = content.Result.IsConflictResolved();
				ShowSubView(() => new MergeConflictUserControl(), delegate(MergeConflictUserControl c, FileControlHeaderUserControl h)
				{
					c.SetConflict(repositoryUserControl, base.Content.Result, repositoryUserControl.RepositoryStatus?.RepositoryState, changedFile, resolved);
					if (resolved)
					{
						h.Collapse();
					}
					else
					{
						ShowHeaderIfAllowed(h, changedFile);
					}
				});
				return;
			}
			DiffContent result = base.Content.Result;
			ParsedDiffContent parsedDiffContent = result as ParsedDiffContent;
			if (parsedDiffContent != null)
			{
				Diff diff2 = parsedDiffContent.Diff;
				if (diff2 == null)
				{
					if (changedFile.ChangeType == ChangeType.Unchanged)
					{
						base.UpdateView(loadLargeDiff);
						return;
					}
					ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
					{
						h.Collapse();
						c.FallbackMessage = PreferencesLocalization.Current("File has no changes");
					});
					return;
				}
				else if (diff2.Type == Diff.FileType.Text)
				{
					if (changedFile is SubmoduleChangedFile)
					{
						base.UpdateView(loadLargeDiff);
						return;
					}
					if (FileDiffControl.IsLfsContent(diff2))
					{
						ParsedLfsDiff? parsedLfsDiff2 = FileDiffControl.AsLFSContent(diff2);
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
					DiffLocation location2 = (changedFile.Staged ? DiffLocation.Staged : DiffLocation.Unstaged);
					ShowSubView(delegate
					{
						CommitTextDiffControl commitTextDiffControl2 = new CommitTextDiffControl(base.Target);
						commitTextDiffControl2.PositionCache = _positionCache;
						commitTextDiffControl2.ShowStageDiscardButtons = ShowStageDiscardButtons;
						commitTextDiffControl2.ToggleStage += delegate(object s, CommitCodeEditor editor)
						{
							this.ToggleStage?.Invoke(this, editor);
						};
						commitTextDiffControl2.Stage += delegate(object s, CommitCodeEditor editor)
						{
							this.Stage?.Invoke(this, editor);
						};
						commitTextDiffControl2.Unstage += delegate(object s, CommitCodeEditor editor)
						{
							this.UnStage?.Invoke(this, editor);
						};
						commitTextDiffControl2.Discard += delegate(object s, CommitCodeEditor editor)
						{
							this.Discard?.Invoke(this, editor);
						};
						return commitTextDiffControl2;
					}, delegate(CommitTextDiffControl c, FileControlHeaderUserControl h)
					{
						c.IsStaged = changedFile.Staged;
						c.IsNewOrUntracked = !changedFile.Tracked || changedFile.New;
						c.EditorContextMenuOpening += delegate(object s, global::Avalonia.Input.ContextRequestedEventArgs e)
					{
						DiffCodeEditor diffCodeEditor2 = e.Source as DiffCodeEditor ?? s as DiffCodeEditor;
						if (diffCodeEditor2 == null)
						{
							e.Handled = true;
							return;
						}
						ContextMenu contextMenu2 = diffCodeEditor2.ContextMenu;
					contextMenu2.Items.Clear();
					FileDiffControl.Commands.OpenFileInExternalEditor.AddMenuItems(repositoryUserControl, diffCodeEditor2, contextMenu2, changedFile.Path);
						contextMenu2.AddSeparatorIfNeeded();
						FileDiffControl.Commands.HunkHistory.AddMenuItems(repositoryUserControl, diffCodeEditor2, changedFile.Path, contextMenu2);
						contextMenu2.Items.Add(new Separator());
						FileDiffControl.Commands.Copy.AddMenuItems(diffCodeEditor2, contextMenu2);
						FileDiffControl.Commands.CopyAsPatch.AddMenuItems(diffCodeEditor2, contextMenu2);
						contextMenu2.Items.Add(new Separator());
						FileDiffControl.Commands.HunkAttribution.AddMenuItems(diffCodeEditor2, contextMenu2, changedFile.Path);
					};
						c.SetLineBlameContext(CreateLineBlameContext(changedFile, parsedDiffContent.GitModule));
						c.SetDiff(diff2, parsedDiffContent.TabWidth, parsedDiffContent.EntireFile, location2);
						ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Text);
					});
				}
				else
				{
					base.UpdateView(loadLargeDiff);
				}
				return;
			}
			result = base.Content.Result;
			TextDiffContent textContent = result as TextDiffContent;
			if (textContent != null)
			{
				DiffLocation location = (changedFile.Staged ? DiffLocation.Staged : DiffLocation.Unstaged);
				GitCommandResult<Patch> gitCommandResult = FileDiffControl.Parser.Parse(textContent.Text);
				if (!gitCommandResult.Succeeded)
				{
					ShowErrorView(gitCommandResult.Error);
					return;
				}
				Diff diff = gitCommandResult.Result.Diffs.FirstItem();
				if (diff == null)
				{
					ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
					{
						h.Collapse();
						c.FallbackMessage = PreferencesLocalization.Current("File has no changes");
					});
					return;
				}
				if (!loadLargeDiff && diff != null && (textContent.Text.Length > base.MaxDiffSize || diff.IsMinified))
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
					CommitTextDiffControl commitTextDiffControl = new CommitTextDiffControl(base.Target);
					commitTextDiffControl.PositionCache = _positionCache;
					commitTextDiffControl.ShowStageDiscardButtons = ShowStageDiscardButtons;
					commitTextDiffControl.ToggleStage += delegate(object s, CommitCodeEditor editor)
					{
						this.ToggleStage?.Invoke(this, editor);
					};
					commitTextDiffControl.Stage += delegate(object s, CommitCodeEditor editor)
					{
						this.Stage?.Invoke(this, editor);
					};
					commitTextDiffControl.Unstage += delegate(object s, CommitCodeEditor editor)
					{
						this.UnStage?.Invoke(this, editor);
					};
					commitTextDiffControl.Discard += delegate(object s, CommitCodeEditor editor)
					{
						this.Discard?.Invoke(this, editor);
					};
					return commitTextDiffControl;
				}, delegate(CommitTextDiffControl c, FileControlHeaderUserControl h)
				{
					c.IsStaged = changedFile.Staged;
					c.IsNewOrUntracked = !changedFile.Tracked || changedFile.New;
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
				FileDiffControl.Commands.OpenFileInExternalEditor.AddMenuItems(repositoryUserControl, diffCodeEditor, contextMenu, changedFile.Path);
				FileDiffControl.Commands.Copy.AddMenuItems(diffCodeEditor, contextMenu);
				FileDiffControl.Commands.CopyAsPatch.AddMenuItems(diffCodeEditor, contextMenu);
				contextMenu.Items.Add(new Separator());
				FileDiffControl.Commands.HunkAttribution.AddMenuItems(diffCodeEditor, contextMenu, changedFile.Path);
			};
					if (repositoryUserControl?.GitModule != null)
					{
						c.SetLineBlameContext(CreateLineBlameContext(changedFile, repositoryUserControl.GitModule));
					}
					c.SetDiff(diff, textContent.TabWidth, textContent.EntireFile, location);
					ShowHeaderIfAllowed(h, changedFile, FileControlHeaderMode.Text);
				});
				return;
			}
			result = base.Content.Result;
			SubmoduleDiffContent submoduleContent = result as SubmoduleDiffContent;
			if (submoduleContent != null)
			{
				ShowSubView(() => new SubmoduleDiffUserControl(), delegate(SubmoduleDiffUserControl c, FileControlHeaderUserControl h)
				{
					c.Update(repositoryUserControl, submoduleContent, ViewMode.Commmit);
					ShowHeaderIfAllowed(h, changedFile);
				});
			}
			else
			{
				base.UpdateView();
			}
		}
	}
}
