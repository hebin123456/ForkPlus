using System;
using ForkPlus.UI.WpfCompat;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Diff;
using ForkPlus.Git.Diff.Parsing;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Controls.Editor.Diff.LineBlame;
using ForkPlus.UI.CustomCommands;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Helpers;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class FileHistoryWindow : CustomWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly Sha? _revisionToSelect;

		[Null]
		private readonly ForkPlus.Git.Reference _targetReference;

		private readonly ShowFileHistoryWindowCommand.Mode _mode;

		private readonly DelayedAction<HistoryEntryViewModel[]> _delayedAction;
		private bool _closed;

		private bool _startUpFinished;

		private RevisionWithFiles[] _revisions;

		private string[] _patches;

		private HistoryEntryViewModel[] _selectedHistoryEntries;

		private MultiselectionTreeViewItem _root = new MultiselectionTreeViewItem();

		[Null]
		private Job _showDiffJob;

		private GitModule GitModule => _repositoryUserControl.GitModule;

		public FileHistoryWindow(RepositoryUserControl repositoryUserControl, ShowFileHistoryWindowCommand.Mode mode, Sha? revisionToSelect, [Null] ForkPlus.Git.Reference targetReference)
		{
			_repositoryUserControl = repositoryUserControl;
			_mode = mode;
			_revisionToSelect = revisionToSelect;
			_targetReference = targetReference;
			base.Title = PathHelper.GetReadableFileName(mode.Path) + " - " + Translate("History");
			base.ShowInTaskbar = true;
			// 修复链 23：删除 CenterScreen（多显示器下居中到主显示器而非主窗口所在屏；打开方用 ShowAtOwnerScreen）。
			ResizeMode = ResizeMode.CanResizeWithGrip;
			InitializeComponent();
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			HistoryTitleTextBlock.Text = Translate("History");
			_delayedAction = new DelayedAction<HistoryEntryViewModel[]>(RefreshDiff);
			Closed += (_, _) =>
			{
				_closed = true;
				_delayedAction.Dispose();
				_showDiffJob?.Monitor.Cancel();
			};
			TreeView.RootItem = _root;
			if (mode is ShowFileHistoryWindowCommand.Mode.Directory || mode is ShowFileHistoryWindowCommand.Mode.Hunk)
			{
				TreeView.SelectionMode = SelectionMode.Single;
			}
			else if (mode is ShowFileHistoryWindowCommand.Mode.File)
			{
				TreeView.SelectionMode = SelectionMode.Multiple;
			}
			FileIcon.Source = IconTools.GetImageSourceForExtension(Path.GetExtension(mode.Path));
			FileNameTextBlock.FilePath = mode.Path;
			global::Avalonia.Controls.ToolTip.SetTip(FileNameTextBlock,mode.Path);
			if (targetReference != null)
			{
				TargetReferenceGitPointView.Value = targetReference;
			}
			FileDiffControl.Target = ((mode is ShowFileHistoryWindowCommand.Mode.Hunk) ? FileDiffControlTarget.HunkHistory : FileDiffControlTarget.History);
			base.SizeChanged += FileHistoryWindow_SizeChanged;
			base.Activated += FileHistoryWindow_Activated;
			WeakEventManager<NotificationCenter, EventArgs<int>>.AddHandler(NotificationCenter.Current,"DiffContextSizeChanged",delegate
(object sender, global::System.EventArgs e)			{
				_delayedAction.ReinvokeNow();
			});
			WeakEventManager<NotificationCenter, EventArgs<bool>>.AddHandler(NotificationCenter.Current,"DiffIgnoreWhitespacesChanged",delegate
(object sender, global::System.EventArgs e)			{
				_delayedAction.ReinvokeNow();
			});
			WeakEventManager<NotificationCenter, EventArgs<bool>>.AddHandler(NotificationCenter.Current,"DiffShowEntireFileChanged",delegate
(object sender, global::System.EventArgs e)			{
				_delayedAction.ReinvokeNow();
			});
			this.AddCommandBinding(RepositoryUserControl.Commands.OpenFileInDefaultEditor.CreateShortcutCommandBinding(delegate
			{
				HistoryEntryViewModel historyEntryViewModel4 = _selectedHistoryEntries?.FirstItem();
				if (historyEntryViewModel4 != null)
				{
					RepositoryUserControl.Commands.OpenFileInDefaultEditor.Execute(GitModule, historyEntryViewModel4.Sha.ToString(), historyEntryViewModel4.ChangedFile);
				}
			}));
			this.AddCommandBinding(RepositoryUserControl.Commands.CopyRevisionSha.CreateShortcutCommandBinding(delegate
			{
				HistoryEntryViewModel[] selectedHistoryEntries4 = _selectedHistoryEntries;
				List<Revision> list3 = new List<Revision>((selectedHistoryEntries4 != null) ? selectedHistoryEntries4.Length : 0);
				HistoryEntryViewModel[] selectedHistoryEntries5 = _selectedHistoryEntries;
				foreach (HistoryEntryViewModel historyEntryViewModel3 in selectedHistoryEntries5)
				{
					list3.Add(historyEntryViewModel3.Revision.Revision);
				}
				RepositoryUserControl.Commands.CopyRevisionSha.Execute(list3.ToArray());
			}));
			this.AddCommandBinding(RepositoryUserControl.Commands.CopyRevisionInfo.CreateShortcutCommandBinding(delegate
			{
				HistoryEntryViewModel[] selectedHistoryEntries2 = _selectedHistoryEntries;
				List<Revision> list2 = new List<Revision>((selectedHistoryEntries2 != null) ? selectedHistoryEntries2.Length : 0);
				HistoryEntryViewModel[] selectedHistoryEntries3 = _selectedHistoryEntries;
				foreach (HistoryEntryViewModel historyEntryViewModel2 in selectedHistoryEntries3)
				{
					list2.Add(historyEntryViewModel2.Revision.Revision);
				}
				RepositoryUserControl.Commands.CopyRevisionInfo.Execute(list2.ToArray());
			}));
			this.AddCommandBinding(RepositoryUserControl.Commands.RunExternalDiffTool.CreateShortcutCommandBinding(delegate
			{
				HistoryEntryViewModel[] selectedHistoryEntries = _selectedHistoryEntries;
				int num = ((selectedHistoryEntries != null) ? selectedHistoryEntries.Length : 0);
				if (num > 0 && num <= 2)
				{
					HistoryEntryViewModel historyEntryViewModel = _selectedHistoryEntries.FirstItem();
					RunExternalDiffToolCommand.DiffTarget.Revision diffTarget = new RunExternalDiffToolCommand.DiffTarget.Revision(changedFile: historyEntryViewModel.ChangedFile, otherSha: (num == 2) ? new Sha?(_selectedHistoryEntries[1].Sha) : null, sha: historyEntryViewModel.Sha);
					List<ExternalTool> list = ExternalToolManager.RevealAvailableDiffTools().Filter((ExternalTool x) => x.IsVisible);
					if (list.Count > 0)
					{
						ExternalTool diffTool = list.FirstItemStruct((ExternalTool x) => x.IsPrimary) ?? list[0];
						RepositoryUserControl.Commands.RunExternalDiffTool.Execute(_repositoryUserControl, diffTarget, diffTool);
					}
				}
			}));
			// Migration note（根因，模块19 探针实证的同类 bug，模块20 修复）：WPF 原仓在
			// OnInitialized override 里加载文件历史——WPF 的 Initialized 在构造完成后触发，
			// 字段已就绪。Avalonia 12 的 Initialized 在 TopLevel 基类构造链中触发
			// （Window..ctor → TopLevel..ctor → PresentationSource..ctor → OnAttachedToVisualTreeCore
			// → InitializeIfNeeded → OnInitialized），此刻派生类构造器字段全未赋值
			// （_repositoryUserControl=null → 第一行 NRE → catch 吞掉 → 历史列表/时间线/diff
			// 永不装配，生产必现空窗口）。Avalonia 等价时机 = 构造器尾部，逻辑与原版逐字节一致。
			LoadHistory();
		}

		// Migration note（根因）：WPF OnSourceInitialized 在 Avalonia 无对应生命周期（原为死代码，
		// 窗口位置从未恢复）。改 OnOpened override（CustomWindow 已提供 OnOpened 虚链）。
		protected override void OnOpened(EventArgs e)
		{
			base.OnOpened(e);
			this.SetWindowLocationState(ForkPlusSettings.Default.HistoryWindowLocationState);
		}

		// Migration note（根因）：原为非 override 的隐藏方法，CustomWindow.PositionChanged 的
		// 虚分发永远到不了这里（移动窗口保存位置从未执行）。改 override 接入分发链。
		protected override void OnLocationChanged(EventArgs e)
		{
			base.OnLocationChanged(e);
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.HistoryWindowLocationState = this.GetWindowLocationState();
			}
		}

		private void FileHistoryWindow_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			if (_startUpFinished)
			{
				ForkPlusSettings.Default.HistoryWindowLocationState = this.GetWindowLocationState();
			}
		}

		private void FileHistoryWindow_Activated(object sender, EventArgs e)
		{
			if (!_startUpFinished)
			{
				_startUpFinished = true;
			}
		}

		/// <summary>加载文件历史（WPF 原版 OnInitialized 主体，Avalonia 由构造器尾部调用）。</summary>
		private async void LoadHistory()
		{
			try
			{
				RepositoryData repositoryData = _repositoryUserControl.RepositoryData;
				if (repositoryData == null)
				{
					return;
				}
				ShowFileHistoryWindowCommand.Mode mode = _mode;
				ShowFileHistoryWindowCommand.Mode.Hunk hunk = mode as ShowFileHistoryWindowCommand.Mode.Hunk;
				if (hunk != null)
				{
					if (hunk.LineRange.Start < 1 || (!repositoryData.References.HeadSha.HasValue && hunk.RevisionSpec == null && !_revisionToSelect.HasValue))
					{
						ShowEmptyHistory("These lines have not been committed yet.");
						return;
					}
					var module = GitModule;
					string revisionSpec = hunk.RevisionSpec ?? _revisionToSelect?.ToString() ?? _targetReference?.Sha.ToString() ?? repositoryData.References.HeadSha?.ToString();
					BusyIndicator.Show();
					GitCommandResult<(RevisionWithFiles[], string[])> gitCommandResult = await Task.Run(() => new GetFileHistoryGitCommand().ExecuteAtRevision(module, hunk.Path, hunk.LineRange, revisionSpec));
					if (_closed) return;
					BusyIndicator.Hide();
					if (!gitCommandResult.Succeeded)
					{
						ShowErrorFallback(gitCommandResult.Error);
						return;
					}
					if (gitCommandResult.Result.Item1.Length == 0)
					{
						ShowEmptyHistory("No matching lines in this revision.");
						return;
					}
					_revisions = gitCommandResult.Result.Item1;
					_patches = gitCommandResult.Result.Item2;
					RevisionTimeLine.Revisions = gitCommandResult.Result.Item1;
					CodeEditorFallbackUserControl.Hide();
					ChangedFile changedFile = new ChangedFile(hunk.Path, StatusType.Modified);
					RevisionWithFiles[] item = gitCommandResult.Result.Item1;
					foreach (RevisionWithFiles revision in item)
					{
						_root.Children.Add(new HistoryEntryViewModel(revision, changedFile));
					}
				}
				else if (_mode is ShowFileHistoryWindowCommand.Mode.File || _mode is ShowFileHistoryWindowCommand.Mode.Directory)
				{
					BusyIndicator.Show();
					GitCommandResult<RevisionWithFiles[]> gitCommandResult2 = await Task.Run(() => new GetFileHistoryGitCommand().Execute(GitModule, repositoryData.Submodules.Items, _mode.Path, _targetReference?.Sha));
					if (_closed) return;
					BusyIndicator.Hide();
					if (!gitCommandResult2.Succeeded)
					{
						ShowErrorFallback(gitCommandResult2.Error);
						return;
					}
					if (gitCommandResult2.Result.Length == 0)
					{
						ShowEmptyHistory("No commits found for this path.");
						return;
					}
					_revisions = gitCommandResult2.Result;
					RevisionTimeLine.Revisions = gitCommandResult2.Result;
					CodeEditorFallbackUserControl.Hide();
					RevisionWithFiles[] item = gitCommandResult2.Result;
					foreach (RevisionWithFiles revisionWithFiles in item)
					{
						if (_mode is ShowFileHistoryWindowCommand.Mode.Directory)
						{
							FolderHistoryEntryViewModel folderHistoryEntryViewModel = new FolderHistoryEntryViewModel(revisionWithFiles, revisionWithFiles.ChangedFiles.FirstItem());
							_root.Children.Add(folderHistoryEntryViewModel);
							ChangedFile[] changedFiles = revisionWithFiles.ChangedFiles;
							foreach (ChangedFile changedFile2 in changedFiles)
							{
								folderHistoryEntryViewModel.Children.Add(new SubItemFileHistoryEntryViewModel(revisionWithFiles, changedFile2));
							}
						}
						else if (_mode is ShowFileHistoryWindowCommand.Mode.File)
						{
							_root.Children.Add(new HistoryEntryViewModel(revisionWithFiles, revisionWithFiles.ChangedFiles.FirstItem()));
						}
					}
					if (_mode is ShowFileHistoryWindowCommand.Mode.Directory)
					{
						_root.ExpandAllChildren();
					}
				}
				TreeView.Focus();
				HistoryEntryViewModel historyEntryViewModel = GetElementBySha(_revisionToSelect) ?? GetFirstItemToSelect();
				if (historyEntryViewModel != null)
				{
					TreeView.SelectedItem = historyEntryViewModel;
					TreeView.ScrollIntoView(historyEntryViewModel);
				}
			}
			catch (Exception ex)
			{
				Log.Error("Loading file history failed", ex);
				if (!_closed)
				{
					BusyIndicator.Hide();
					ShowErrorFallback(ex.Message);
				}
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
			else
			{
				base.OnKeyDown(e);
			}
		}

		private void TreeView_MouseDoubleClick(object sender, global::Avalonia.Input.TappedEventArgs e)
		{
			if (TreeView.LastClickedItem is HistoryEntryViewModel historyEntryViewModel)
			{
				RevealRevision(historyEntryViewModel.Sha);
			}
		}

		private void TreeView_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			e.Handled = true;
			HistoryEntryViewModel[] array = e.RemovedItems.CompactMap((object x) => x as HistoryEntryViewModel);
			if (array != null)
			{
				HistoryEntryViewModel[] array2 = array;
				for (int i = 0; i < array2.Length; i++)
				{
					array2[i].SelectionType = ListBoxSelectionType.None;
				}
			}
			_selectedHistoryEntries = TreeView.SelectedItems.CompactMap((object x) => x as HistoryEntryViewModel);
			MultiselectionTreeViewItem[] selectedHistoryEntries = _selectedHistoryEntries;
			selectedHistoryEntries.RefreshSelectionType();
			if (_selectedHistoryEntries.Length == 2)
			{
				_selectedHistoryEntries = SortEntriesByIndex(_selectedHistoryEntries);
			}
			_showDiffJob?.Monitor.Cancel();
			_showDiffJob = null;
			RefreshRevisionTimeLine(_selectedHistoryEntries);
			_delayedAction.InvokeWithDelay(_selectedHistoryEntries);
		}

		private void TreeView_ContextMenuOpening(object sender, global::Avalonia.Input.ContextRequestedEventArgs e)
		{
			HistoryEntryViewModel[] array = ClickedItems(TreeView);
			if (array.Length == 2)
			{
				ChangedFile changedFile = array[0].ChangedFile;
				List<ExternalTool> list = ExternalToolManager.RevealAvailableDiffTools().Filter((ExternalTool x) => x.IsVisible);
				if (list.Count > 0)
				{
					Sha sha = array[0].Sha;
					Sha sha2 = array[1].Sha;
					RunExternalDiffToolCommand.DiffTarget.Revision diffTarget = new RunExternalDiffToolCommand.DiffTarget.Revision(sha, sha2, changedFile);
					bool isEnabled = !changedFile.IsDirectory;
					TreeView.ContextMenu.SetItems(CreateDiffToolContextMenuItems(_repositoryUserControl, diffTarget, list, isEnabled));
				}
			}
			else if (array.Length == 1)
			{
				HistoryEntryViewModel entry = array[0];
				List<Control> list2 = new List<Control>();
				MenuItem item = RepositoryUserControl.Commands.ShowRevisionInSeparateWindow.CreateMenuItem(delegate
				{
					RevisionDiffTarget.Revision target = new RevisionDiffTarget.Revision(entry.Sha);
					string fileToSelect = ((!(entry is FolderHistoryEntryViewModel)) ? entry.Revision.ChangedFiles.FirstItem().Path : IReadOnlyListExtensions.FirstItem(entry.Revision.ChangedFiles, (ChangedFile x) => x.Path == _selectedHistoryEntries.FirstItem()?.Path)?.Path);
					RepositoryUserControl.Commands.ShowRevisionInSeparateWindow.Execute(GitModule, target, fileToSelect);
				}, isEnabled: true, showShortcut: false);
				list2.Add(item);
				MenuItem menuItem = new MenuItem();
				menuItem.Header = Translate("Reveal in ForkPlus");
				menuItem.Click += delegate
				{
					RevealRevision(entry.Sha, entry.Path);
				};
				list2.Add(menuItem);
				if (entry is FolderHistoryEntryViewModel)
				{
					list2.AddRange(CreateRevisionContextMenuItems(entry));
				}
				else if (entry is SubItemFileHistoryEntryViewModel)
				{
					list2.AddRange(CreateFileContextMenuItems(entry));
				}
				else
				{
					list2.AddRange(CreateFileContextMenuItems(entry));
					list2.AddRange(CreateRevisionContextMenuItems(entry));
				}
				TreeView.ContextMenu.SetItems(list2);
			}
			else
			{
				e.Handled = true;
			}
		}

		private void OpenRevisionInSeparateWindowButton_Click(object sender, RoutedEventArgs e)
		{
			if (sender is Button { DataContext: HistoryEntryViewModel dataContext })
			{
				RevisionDiffTarget.Revision target = new RevisionDiffTarget.Revision(dataContext.Sha);
				string fileToSelect = ((!(dataContext is FolderHistoryEntryViewModel)) ? dataContext.Revision.ChangedFiles.FirstItem().Path : IReadOnlyListExtensions.FirstItem(dataContext.Revision.ChangedFiles, (ChangedFile x) => x.Path == _selectedHistoryEntries.FirstItem()?.Path)?.Path);
				RepositoryUserControl.Commands.ShowRevisionInSeparateWindow.Execute(GitModule, target, fileToSelect);
			}
		}

		private HistoryEntryViewModel[] SortEntriesByIndex(HistoryEntryViewModel[] entries)
		{
			List<int> list = new List<int>(2);
			foreach (HistoryEntryViewModel entry in entries)
			{
				list.Add(_revisions.IndexOf((RevisionWithFiles x) => x.Sha == entry.Sha));
			}
			list.Sort();
			List<HistoryEntryViewModel> list2 = new List<HistoryEntryViewModel>(2);
			foreach (int index in list)
			{
				list2.Add(IReadOnlyListExtensions.FirstItem(entries, (HistoryEntryViewModel x) => x.Sha == _revisions[index].Sha));
			}
			return list2.ToArray();
		}

		private HistoryEntryViewModel GetFirstItemToSelect()
		{
			if (_root.Children.Count < 1)
			{
				return null;
			}
			HistoryEntryViewModel historyEntryViewModel = _root.Children[0] as HistoryEntryViewModel;
			if (historyEntryViewModel is FolderHistoryEntryViewModel)
			{
				return historyEntryViewModel.Children[0] as SubItemFileHistoryEntryViewModel;
			}
			return historyEntryViewModel;
		}

		[Null]
		private HistoryEntryViewModel GetElementBySha(Sha? sha)
		{
			if (!sha.HasValue)
			{
				return null;
			}
			for (int i = 0; i < _root.Children.Count; i++)
			{
				HistoryEntryViewModel historyEntryViewModel = _root.Children[i] as HistoryEntryViewModel;
				Sha sha2 = historyEntryViewModel.Sha;
				Sha? sha3 = sha;
				if (sha2 == sha3)
				{
					if (historyEntryViewModel is FolderHistoryEntryViewModel)
					{
						return historyEntryViewModel.Children.First() as SubItemFileHistoryEntryViewModel;
					}
					return historyEntryViewModel;
				}
			}
			return null;
		}

		private static HistoryEntryViewModel[] ClickedItems(MultiselectionTreeView treeView)
		{
			if (!(treeView.LastClickedItem is HistoryEntryViewModel historyEntryViewModel))
			{
				return new HistoryEntryViewModel[0];
			}
			if (treeView.SelectedItems.Contains(historyEntryViewModel))
			{
				return treeView.SelectedItems.CompactMap((object x) => x as HistoryEntryViewModel);
			}
			return new HistoryEntryViewModel[1] { historyEntryViewModel };
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

		private IEnumerable<Control> CreateFileContextMenuItems(HistoryEntryViewModel entry)
		{
			ChangedFile changedFile = entry.ChangedFile;
			bool isEnabled = RepositoryUserControl.Commands.OpenFileInDefaultEditor.IsEditorAvailable(GitModule, entry.Path);
			yield return RepositoryUserControl.Commands.OpenFileInDefaultEditor.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.OpenFileInDefaultEditor.Execute(GitModule, entry.Sha.ToString(), changedFile);
			}, isEnabled);
			List<ExternalTool> diffTools = ExternalToolManager.RevealAvailableDiffTools().Filter((ExternalTool x) => x.IsVisible);
			if (diffTools.Count > 0)
			{
				RunExternalDiffToolCommand.DiffTarget.Revision diffTarget = new RunExternalDiffToolCommand.DiffTarget.Revision(entry.Sha, null, changedFile);
				bool diffIsEnabled = !changedFile.IsDirectory;
				CreateDiffToolContextMenuItems(_repositoryUserControl, diffTarget, diffTools, diffIsEnabled);
			}
			yield return RepositoryUserControl.Commands.ShowFileInFileExplorer.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.ShowFileInFileExplorer.Execute(GitModule, entry.Path);
			});
			yield return new Separator();
			MenuItem menuItem = RepositoryUserControl.Commands.ResetFileToStateAtRevision.CreateMenuItem("Reset File to State at Commit...", delegate
			{
				RepositoryUserControl.Commands.ResetFileToStateAtRevision.Execute(_repositoryUserControl, new ChangedFile[1] { changedFile }, entry.Sha.ToString());
			});
			menuItem.IsEnabled = !changedFile.IsDirectory;
			yield return menuItem;
			yield return new Separator();
			yield return RepositoryUserControl.Commands.SaveFile.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.SaveFile.Execute(_repositoryUserControl, changedFile, entry.Sha.ToString());
			});
			CustomCommand[] fileCustomCommands = CustomCommandManager.Current.GetCustomCommands(_repositoryUserControl.RepositoryData, CustomCommandTarget.RepositoryFile);
			CustomCommandEnvironment env = new CustomCommandEnvironment(GitModule, changedFile.Path, entry.Sha);
			if (changedFile is SubmoduleChangedFile submoduleChangedFile)
			{
				fileCustomCommands = CustomCommandManager.Current.GetCustomCommands(_repositoryUserControl.RepositoryData, CustomCommandTarget.Submodule);
				CustomCommandEnvironment.Parameter[] parameters = new CustomCommandEnvironment.SubmoduleParameter[1]
				{
					new CustomCommandEnvironment.SubmoduleParameter(submoduleChangedFile.Submodule)
				};
				env = new CustomCommandEnvironment(GitModule, parameters);
			}
			if (fileCustomCommands.Length != 0)
			{
				yield return new Separator();
				List<MenuItem> customMenuItems = new List<MenuItem>();
				foreach (CustomCommand customCommand in fileCustomCommands)
				{
					if (customCommand.OS.IsSupported())
					{
						customCommand.AddCustomCommandItem(_repositoryUserControl, env, customCommand.Name.Split(Consts.Chars.Slash), 0, customMenuItems);
					}
				}
				foreach (MenuItem customMenuItem in customMenuItems)
				{
					yield return customMenuItem;
				}
			}
		}

		private IEnumerable<Control> CreateRevisionContextMenuItems(HistoryEntryViewModel entry)
		{
			CustomCommand[] revisionCustomCommands = CustomCommandManager.Current.GetCustomCommands(_repositoryUserControl.RepositoryData, CustomCommandTarget.Revision);
			if (revisionCustomCommands.Length != 0)
			{
				yield return new Separator();
				List<MenuItem> customMenuItems = new List<MenuItem>();
				foreach (CustomCommand customCommand in revisionCustomCommands)
				{
					if (customCommand.OS.IsSupported())
					{
						customCommand.AddCustomCommandItem(_repositoryUserControl, new CustomCommandEnvironment(GitModule, entry.Sha), customCommand.Name.Split(Consts.Chars.Slash), 0, customMenuItems);
					}
				}
				foreach (MenuItem menuItem in customMenuItems)
				{
					yield return menuItem;
				}
			}
			yield return new Separator();
			yield return RepositoryUserControl.Commands.CopyRevisionSha.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.CopyRevisionSha.Execute(new Revision[1] { entry.Revision.Revision });
			});
			yield return RepositoryUserControl.Commands.CopyRevisionInfo.CreateMenuItem(delegate
			{
				RepositoryUserControl.Commands.CopyRevisionInfo.Execute(new Revision[1] { entry.Revision.Revision });
			});
		}

		private IEnumerable<Control> CreateDiffToolContextMenuItems(RepositoryUserControl repositoryUserControl, RunExternalDiffToolCommand.DiffTarget diffTarget, IReadOnlyList<ExternalTool> diffTools, bool isEnabled)
		{
			if (diffTools.Count == 1)
			{
				ExternalTool diffTool = diffTools[0];
				yield return RepositoryUserControl.Commands.RunExternalDiffTool.CreateMenuItemFormat("Diff in {0}", new object[1] { diffTool.Name }, delegate
				{
					RepositoryUserControl.Commands.RunExternalDiffTool.Execute(repositoryUserControl, diffTarget, diffTool);
				}, isEnabled);
			}
			else if (diffTools.Count > 1)
			{
				MenuItem menuItem = new MenuItem
				{
					Header = PreferencesLocalization.MenuHeader("External Diff"),
					IsEnabled = isEnabled
				};
				foreach (ExternalTool diffTool in diffTools)
				{
					ExternalTool capturedDiffTool = diffTool;
					MenuItem newItem = RepositoryUserControl.Commands.RunExternalDiffTool.CreateMenuItem(capturedDiffTool.Name ?? "", delegate
					{
						RepositoryUserControl.Commands.RunExternalDiffTool.Execute(repositoryUserControl, diffTarget, capturedDiffTool);
					}, isEnabled: true, null, capturedDiffTool.IsPrimary);
					menuItem.Items.Add(newItem);
				}
				yield return menuItem;
			}
		}

		private void RefreshDiff(HistoryEntryViewModel[] historyEntries)
		{
			// 守卫空参数：构造期订阅的 DiffContextSizeChanged/DiffIgnoreWhitespacesChanged/
			// DiffShowEntireFileChanged 走 _delayedAction.ReinvokeNow()——DelayedAction 会用
			// 最近一次 InvokeWithDelay 的参数重放；窗口从未发生选择时 _parameter 仍是 null，
			// 此处不守卫直接 NRE（WPF 原版同样存在，正常使用序不触发；Avalonia 迁移的
			// NotificationCenter 全局事件更早可达——设置面板或其它窗口改偏好时，
			// 历史窗口尚无选择即收到事件）。无选择 = 无 diff 可刷新，保持当前视图。
			if (_closed || historyEntries == null || historyEntries.Length == 0)
			{
				return;
			}
			if (historyEntries.Length > 2)
			{
				FallbackUserControl fallbackUserControl = new FallbackUserControl();
				fallbackUserControl.FallbackTitle = Translate("Select two commits to see difference between them");
				fallbackUserControl.FallbackMessage = string.Format(Translate("{0} commits selected"), historyEntries.Length);
				FileDiffControl.ShowSubView(() => fallbackUserControl, delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
				});
				return;
			}
			HistoryEntryViewModel historyEntry = historyEntries[0];
			int tabWidth = GitModule.Settings.TabWidth;
			_showDiffJob?.Monitor.Cancel();
			_showDiffJob = null;
			if (_mode is ShowFileHistoryWindowCommand.Mode.Hunk)
			{
				int selectedIndex = TreeView.SelectedIndex;
				if (selectedIndex != -1)
				{
					if (selectedIndex >= _patches.Length)
					{
						Log.Error($"Cannot find patch for selected revision: {selectedIndex}");
						return;
					}
					string diffString = _patches[selectedIndex];
					FileDiffControl.RepositoryUserControl = _repositoryUserControl;
					FileDiffControl.LineBlame = LineBlameInfo.Revision(historyEntry.Sha.ToString(), historyEntry.Sha + "~1");
					FileDiffControl.Content = ParsePatch(diffString, historyEntry.ChangedFile, GitModule, tabWidth);
					FileDiffControl.Target = FileDiffControlTarget.HunkHistory;
				}
				return;
			}
			_showDiffJob = _repositoryUserControl.JobQueue.Add(Translate("Load diff for history"), delegate(JobMonitor monitor)
			{
				if (!monitor.IsCanceled)
				{
					RevisionDiffTarget target = new RevisionDiffTarget.Revision(historyEntry.Sha);
					if (historyEntries.Length == 2)
					{
						target = new RevisionDiffTarget.Range(historyEntry.Sha, historyEntries[1].Sha);
					}
					LineBlameInfo lineBlame = ((target is RevisionDiffTarget.Range range)
						? LineBlameInfo.Revision(range.Sha.ToString(), range.OtherSha.ToString())
						: LineBlameInfo.Revision(target.Sha.ToString(), target.Sha + "~1"));
					GitCommandResult<DiffContent> diffPresentationResult = new GetRevisionFileChangesGitCommand().Execute(GitModule, target, historyEntry.ChangedFile, ForkPlusSettings.Default.DiffContextSize, tabWidth, ForkPlusSettings.Default.DiffIgnoreWhitespaces, ForkPlusSettings.Default.DiffShowEntireFile);
					if (!monitor.IsCanceled)
					{
						base.Dispatcher.Post(delegate
						{
							if (!monitor.IsCanceled)
							{
								FileDiffControl.RepositoryUserControl = _repositoryUserControl;
								FileDiffControl.LineBlame = lineBlame;
								FileDiffControl.Content = diffPresentationResult;
								FileDiffControl.Target = FileDiffControlTarget.History;
								_showDiffJob = null;
							}
						});
					}
				}
			}, JobFlags.Hidden);
		}

		private GitCommandResult<DiffContent> ParsePatch(string diffString, ChangedFile changedFile, GitModule gitModule, int tabWidth)
		{
			GitCommandResult<Patch> gitCommandResult = new PatchParser().Parse(diffString, "a/", "b/");
			if (!gitCommandResult.Succeeded)
			{
				return GitCommandResult<DiffContent>.Failure(gitCommandResult.Error);
			}
			Patch result = gitCommandResult.Result;
			return GitCommandResult<DiffContent>.Success(new ParsedDiffContent(gitModule, changedFile, result.Diffs.FirstItem(), tabWidth, entireFile: false));
		}

		private void RevealRevision(Sha sha, [Null] string filePath = null)
		{
			(global::Avalonia.Application.Current?.ApplicationLifetime as global::Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow.Activate();
			if (MainWindow.ActiveRepositoryUserControl?.GitModule != GitModule)
			{
				Application.Current.TabManager()?.OpenRepository(GitModule.Path);
			}
			MainWindow.ActiveRepositoryUserControl?.SelectRevision(sha, filePath);
		}

		private void ShowEmptyHistory(string message)
		{
			BusyIndicator.Hide();
			TimelineTrack.Hide();
			RevisionTimeLine.Hide();
			CodeEditorFallbackUserControl.Show();
			CodeEditorFallbackUserControl.FallbackTitle = Translate("No commit history yet");
			CodeEditorFallbackUserControl.FallbackMessage = Translate(message);
		}

		private void ShowErrorFallback(GitCommandError error)
		{
			string message = error.FriendlyDescription ?? error.ToString();
			// Git tracing can surround the useful error with full command lines.
			string fatal = message.Split('\n').FirstOrDefault(line => line.StartsWith("fatal: ", StringComparison.Ordinal));
			ShowErrorFallback(fatal?.Trim() ?? message);
		}

		private void ShowErrorFallback(string errorString)
		{
			BusyIndicator.Hide();
			TimelineTrack.Hide();
			RevisionTimeLine.Hide();
			CodeEditorFallbackUserControl.Show();
			CodeEditorFallbackUserControl.FallbackTitle = Translate("Error");
			CodeEditorFallbackUserControl.FallbackMessage = errorString;
		}

		private void RefreshRevisionTimeLine(HistoryEntryViewModel[] selectedHistoryEntries)
		{
			RevisionTimeLine.ActiveRevision = selectedHistoryEntries.Length == 0 ? null : selectedHistoryEntries[0].Revision.Sha;
			RevisionTimeLine.ActiveRevision2 = ((selectedHistoryEntries.Length == 2) ? new Sha?(selectedHistoryEntries[1].Revision.Sha) : null);
		}

	}
}
