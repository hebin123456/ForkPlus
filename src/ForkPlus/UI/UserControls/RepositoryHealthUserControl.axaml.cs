using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Threading;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.WpfCompat;

namespace ForkPlus.UI.UserControls
{
	public partial class RepositoryHealthUserControl : UserControl, ILocalizableControl
	{
		/// <summary>陈旧分支阈值（天）：CommitterDate 距今达到该值标为陈旧。</summary>
		private const int StaleBranchDays = 90;

		/// <summary>大文件 Top-N。与 GetBiggestBlobsGitCommand.DefaultMaxCount 保持一致。</summary>
		private const int LargestFilesCount = GetBiggestBlobsGitCommand.DefaultMaxCount;

		/// <summary>分支行 ViewModel（陈旧/已合并/分叉三区共用）：勾选态 + 名称 + 明细文案。</summary>
		public class BranchHealthItemViewModel : INotifyPropertyChanged
		{
			public string FullReference { get; }

			internal string Tip { get; init; }

			public string Name { get; }

			public string DetailText { get; }

			public bool CanDelete { get; }

			public bool IsStale { get; }

			private bool _isChecked;

			public bool IsChecked
			{
				get
				{
					return _isChecked;
				}
				set
				{
					if (CanDelete && _isChecked != value)
					{
						_isChecked = value;
						PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("IsChecked"));
					}
				}
			}

			public event PropertyChangedEventHandler PropertyChanged;

			public BranchHealthItemViewModel(string fullReference, string name, string detailText, bool isStale = false, bool canDelete = true)
			{
				FullReference = fullReference;
				Name = name;
				DetailText = detailText;
				CanDelete = canDelete;
				IsStale = isStale;
			}
		}

		/// <summary>大文件行 ViewModel：路径 + 体积。</summary>
		public class BigBlobItemViewModel
		{
			public string Path { get; }

			public long Size { get; }

			public string SizeText { get; }

			public string Id { get; }
			public string ShortId => HasPath ? Id[..8] : "";
			public bool HasPath { get; }

			public BigBlobItemViewModel(string path, long size, string sizeText, string id)
			{
				HasPath = !string.IsNullOrEmpty(path);
				Path = HasPath ? path : id[..10];
				Id = id;
				Size = size;
				SizeText = sizeText;
			}
		}

		/// <summary>体积明细行 ViewModel：名称 + 体积（字节，用于排序）+ 体积文案 + 占比。</summary>
		public class GitDirSizeItemViewModel
		{
			public string Name { get; }

			public long Size { get; }

			public string SizeText { get; }

			public double Share { get; }

			public string ShareText { get; }

			public GitDirSizeItemViewModel(string name, long size, string sizeText, double share)
			{
				Name = name;
				Size = size;
				SizeText = sizeText;
				Share = share;
				ShareText = share.ToString("0.#", CultureInfo.CurrentUICulture) + "%";
			}
		}

		/// <summary>后台线程算好的整页数据（VM 已构造，回 UI 只做绑定）。</summary>
		private class RepositoryHealthData
		{
			public long GitSize;
			public int PackCount;
			public long PackSize;
			public int LooseCount;
			public long LooseSize;
			public bool MergedUnavailable;
			public bool FilesUnavailable;
			public ObservableCollection<BranchHealthItemViewModel> StaleBranches;
			public ObservableCollection<BranchHealthItemViewModel> MergedBranches;
			public ObservableCollection<BranchHealthItemViewModel> DivergedBranches;
			public List<BigBlobItemViewModel> LargestFiles;
			public List<GitDirSizeItemViewModel> SizeBreakdown;
		}

		[Null]
		private RepositoryUserControl _repositoryUserControl;

		[Null]
		private GitModule _gitModule;

		/// <summary>刷新令牌：每次 ShowHealth 自增，过期任务的回投结果直接丢弃。</summary>
		private volatile int _refreshToken;

		public RepositoryHealthUserControl()
		{
			InitializeComponent();
			ApplyLocalization();
		}

