using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Interaction;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class RemoveLocalBranchWindow : ForkPlusDialogWindow
	{
		public class RemoveLocalBranchItem : INotifyPropertyChanged
		{
			private bool _upstreamVisibility;

			public string BranchName { get; }

			[Null]
			public string UpstreamName { get; }

			[Null]
			public string RemoteName { get; }

			[Null]
			public global::Avalonia.Media.IImage RemoteIcon { get; }

			// WS2.1 安全预览徽标：null 表示未计算/失败，徽标隐藏。
			[Null]
			public string SafetyText { get; }

			[Null]
			public global::Avalonia.Media.IBrush SafetyBrush { get; }

			public string UniqueCommitsHeaderText => Translate("Unique commits on this branch");

			public bool UpstreamVisibility
			{
				get
				{
					return _upstreamVisibility;
				}
				set
				{
					if (_upstreamVisibility != value)
					{
						_upstreamVisibility = value;
						this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("UpstreamVisibility"));
					}
				}
			}

			public event PropertyChangedEventHandler PropertyChanged;

			public RemoveLocalBranchItem(LocalBranch localBranch, [Null] RemoteBranch remoteBranch, Remote remote, bool showUpstream, [Null] string safetyText, [Null] global::Avalonia.Media.IBrush safetyBrush)
			{
				BranchName = localBranch.Name;
				UpstreamName = remoteBranch?.Name;
				RemoteName = remote?.Name;
				RemoteIcon = remote?.Icon;
				SafetyText = safetyText;
				SafetyBrush = safetyBrush;
				RefreshUpstreamVisibility(showUpstream);
			}

			public void RefreshUpstreamVisibility(bool showUpstream)
			{
				UpstreamVisibility = ((!showUpstream) ? false : true);
			}
		}

		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly LocalBranch[] _branchesToRemove;

		private readonly RemoteBranch[] _remoteBranches;

		private readonly RepositoryRemotes _remotes;

		private readonly RepositoryReferences _references;

		private RemoveLocalBranchItem[] _branchesSource = new RemoveLocalBranchItem[0];

		private readonly Worktree? _worktreeToRemove;

		protected override string GetCommandPreview()
		{
			if (_branchesToRemove == null || _branchesToRemove.Length == 0)
			{
				return null;
			}
			// 与 RemoveLocalBranchGitCommand 实际执行的 --delete --force 一致。
			var parts = new List<string> { "git", "branch", "-D" };
			foreach (LocalBranch b in _branchesToRemove)
			{
				parts.Add(b.Name);
			}
			string command = string.Join(" ", parts);
			if (DeleteWorktreeCheckBox.IsChecked == true && _worktreeToRemove is Worktree worktree)
			{
				string path = worktree.Path.Contains(' ') ? worktree.Path.Quotify() : worktree.Path;
				command = "git worktree remove " + path + "\n" + command;
			}
			if (DeleteRemoteBranchCheckBox.IsChecked.GetValueOrDefault())
			{
				foreach (LocalBranch b in _branchesToRemove)
				{
					RemoteBranch upstream = FindUpstream(b, _remoteBranches);
					Remote remote = GetRemote(upstream, _remotes);
					if (upstream != null && remote != null)
					{
						command += "\ngit push " + remote.Name + " --delete " + upstream.ShortName;
					}
				}
			}
			return command;
		}

		public RemoveLocalBranchWindow(RepositoryUserControl repositoryUserControl, RepositoryReferences references, LocalBranch[] branchesToRemove, RepositoryRemotes remotes, Worktree? worktreeToRemove = null)
		{
			InitializeComponent();
			_repositoryUserControl = repositoryUserControl;
			_branchesToRemove = branchesToRemove;
			_references = references;
			_remotes = remotes;
			_remoteBranches = references.RemoteBranches;
			_worktreeToRemove = worktreeToRemove;
			if (_branchesToRemove.Length == 1)
			{
				base.SizeToContent = global::Avalonia.Controls.SizeToContent.Height;
				base.DialogTitle = Translate("Delete Branch");
				base.DialogDescription = Translate("Delete local branch from your repository");
				StartPointTextBlock.Text = Translate("Branch:");
				base.SubmitButtonTitle = Translate("Delete");
				LocalBranch localBranch = branchesToRemove.FirstItem();
				BranchesContainer.Collapse();
				GitPointView.Show();
				GitPointView.Value = localBranch;
				RemoteBranch remoteBranch = FindUpstream(localBranch, _remoteBranches);
				if (remoteBranch != null)
				{
					DeleteRemoteBranchCheckBox.Content = Translate("Also delete remote branch");
					DeleteRemoteBranchCheckBox.IsEnabled = true;
					DeleteRemoteBranchCheckBoxUpstream.Show();
					DeleteRemoteBranchCheckBoxUpstreamIcon.Show();
					DeleteRemoteBranchCheckBoxUpstream.Text = remoteBranch.Name ?? "";
					DeleteRemoteBranchCheckBoxUpstreamIcon.Source = GetRemote(remoteBranch, _remotes)?.Icon;
				}
				else
				{
					DeleteRemoteBranchCheckBox.Content = Translate("Also delete corresponding remote branch");
					DeleteRemoteBranchCheckBox.IsEnabled = false;
					DeleteRemoteBranchCheckBoxUpstream.Collapse();
					DeleteRemoteBranchCheckBoxUpstreamIcon.Collapse();
				}
				if (_worktreeToRemove.HasValue)
				{
					DeleteWorktreeContainer.Show();
					DeleteWorktreeLabel.Text = _worktreeToRemove.Value.FriendlyName;
				}
				else
				{
					DeleteWorktreeContainer.Collapse();
				}
			}
			else
			{
				base.Height = 530.0;
				base.MinHeight = 420.0;
				ResizeMode = ResizeMode.CanResizeWithGrip;
				base.DialogTitle = Translate("Delete Branches");
				base.DialogDescription = Translate("Delete local branches from your repository");
				StartPointTextBlock.Text = Translate("Branches:");
				DeleteRemoteBranchCheckBox.Content = Translate("Also delete corresponding remote branches");
				base.SubmitButtonTitle = PreferencesLocalization.FormatCurrent("Delete {0} branches", _branchesToRemove.Length);
				GitPointView.Collapse();
				DeleteRemoteBranchCheckBox.IsEnabled = AtLeastOneBranchHasUpstream(_branchesToRemove, _remoteBranches);
				BranchesContainer.Show();
				SetRows(null, null);
			}
			BranchSafetyExpander.Expanded += Preview_Expanded;
			Opened += (_, _) => CheckSelection();
			Closed += (_, _) => StopCheck();
			UndoHintTextBlock.Text = Translate("Ctrl+Z restores local branch tips only. It cannot restore worktrees, remotes or branch settings.");
			UndoHintTextBlock.IsVisible = ForkPlusSettings.Default.UndoRedoEnabled;
			// InitializeComponent 期间 AddCommandPreview 已执行，但此时 _branchesToRemove 尚未赋值，
			// 导致首次 RefreshCommandPreview 返回 null 折叠了预览。此处补刷一次以显示默认命令。
			RefreshCommandPreview();
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			GitModule gitModule = _repositoryUserControl.GitModule;
			LocalBranch[] branchesToRemove = _branchesToRemove;
			RemoteBranch[] remoteBranches = _remoteBranches;
			RepositoryRemotes remotes = _remotes;
			bool removeUpstreams = DeleteRemoteBranchCheckBox.IsChecked.GetValueOrDefault();
			List<string> pinned = new List<string>(_references.PinnedReferences);
			List<string> filtered = new List<string>(_references.FilterReferences);
			// WS2.4：待删分支含受保护分支 → 提交前拦截（DisableEditableControls 之前，
			// 取消时窗口控件保持可用，用户可关窗或改选）。
			if (gitModule != null && !ProtectedBranchConfirmWindow.Confirm(this, gitModule.Settings.ProtectedBranches, branchesToRemove.Map((LocalBranch x) => x.Name)))
			{
				return;
			}
			DisableEditableControls();
			// v3.4.1：状态栏标题国际化（之前是硬编码英文）
		string name = ((branchesToRemove.Length > 1)
			? string.Format(Translate("Delete {0} branches"), branchesToRemove.Length)
			: string.Format(Translate("Delete '{0}'"), branchesToRemove[0].Name));
			var expected = branchesToRemove.ToDictionary(b => b.FullReference, b => b.Sha.ToString(), StringComparer.Ordinal);
			bool removeWorktree = DeleteWorktreeCheckBox.IsChecked.GetValueOrDefault();
			Worktree? worktreeToRemove = _worktreeToRemove;
			_repositoryUserControl.AddBranchDeletion(name, (monitor, record) =>
			{
				GitCommandResult finalResult = GitCommandResult.Success();
				if (removeWorktree && worktreeToRemove.HasValue)
				{
					Worktree valueOrDefault = worktreeToRemove.GetValueOrDefault();
					base.Dispatcher.Post(delegate
					{
						SetStatus(ForkPlusDialogStatus.InProgress, Translate("Deleting worktree..."));
					});
					GitCommandResult removeWorktreeResult = RemoveLocalBranchGitCommand.ValidateWorktree(gitModule, expected, valueOrDefault.Path);
					if (removeWorktreeResult.Succeeded)
						removeWorktreeResult = new RemoveWorktreeGitCommand().Execute(gitModule, valueOrDefault.Path, monitor);
					if (!removeWorktreeResult.Succeeded)
					{
						finalResult = removeWorktreeResult;
						base.Dispatcher.Post(delegate
						{
							Close(removeWorktreeResult);
						});
						return finalResult;
					}
					base.Dispatcher.Post(delegate
					{
						MainWindow.Instance.TabManager.CloseTab(worktreeToRemove.Value.Path);
					});
				}
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, Translate("Deleting..."));
				});
				GitCommandResult removeLocalBranchResult = new RemoveLocalBranchGitCommand().Execute(gitModule, branchesToRemove.Map((LocalBranch x) => x.Name), monitor, record, expected);
				if (!removeLocalBranchResult.Succeeded)
				{
					finalResult = removeLocalBranchResult;
					base.Dispatcher.Post(delegate
					{
						Close(removeLocalBranchResult);
					});
				}
				else
				{
					LocalBranch[] array = branchesToRemove;
					foreach (LocalBranch localBranch in array)
					{
						pinned.Remove(localBranch.FullReference);
						filtered.Remove(localBranch.FullReference);
					}
					if (removeUpstreams)
					{
						RemoteBranch[] array2 = branchesToRemove.CompactMap((LocalBranch x) => x.UpstreamFullReference).CompactMap((string x) => IReadOnlyListExtensions.FirstItem(remoteBranches, (RemoteBranch y) => y.FullReference == x)).DistinctBy(b => b.FullReference).ToArray();
						if (array2.Length != 0)
						{
							Dictionary<string, RemoteBranch[]> dictionary = (from x in array2
								group x by x.Remote).ToDictionary((IGrouping<string, RemoteBranch> x) => x.Key, (IGrouping<string, RemoteBranch> x) => x.ToArray());
							GitCommandResult removeRemoteBranchesResult = GitCommandResult.Success();
							foreach (KeyValuePair<string, RemoteBranch[]> group in dictionary)
							{
								Remote remote = IReadOnlyListExtensions.FirstItem(remotes.Items, (Remote x) => x.Name == group.Key);
								if (remote != null)
								{
									string title = ((group.Value.Length > 1) ? string.Format(Translate("Deleting {0} remote branches..."), group.Value.Length) : string.Format(Translate("Deleting '{0}'..."), group.Value[0].Name));
									base.Dispatcher.Post(delegate
									{
										SetStatus(ForkPlusDialogStatus.InProgress, title);
									});
									GitCommandResult gitCommandResult = new RemoveMultipleRemoteBranchesGitCommand().Execute(gitModule, group.Value, remote, monitor);
									if (!gitCommandResult.Succeeded)
									{
										removeRemoteBranchesResult = gitCommandResult;
									}
									else
									{
										RemoteBranch[] value = group.Value;
										foreach (RemoteBranch remoteBranch in value)
										{
											pinned.Remove(remoteBranch.FullReference);
											filtered.Remove(remoteBranch.FullReference);
										}
									}
								}
							}
							if (!removeRemoteBranchesResult.Succeeded)
							{
								finalResult = removeRemoteBranchesResult;
								base.Dispatcher.Post(delegate
								{
									Close(removeRemoteBranchesResult);
								});
								return finalResult;
							}
						}
					}
					gitModule.Settings.PinnedReferences = pinned.ToArray();
					gitModule.Settings.FilterReferences = filtered.ToArray();
					gitModule.Settings.Save();
					base.Dispatcher.Post(delegate
					{
						Close(GitCommandResult.Success());
					});
				}
				return finalResult;
			}, JobFlags.SaveToLog);
		}

		private CancellationTokenSource _check;
		private bool _checked;
		private string[] _removedRemotes;
		protected override bool IsSubmitAllowed => _checked && base.IsSubmitAllowed;

		private void SetRows(HashSet<string> merged, string baseRef)
		{
			_branchesSource = _branchesToRemove.Select(branch =>
			{
				var remote = FindUpstream(branch, _remoteBranches);
				bool safe = merged?.Contains(branch.FullReference) == true;
				return new RemoveLocalBranchItem(branch, remote, GetRemote(remote, _remotes),
					DeleteRemoteBranchCheckBox.IsChecked == true, merged == null ? null : safe ?
						PreferencesLocalization.FormatCurrent("Merged into {0}", baseRef) : Translate("Not merged"),
					safe ? global::ForkPlus.UI.Theme.FindBrush("WorkspacePositive") : global::ForkPlus.UI.Theme.SecondaryLabelBrush);
			}).ToArray();
			BranchesItemsControl.ItemsSource = _branchesSource;
		}

		private void StopCheck()
		{
			_check?.Cancel();
			_check?.Dispose();
			_check = null;
		}

		// Constant number of Git reads before batch confirmation. Load individual details on demand.
		private async void CheckSelection()
		{
			StopCheck();
			var request = _check = new CancellationTokenSource();
			var token = request.Token;
			_checked = false;
			UpdateSubmitButton();
			BranchSafetyStatusTextBlock.Text = Translate("Loading...");
			BranchSafetyStatusTextBlock.Show();
			BranchSafetyExpander.IsExpanded = false;
			BranchSafetyExpander.Collapse();
			BranchSafetyUniqueCommitsTextBlock.Text = "";
			var module = _repositoryUserControl.GitModule;
			string baseRef = module.Settings.LeanBranchingMainBranch;
			if (string.IsNullOrWhiteSpace(baseRef)) baseRef = "HEAD";
			var names = _branchesToRemove.Select(b => b.FullReference).ToArray();
			var removed = _removedRemotes = DeleteRemoteBranchCheckBox.IsChecked == true ?
				_branchesToRemove.Select(b => FindUpstream(b, _remoteBranches)?.FullReference).OfType<string>().ToArray() : [];
			try
			{
				var merged = new HashSet<string>(StringComparer.Ordinal);
				var query = new GitCommand("for-each-ref", "--merged=" + GetMergedBranchesGitCommand.ResolveBase(baseRef),
					"--format=%(refname)", "refs/heads/");
				var (available, unique, unpushed) = await Task.Run(async () =>
				{
					bool ok = await WorkspaceScanner.ReadAsync(module.Path, query, line => merged.Add(line.ToString()), token, legacyLines: true) == 0;
					int count = (await GetBranchUniqueCommitsGitCommand.SelectionAsync(module.Path, names, removed, false, token)).Count;
					int? pending = names.Length == 1 && !merged.Contains(names[0])
						? await UnpushedAsync(module.Path, _branchesToRemove[0], token) : null;
					return (ok, count, pending);
				}, token);
				if (_check != request) return;
				if (names.Length > 1) SetRows(available ? merged : null, baseRef);
				var labels = new List<string>();
				if (!available) labels.Add(Translate("Status unavailable"));
				else if (names.Length == 1) labels.Add(merged.Contains(names[0]) ?
					PreferencesLocalization.FormatCurrent("Merged into {0}", baseRef) : Translate("Not merged"));
				if (unpushed > 0) labels.Add(PreferencesLocalization.FormatCurrent("Unpushed commits: {0}", unpushed));
				labels.Add(PreferencesLocalization.FormatCurrent(names.Length == 1 ? "Unique commits: {0}" :
					"Commits unique to selection: {0}", unique));
				BranchSafetyStatusTextBlock.Text = string.Join("  ·  ", labels);
				BranchSafetyStatusTextBlock.Foreground = unique > 0 ? global::ForkPlus.UI.Theme.FindBrush("WorkspaceNegative") : global::ForkPlus.UI.Theme.SecondaryLabelBrush;
				BranchSafetyExpanderHeaderTextBlock.Text = Translate(names.Length == 1 ? "Unique commits on this branch" : "Unique commits in selection");
				BranchSafetyExpander.IsVisible = unique > 0;
				_checked = true;
				UpdateSubmitButton();
			}
			catch (Exception)
			{
				if (_check == request) BranchSafetyStatusTextBlock.Text = Translate("Status unavailable");
			}
		}

		private static async Task<int?> UnpushedAsync(string path, LocalBranch branch, CancellationToken token)
		{
			var command = string.IsNullOrWhiteSpace(branch.UpstreamFullReference)
				? new GitCommand("rev-list", "--count", branch.FullReference, "--not", "--remotes", "--")
				: new GitCommand("rev-list", "--count", branch.UpstreamFullReference + ".." + branch.FullReference, "--");
			int count = 0;
			return await WorkspaceScanner.ReadAsync(path, command, line => count = int.Parse(line), token, legacyLines: true) == 0 ? count : null;
		}

		private async void Preview_Expanded(object sender, RoutedEventArgs e)
		{
			if (!_checked || _check == null || sender is not Expander expander) return;
			var request = _check;
			var text = expander == BranchSafetyExpander ? BranchSafetyUniqueCommitsTextBlock : expander.Content as TextBlock;
			if (text == null || !string.IsNullOrEmpty(text.Text)) return;
			text.Text = Translate("Loading...");
			var path = _repositoryUserControl.GitModule.Path;
			try
			{
				var branch = expander.DataContext is RemoveLocalBranchItem item ?
					_branchesToRemove.First(b => b.Name == item.BranchName) : null;
				string[] names = branch == null ? _branchesToRemove.Select(b => b.FullReference).ToArray() : [branch.FullReference];
				var result = await GetBranchUniqueCommitsGitCommand.SelectionAsync(path, names, _removedRemotes, true, request.Token);
				var count = branch == null ? null : await UnpushedAsync(path, branch, request.Token);
				if (_check == request) text.Text = (count.HasValue ? PreferencesLocalization.FormatCurrent("Unpushed commits: {0}", count) + "\n" : "") +
					(result.Count == 0 ? PreferencesLocalization.FormatCurrent("Unique commits: {0}", 0) : result.Preview);
			}
			catch (Exception) { if (_check == request) text.Text = Translate("Status unavailable"); }
		}

		private void DeleteRemoteBranchCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (DeleteRemoteBranchCheckBox.IsChecked.GetValueOrDefault())
			{
				RefreshBranchesUpstreamVisibility(showUpstream: true);
				WarningImage.Show();
			}
			else
			{
				RefreshBranchesUpstreamVisibility(showUpstream: false);
				WarningImage.Collapse();
			}
			RefreshCommandPreview();
			if (IsVisible && _branchesToRemove != null) CheckSelection();
		}

		private void DeleteWorktreeCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (DeleteWorktreeCheckBox.IsChecked.GetValueOrDefault())
			{
				WorktreeWarningImage.Show();
				DialogDescription = Translate("Commit or stash changes first. Git may delete ignored files.");
			}
			else
			{
				WorktreeWarningImage.Collapse();
				DialogDescription = Translate("Delete local branch from your repository");
			}
			RefreshCommandPreview();
		}

		private void RefreshBranchesUpstreamVisibility(bool showUpstream)
		{
			RemoveLocalBranchItem[] branchesSource = _branchesSource;
			for (int i = 0; i < branchesSource.Length; i++)
			{
				branchesSource[i].RefreshUpstreamVisibility(showUpstream);
			}
		}

		private static bool AtLeastOneBranchHasUpstream(LocalBranch[] localBranches, RemoteBranch[] remoteBranches)
		{
			return localBranches.AnyItem((LocalBranch x) => FindUpstream(x, remoteBranches) != null);
		}

		[Null]
		private static RemoteBranch FindUpstream(LocalBranch localBranch, RemoteBranch[] remoteBranches)
		{
			string upstream = localBranch.UpstreamFullReference;
			if (upstream == null)
			{
				return null;
			}
			return IReadOnlyListExtensions.FirstItem(remoteBranches, (RemoteBranch x) => x.FullReference == upstream);
		}

		[Null]
		private static Remote GetRemote([Null] RemoteBranch remoteBranch, RepositoryRemotes remotes)
		{
			return IReadOnlyListExtensions.FirstItem(remotes.Items, (Remote x) => x.Name == remoteBranch?.Remote);
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