		private void Summary_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			var cells = ((Grid)sender).Children;
			bool compact = e.NewSize.Width < 780;
			for (int i = 0; i < cells.Count; i++)
			{
				Grid.SetColumn(cells[i], compact ? i % 2 * 2 : i);
				Grid.SetColumnSpan(cells[i], compact ? 2 : 1);
				Grid.SetRow(cells[i], compact ? i / 2 : 0);
			}
			((Border)cells[2]).BorderThickness = compact ? default : new Thickness(1, 0, 0, 0);
		}

		private void Columns_SizeChanged(object sender, SizeChangedEventArgs e)
		{
			bool stacked = e.NewSize.Width < 840;
			Grid.SetColumnSpan(BranchColumn, stacked ? 3 : 1);
			Grid.SetColumn(StorageColumn, stacked ? 0 : 2);
			Grid.SetColumnSpan(StorageColumn, stacked ? 3 : 1);
			Grid.SetRow(StorageColumn, stacked ? 1 : 0);
			StorageColumn.Margin = stacked ? new Thickness(0, 12, 0, 0) : new Thickness(14, 0, 0, 0);
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
		}

		/// <summary>开始分析并渲染。git 命令与目录枚举全部在 JobQueue 后台线程执行。</summary>
		public void ShowHealth(RepositoryUserControl repositoryUserControl, Action finished)
		{
			_repositoryUserControl = repositoryUserControl;
			_gitModule = repositoryUserControl.GitModule;
			LoadingTextBlock.Text = Translate("Analyzing repository health...");
			LoadingPanel.IsVisible = true;
			LoadingProgress.IsVisible = true;
			ContentContainer.Collapse();
			int token = ++_refreshToken;
			GitModule gitModule = _gitModule;
			// RepositoryData 是不可变快照，后台线程只读安全
			RepositoryData snapshot = repositoryUserControl.RepositoryData;
			// LeanBranchingMainBranch 在 UI 线程读好快照（设置读取不跨线程）
			string mergedBaseRef = ResolveMergedBaseRef(gitModule);
			repositoryUserControl.JobQueue.Add("RepositoryHealth", delegate (JobMonitor monitor)
			{
				RepositoryHealthData data = null;
				try
				{
					data = ComputeHealthData(gitModule, snapshot, mergedBaseRef, token);
				}
				catch (Exception ex)
				{
					Log.Warn("Repository health analysis failed: " + ex.Message);
				}
				Dispatcher.Post(() =>
				{
					if (token != _refreshToken)
						return;
					finished();
					if (data == null || gitModule != repositoryUserControl.GitModule)
					{
						LoadingProgress.IsVisible = false;
						LoadingTextBlock.Text = Translate("Repository analysis failed. Refresh to try again.");
						return;
					}
					RenderHealthData(data);
				});
			}, JobFlags.LongRunning, showMessageWhenDone: false);
		}

		internal void StopAnalysis() => ++_refreshToken;

		private static string ResolveMergedBaseRef([Null] GitModule gitModule)
		{
			string baseRef = gitModule?.Settings?.LeanBranchingMainBranch;
			if (string.IsNullOrWhiteSpace(baseRef))
			{
				baseRef = "HEAD";
			}
			return baseRef;
		}

		// ============================ 后台计算 ============================

		private RepositoryHealthData ComputeHealthData([Null] GitModule gitModule, [Null] RepositoryData snapshot, string mergedBaseRef, int token)
		{
			RepositoryHealthData data = new RepositoryHealthData();
			data.StaleBranches = new ObservableCollection<BranchHealthItemViewModel>();
			data.MergedBranches = new ObservableCollection<BranchHealthItemViewModel>();
			data.DivergedBranches = new ObservableCollection<BranchHealthItemViewModel>();
			data.LargestFiles = new List<BigBlobItemViewModel>();
			data.SizeBreakdown = new List<GitDirSizeItemViewModel>();
			if (gitModule == null)
			{
				return data;
			}
			ComputeOverviewAndBreakdown(gitModule, data, token);
			if (token != _refreshToken) return null;
			ComputeBranchSections(gitModule, snapshot, mergedBaseRef, data);
			if (token != _refreshToken) return null;
			ComputeLargestFiles(gitModule, data);
			return data;
		}

		// Linked worktrees share objects, refs and pack files. Classify each file once so
		// the overview and percentages agree even when Git is changing the repository.
		private void ComputeOverviewAndBreakdown(GitModule gitModule, RepositoryHealthData data, int token)
		{
			var root = new DirectoryInfo(gitModule.CommonGitDir ?? gitModule.GitDir());
			var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
			var sizes = new Dictionary<string, long>(StringComparer.Ordinal);
			var pending = new Stack<(DirectoryInfo Directory, string Category)>();
			pending.Push((root, null));
			while (pending.TryPop(out var entry))
			{
				if (token != _refreshToken) return;
				try
				{
					foreach (var item in entry.Directory.EnumerateFileSystemInfos("*", options))
					{
						if (token != _refreshToken) return;
						if (item is DirectoryInfo dir)
						{
							string category = entry.Category switch
							{
								null => dir.Name,
								"objects" => dir.Name switch
								{
									"pack" => "objects/pack",
									"info" => "objects/info",
									_ when dir.Name.Length == 2 && dir.Name.All(Uri.IsHexDigit) => "objects/loose",
									_ => "objects/other"
								},
								_ => entry.Category
							};
							pending.Push((dir, category));
							continue;
						}
						if (item is not FileInfo file) continue;
						long size = file.Length;
						string key = entry.Category ?? "";
						sizes[key] = sizes.GetValueOrDefault(key) + size;
						data.GitSize += size;
						if (key == "objects/pack" && file.Name.EndsWith(".pack", StringComparison.OrdinalIgnoreCase))
						{
							data.PackCount++;
							data.PackSize += size;
						}
						else if (key == "objects/loose")
						{
							data.LooseCount++;
							data.LooseSize += size;
						}
					}
				}
				catch (DirectoryNotFoundException) when (entry.Directory != root)
				{
					// A concurrent prune may remove a fan-out directory.
				}
			}
			foreach (var (key, size) in sizes.OrderByDescending(item => item.Value))
			{
				string name = key switch
				{
					"" => Translate("Other"),
					"objects/pack" => Translate("Packed objects"),
					"objects/loose" => Translate("Loose objects"),
					_ => key
				};
				if (size > 0)
					data.SizeBreakdown.Add(new GitDirSizeItemViewModel(name, size,
						ReadableSize(size), size * 100.0 / data.GitSize));
			}
		}

		private void ComputeBranchSections(GitModule gitModule, [Null] RepositoryData snapshot, string mergedBaseRef, RepositoryHealthData data)
		{
			var references = snapshot?.References;
			var upstreamStatus = snapshot?.UpstreamStatus;
			bool CheckedOut(LocalBranch branch) => branch.IsActive || snapshot?.Worktrees?.WorktreesByFullReference.ContainsKey(branch.FullReference) == true;
			if (references == null)
			{
				return;
			}
			var now = DateTime.Now;
			LocalBranch[] branchesByDate = references.LocalBranches.OrderBy((LocalBranch x) => x.CommitterDate).ToArray();
			// —— 陈旧分支：全部本地分支按 CommitterDate 升序，≥阈值标黄 ——
			foreach (LocalBranch branch in branchesByDate)
			{
				int daysOld = Math.Max(0, (int)(now - branch.CommitterDate).TotalDays);
				bool isStale = daysOld >= StaleBranchDays;
				string age = daysOld == 0 ? Translate("Today") : string.Format(CultureInfo.CurrentUICulture, Translate("{0} days old"), daysOld);
				string detail = CheckedOut(branch) ? Translate(branch.IsActive ? "Current" : "Worktree") + " · " + age : age;
				data.StaleBranches.Add(new BranchHealthItemViewModel(branch.FullReference, branch.Name, detail, isStale, !CheckedOut(branch)) { Tip = branch.Sha.ToString() });
			}
			// —— 已合并分支：GetMergedBranchesGitCommand 结果含基准自身，需排除基准与当前分支 ——
			GitCommandResult<string[]> mergedResult = new GetMergedBranchesGitCommand().Execute(gitModule, mergedBaseRef);
			data.MergedUnavailable = !mergedResult.Succeeded && references.HeadSha.HasValue;
			if (mergedResult.Succeeded)
			{
				HashSet<string> mergedSet = new HashSet<string>(mergedResult.Result, StringComparer.Ordinal);
				string baseFullRef = GetMergedBranchesGitCommand.ResolveBase(mergedBaseRef);
				foreach (LocalBranch branch in branchesByDate)
				{
					if (branch.IsActive || branch.FullReference == baseFullRef)
					{
						continue;
					}
					if (mergedSet.Contains(branch.FullReference))
					{
						data.MergedBranches.Add(new BranchHealthItemViewModel(
							branch.FullReference,
							branch.Name,
							string.Format(CultureInfo.CurrentUICulture, Translate("Merged into {0}"), mergedBaseRef),
							canDelete: !CheckedOut(branch)) { Tip = branch.Sha.ToString() });
					}
				}
			}
			// —— 分叉分支：UpstreamStatus（与侧栏/工具栏角标同一数据源）Ahead>0 且 Behind>0 ——
			if (upstreamStatus != null)
			{
				foreach (LocalBranch branch in branchesByDate)
				{
					if (branch.UpstreamFullReference == null)
					{
						continue;
					}
					UpstreamStatus? status = upstreamStatus.GetUpstreamStatus(branch);
					if (status.HasValue && status.Value.IsValid && status.Value.Ahead > 0 && status.Value.Behind > 0)
					{
						data.DivergedBranches.Add(new BranchHealthItemViewModel(
							branch.FullReference,
							branch.Name,
							string.Format(CultureInfo.CurrentUICulture, Translate("ahead {0}, behind {1}"), status.Value.Ahead, status.Value.Behind)));
					}
				}
			}
		}

		private void ComputeLargestFiles(GitModule gitModule, RepositoryHealthData data)
		{
			var blobsResult = new GetBiggestBlobsGitCommand().ExecuteWithIds(gitModule, LargestFilesCount);
			if (!blobsResult.Succeeded)
			{
				data.FilesUnavailable = true;
				return;
			}
			foreach (var (blobPath, blobSize, id) in blobsResult.Result)
			{
				data.LargestFiles.Add(new BigBlobItemViewModel(blobPath, blobSize, ReadableSize(blobSize), id));
			}
		}

		// ============================ 渲染（UI 线程） ============================

		private void RenderHealthData(RepositoryHealthData data)
		{
			LoadingPanel.IsVisible = false;
			ContentContainer.Show();
			GitSizeValueText.Text = ReadableSize(data.GitSize);
			PackedObjectsValueText.Text = data.PackCount.ToString("N0", CultureInfo.CurrentUICulture) + " · " + ReadableSize(data.PackSize);
			LooseObjectsValueText.Text = data.LooseCount.ToString("N0", CultureInfo.CurrentUICulture) + " · " + ReadableSize(data.LooseSize);
			StaleEmptyText.Text = Translate("No local branches");
			MergedEmptyText.Text = Translate(data.MergedUnavailable ? "Unavailable" : "No merged branches");
			DivergedEmptyText.Text = Translate("No diverged branches");
			FilesEmptyText.Text = Translate(data.FilesUnavailable ? "Unavailable" : "No files");
			SizeEmptyText.Text = Translate("Not available");
			FilesEmptyText.IsVisible = data.LargestFiles.Count == 0;
			SizeEmptyText.IsVisible = data.SizeBreakdown.Count == 0;
			FilesCount.Text = data.FilesUnavailable ? "—" : data.LargestFiles.Count.ToString("N0");
			SizeCount.Text = data.SizeBreakdown.Count.ToString("N0");
			StaleBranchList.ItemsSource = data.StaleBranches;
			MergedBranchList.ItemsSource = data.MergedBranches;
			DivergedBranchList.ItemsSource = data.DivergedBranches;
			foreach (var item in data.StaleBranches)
				item.PropertyChanged += (_, _) => UpdateDeleteButton(StaleDeleteButton, data.StaleBranches);
			foreach (var item in data.MergedBranches)
				item.PropertyChanged += (_, _) => UpdateDeleteButton(MergedDeleteButton, data.MergedBranches);
			LargestFilesList.ItemsSource = data.LargestFiles;
			SizeBreakdownList.ItemsSource = data.SizeBreakdown;
			UpdateBranchSummary(data.StaleBranches, data.MergedBranches, data.DivergedBranches);
			if (data.MergedUnavailable) MergedCount.Text = "—";
		}

		private static void UpdateDeleteButton(Button button, IEnumerable<BranchHealthItemViewModel> items)
		{
			int count = items.Count(x => x.IsChecked);
			button.IsEnabled = count > 0;
			button.Content = count == 0 ? Translate("Delete") : Translate("Delete") + " (" + count + ")";
			ToolTip.SetTip(button, Translate("Delete selected branches"));
		}

		private void UpdateBranchSummary(ObservableCollection<BranchHealthItemViewModel> local,
			ObservableCollection<BranchHealthItemViewModel> merged, ObservableCollection<BranchHealthItemViewModel> diverged)
		{
			int stale = local.Count(x => x.IsStale);
			AttentionItemsValueText.Text = (stale + merged.Count + diverged.Count).ToString("N0");
			StaleCount.Text = local.Count.ToString("N0");
			StaleHint.Text = string.Format(Translate("Inactive for {0}+ days · {1}"), StaleBranchDays, stale);
			MergedCount.Text = merged.Count.ToString("N0");
			DivergedCount.Text = diverged.Count.ToString("N0");
			StaleEmptyText.IsVisible = local.Count == 0;
			MergedEmptyText.IsVisible = merged.Count == 0;
			DivergedEmptyText.IsVisible = diverged.Count == 0;
			StaleDeleteButton.IsVisible = local.Count > 0;
			MergedDeleteButton.IsVisible = merged.Count > 0;
			UpdateDeleteButton(StaleDeleteButton, local);
			UpdateDeleteButton(MergedDeleteButton, merged);
		}

		// ============================ 删除选中分支 ============================

		private void StaleDeleteButton_Click(object sender, RoutedEventArgs e)
		{
			DeleteSelectedBranches(StaleBranchList.ItemsSource as ObservableCollection<BranchHealthItemViewModel>);
		}

		private void MergedDeleteButton_Click(object sender, RoutedEventArgs e)
		{
			DeleteSelectedBranches(MergedBranchList.ItemsSource as ObservableCollection<BranchHealthItemViewModel>);
		}

		/// <summary>批量删除勾选分支。照抄 RemoveLocalBranchWindow.OnSubmit 的安全链路：
		/// AddUndoable（操作前抓快照，Ctrl+Z 可撤销）+ RemoveLocalBranchGitCommand（branch -D）。</summary>
		private void DeleteSelectedBranches([Null] ObservableCollection<BranchHealthItemViewModel> items)
		{
			if (items == null || items.Count == 0)
			{
				return;
			}
			List<BranchHealthItemViewModel> selected = new List<BranchHealthItemViewModel>();
			foreach (BranchHealthItemViewModel item in items)
			{
				if (item.CanDelete && item.IsChecked)
				{
					selected.Add(item);
				}
			}
			if (selected.Count == 0)
			{
				return;
			}
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			GitModule gitModule = _gitModule;
			if (repositoryUserControl == null || gitModule == null)
			{
				return;
			}
			string[] branchNames = selected.Select((BranchHealthItemViewModel x) => x.Name).ToArray();
			// 与 RemoveLocalBranchWindow.OnSubmit 同款保护：受保护分支需二次确认才允许删除
			Window ownerWindow = (TopLevel.GetTopLevel(this) as Window) ?? MainWindow.Instance;
			// 二次确认（2026-09-30，"批量删除选中分支无确认太危险"）：删除前弹确认窗列出
			// 将删除的分支名（超 15 个截断省略）。owner 显式挂当前顶层窗口——ForkPlusDialogWindow
			// 构造默认把 owner 登记为 MainWindow，关闭时主窗口会压到健康窗口上面（同 Reflog
			// 跳转确认窗 2026-09-30 修复）。
			const int maxListedBranches = 15;
			string listedNames = string.Join(", ", branchNames.Take(maxListedBranches))
				+ (branchNames.Length > maxListedBranches ? ", …" : "");
			string confirmMessage = string.Format(
				CultureInfo.CurrentUICulture,
				Translate("Delete {0} selected branches?\n\n{1}"),
				selected.Count,
				listedNames);
			if (ForkPlusSettings.Default.UndoRedoEnabled)
				confirmMessage += "\n\n" + Translate("Ctrl+Z restores local branch tips only. It cannot restore worktrees, remotes or branch settings.");
			ForkPlus.UI.Dialogs.MessageBoxWindow confirmDialog = new ForkPlus.UI.Dialogs.MessageBoxWindow(
				Translate("Delete Branches"),
				confirmMessage,
				Translate("Delete"),
				Translate("Cancel"),
				showCancelButton: true,
				620.0);
			confirmDialog.SetOwnerCompat(ownerWindow);
			if (!confirmDialog.ShowDialog().GetValueOrDefault())
			{
				return;
			}
			if (!ForkPlus.UI.Dialogs.ProtectedBranchConfirmWindow.Confirm(ownerWindow, gitModule.Settings.ProtectedBranches, branchNames))
			{
				return;
			}
			var expected = selected.ToDictionary(x => x.FullReference, x => x.Tip, StringComparer.Ordinal);
			string operationName = string.Format(CultureInfo.CurrentUICulture, Translate("Delete {0} branches"), selected.Count);
			repositoryUserControl.AddBranchDeletion(operationName, (monitor, record) =>
			{
				// Even with Undo disabled Git can remove a subset before returning an error.
				// Only remove the rows that actually disappeared.
				IReadOnlyDictionary<string, string> removed = null;
				var result = new RemoveLocalBranchGitCommand().Execute(gitModule, branchNames, monitor, tips =>
				{
					removed = tips;
					record?.Invoke(tips);
				}, expected);
				Dispatcher.Post(delegate
				{
					if (gitModule != _gitModule || gitModule != repositoryUserControl.GitModule || !IsVisible) return;
					if (removed != null)
						RefreshAfterBranchDeletion(selected.Where(x => removed.ContainsKey(x.FullReference)).ToList());
					if (!result.Succeeded && !monitor.IsCanceled)
						new ForkPlus.UI.Dialogs.ErrorWindow(repositoryUserControl, result.Error).ShowDialog();
				});
				return result;
			}, JobFlags.SaveToLog);
		}

		/// <summary>删除成功后三区联动刷新（2026-09-30，"一个分区删掉了另一个还在"）：
		/// 陈旧区含全部本地分支，与已合并/分叉天然重叠——同名分支在多个分区同时存在，只清
		/// 当前分区会"这边删了那边还在"。此处按 FullReference 从三区集合同步移除，并同步
		/// 概览关注项计数、空态文案与删除按钮可见性（与 RenderHealthData 同规则）。
		/// 不走 ShowHealth 整体重算：删除后 RepositoryData 快照由仓库监听异步刷新，
		/// 立即重算会读到旧引用反而把已删分支渲染回来；窗口重开时 ShowHealth 自然全量重算。</summary>
		private void RefreshAfterBranchDeletion(List<BranchHealthItemViewModel> deleted)
		{
			HashSet<string> deletedRefs = new HashSet<string>(
				deleted.Select((BranchHealthItemViewModel x) => x.FullReference), StringComparer.Ordinal);
			ObservableCollection<BranchHealthItemViewModel> stale = StaleBranchList.ItemsSource as ObservableCollection<BranchHealthItemViewModel>;
			ObservableCollection<BranchHealthItemViewModel> merged = MergedBranchList.ItemsSource as ObservableCollection<BranchHealthItemViewModel>;
			ObservableCollection<BranchHealthItemViewModel> diverged = DivergedBranchList.ItemsSource as ObservableCollection<BranchHealthItemViewModel>;
			RemoveDeletedItems(stale, deletedRefs);
			RemoveDeletedItems(merged, deletedRefs);
			RemoveDeletedItems(diverged, deletedRefs);
			UpdateBranchSummary(stale, merged, diverged);
		}

		/// <summary>从分区集合移除已删除的引用（倒序遍历防索引位移）。</summary>
		private static void RemoveDeletedItems([Null] ObservableCollection<BranchHealthItemViewModel> items, HashSet<string> deletedRefs)
		{
			if (items == null)
			{
				return;
			}
			for (int i = items.Count - 1; i >= 0; i--)
			{
				if (deletedRefs.Contains(items[i].FullReference))
				{
					items.RemoveAt(i);
				}
			}
		}

		// ============================ 大文件右键菜单 ============================

		private void BigBlobCopyPath_Click(object sender, RoutedEventArgs e)
		{
			BigBlobItemViewModel item = ResolveBigBlobItem(sender);
			if (item != null)
			{
				ForkPlus.Services.ServiceLocator.Clipboard.SetText(item.Path);
			}
		}

		private void BigBlobViewHistory_Click(object sender, RoutedEventArgs e)
		{
			BigBlobItemViewModel item = ResolveBigBlobItem(sender);
			if (item?.HasPath == true && _repositoryUserControl != null)
			{
				// 与 CommitUserControl 右键菜单同款打开方式（Commands 是 RepositoryUserControl 的静态字段）
				RepositoryUserControl.Commands.ShowFileHistoryWindow.Execute(
					_repositoryUserControl,
					new ForkPlus.UI.Commands.ShowFileHistoryWindowCommand.Mode.File(item.Path),
					null);
			}
		}

		[Null]
		private static BigBlobItemViewModel ResolveBigBlobItem(object sender)
		{
			if (sender is MenuItem menuItem)
			{
				if (menuItem.DataContext is BigBlobItemViewModel direct)
				{
					return direct;
				}
				if (menuItem.Parent is ContextMenu contextMenu && contextMenu.PlacementTarget?.DataContext is BigBlobItemViewModel viaTarget)
				{
					return viaTarget;
				}
			}
			return null;
		}

		private static string ReadableSize(long bytes) => bytes < 1024 ? bytes + " B" : FileHelper.GetReadableFileSize(bytes, addSizeInBytes: false);

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
