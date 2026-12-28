using System;
using System.Collections.Generic;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class PushWindow : ForkPlusDialogWindow
	{
		public class RemoteItem : INotifyPropertyChanged
		{
			public RemoteItemType ItemType { get; private set; }

			public string Title { get; private set; }

			[Null]
			public Remote Remote { get; private set; }

			public string Name => Remote?.Name;

			public global::Avalonia.Media.IImage RemoteIcon => Remote?.Icon;

			public bool IconVisibility
			{
				get
				{
					if (Remote == null)
					{
						return false;
					}
					return true;
				}
			}

			public event PropertyChangedEventHandler PropertyChanged;

			public static RemoteItem CreateRemoteItem(Remote remote)
			{
				return new RemoteItem(remote.Name, RemoteItemType.Remote, remote);
			}

			public static RemoteItem CreateAddExistingRemoteItem()
			{
				return new RemoteItem(PushWindow.Translate("Add Remote..."), RemoteItemType.AddExistingRemote);
			}

			private RemoteItem(string title, RemoteItemType type, [Null] Remote remote = null)
			{
				Title = title;
				ItemType = type;
				Remote = remote;
			}
		}

		public enum RemoteItemType
		{
			Remote,
			AddExistingRemote
		}

		public class RemoteBranchItem : INotifyPropertyChanged
		{
			public RemoteBranchItemType ItemType { get; private set; }

			public RemoteBranch RemoteBranch { get; private set; }

			public bool IconVisibility { get; private set; }

			public string Title { get; private set; }

			public string ShortName { get; private set; }

			public event PropertyChangedEventHandler PropertyChanged;

			public static RemoteBranchItem CreateRemoteBranchItem(RemoteBranch remoteBranch)
			{
				return new RemoteBranchItem(remoteBranch.Name, RemoteBranchItemType.Branch, remoteBranch, showIcon: true);
			}

			public static RemoteBranchItem CreateCustomItem(string title, RemoteBranch remoteBranch = null, bool showIcon = false)
			{
				return new RemoteBranchItem(title, RemoteBranchItemType.Custom, remoteBranch, showIcon);
			}

			public static RemoteBranchItem CreateSeparator()
			{
				return new RemoteBranchItem("", RemoteBranchItemType.Separator);
			}

			public static RemoteBranchItem CreateAddCustomItem()
			{
				return new RemoteBranchItem(PushWindow.Translate("Custom..."), RemoteBranchItemType.AddCustom);
			}

			private RemoteBranchItem(string title, RemoteBranchItemType type, [Null] RemoteBranch remoteBranch = null, bool showIcon = false)
			{
				Title = title;
				ShortName = remoteBranch?.ShortName ?? Title;
				ItemType = type;
				RemoteBranch = remoteBranch;
				IconVisibility = ((!showIcon) ? false : true);
			}
		}

		public enum RemoteBranchItemType
		{
			Branch,
			Separator,
			Custom,
			AddCustom
		}

		private readonly RepositoryUserControl _repositoryUserControl;

		[Null]
		private readonly Remote _remoteToSelect;

		[Null]
		private readonly LocalBranch _localBranchToSelect;

		private LocalBranch[] _localBranches;

		private Remote[] _remotes;

		private RemoteBranch[] _allRemoteBranches;

		[Null]
		private string _customRefspec;

		private bool _stopRefresh;

		// v3.12.0：当前选中分支相对上游的未推送提交（新→旧）。null 表示不可用（无上游/未加载/查询失败）。
		[Null]
		private GetUnpushedCommitsGitCommand.UnpushedCommit[] _unpushedCommits;

		// v3.13.0（WS2.2）：强推覆盖预览。当前选中分支→目标远程分支的远程独有提交
		// （<localSha>..<remoteSha>，这些提交会被 force 覆盖丢失）。null 表示不可用
		// （无目标远程分支/未加载/查询失败）。
		[Null]
		private GetCommitsBetweenGitCommand.CommitsBetweenResult _remoteOnlyCommits;

		private RemoteItem[] RemoteItems { get; set; }

		[Null]
		private Remote SelectedRemote => (RemotesComboBox.SelectedItem as RemoteItem)?.Remote;

		protected override bool IsSubmitAllowed
	{
		get
		{
			if (!(LocalBranchesComboBox.SelectedItem is LocalBranch) || SelectedRemote == null)
			{
				return false;
			}
			return base.IsSubmitAllowed;
		}
	}

	protected override string OperationWarning => ForcePushCheckBox.IsChecked == true
			? Translate("Force push can replace remote commits. Check the remote branch before pushing.") : null;

	protected override string GetCommandPreview()
	{
		Remote remote = SelectedRemote;
		if (remote == null || !(LocalBranchesComboBox.SelectedItem is LocalBranch localBranch))
		{
			return null;
		}
		RemoteBranch remoteBranch = (RemoteBranchesComboBox.SelectedItem as RemoteBranchItem)?.RemoteBranch;
		bool pushAllTags = AllTagsCheckBox.IsChecked.GetValueOrDefault();
		bool force = ForcePushCheckBox.IsChecked.GetValueOrDefault();
		bool track = false;
		if (localBranch.UpstreamFullReference == null)
		{
			track = CreateTrackingReferenceCheckBox.IsChecked.GetValueOrDefault(true);
		}
		System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string> { "git", "push" };
		if (force) { parts.Add("--force-with-lease"); }
		if (pushAllTags) { parts.Add("--tags"); }
		if (track) { parts.Add("--set-upstream"); }
		parts.Add(remote.Name);
		if (remoteBranch != null)
		{
			string dst = (remoteBranch.Remote == remote.Name) ? ("refs/heads/" + remoteBranch.ShortName) : ("refs/heads/" + localBranch.Name);
			parts.Add(localBranch.FullReference + ":" + dst);
		}
		else if (_customRefspec != null)
		{
			parts.Add(localBranch.FullReference + ":" + _customRefspec);
		}
		else
		{
			parts.Add(localBranch.FullReference);
		}
		// v3.12.0：勾选 Squash 时，预览中前置展示 reset --soft + commit 两条命令
		System.Collections.Generic.List<string> fullCommands = new System.Collections.Generic.List<string>();
		if (IsSquashRequested(localBranch, out RemoteBranch squashUpstream))
		{
			fullCommands.Add("git reset --soft " + squashUpstream.Sha.ToAbbreviatedString());
			string previewMessage = SquashMessageTextBox.Text;
			if (string.IsNullOrWhiteSpace(previewMessage))
			{
				previewMessage = GenerateSquashCommitMessage(_unpushedCommits);
			}
			fullCommands.Add("git commit -m \"" + FirstCommitMessageLine(previewMessage).Replace("\"", "'") + "\"");
		}
		fullCommands.Add(string.Join(" ", parts));
		return string.Join(" && ", fullCommands);
	}

		public PushWindow(RepositoryUserControl repositoryUserControl, [Null] Remote remote = null, [Null] LocalBranch localBranch = null)
		{
			_repositoryUserControl = repositoryUserControl;
			_remoteToSelect = remote;
			_localBranchToSelect = localBranch;
			_customRefspec = null;
			InitializeComponent();
			ForcePushPreviewSection.RepositoryUserControl = _repositoryUserControl;
			// 注意：此处不能调用 PreferencesLocalization.Apply——基类 ForkPlusDialogWindow
			// 在 Loaded 时已自动本地化。构造函数里 RefreshUnpushedCommits() 会同步/异步
			// 改写 SquashCheckBox.Content（"Squash {N} unpushed commits" 带数量变体），
			// 构造期先 Apply 会把 XAML 默认文本缓存为 Original，Loaded 时基类的二次
			// Apply 将从缓存恢复，覆盖带数量的文案。
			base.DialogTitle = Translate("Push");
			base.DialogDescription = Translate("Push your local changes to remote repository");
			base.SubmitButtonTitle = Translate("Push");
			AllTagsCheckBox.IsChecked = ForkPlusSettings.Default.Push_PushAllTags;
			global::Avalonia.Controls.ToolTip.SetTip(ForcePushWarningImage,Translate("Overwrite the remote branch even if it's not an ancestor of the local branch.\n- Force push is required for rebase of already published branch.\n- Blindly using force push can be dangerous as you can overwrite other users' commits.\n- Fork always uses --force-with-lease which protects from race conditions."));
			Refresh();
		RefreshUnpushedCommits();
		CheckSubmodules();
		UpdateSubmitButton();
	}

		protected override void OnSubmit()
		{
			Remote remote = SelectedRemote;
			if (remote == null)
			{
				return;
			}
			object selectedItem = LocalBranchesComboBox.SelectedItem;
			LocalBranch localBranch = selectedItem as LocalBranch;
			if (localBranch == null)
			{
				return;
			}
			RepositoryUserControl repositoryUserControl = _repositoryUserControl;
			GitModule gitModule = _repositoryUserControl.GitModule;
			RemoteBranch remoteBranch = (RemoteBranchesComboBox.SelectedItem as RemoteBranchItem)?.RemoteBranch;
			bool pushAllTags = AllTagsCheckBox.IsChecked.GetValueOrDefault();
			bool force = ForcePushCheckBox.IsChecked.GetValueOrDefault();
			bool track = false;
			string customRefspec = _customRefspec;
			ForkPlusSettings.Default.Push_PushAllTags = pushAllTags;
			// v3.12.0：推送前 Squash。仅在分支有上游且未推送提交 >= 2 时生效。
			bool squash = IsSquashRequested(localBranch, out RemoteBranch squashUpstream);
			string squashMessage = (squash ? SquashMessageTextBox.Text : null);
			Sha? squashHeadSha = (squash ? localBranch.Sha : null);
			Sha? squashUpstreamSha = (squash ? squashUpstream.Sha : null);
			if (_remotes.Length > 1)
			{
				gitModule.Settings.RecentRemote = remote.Name;
			}
			if (localBranch.UpstreamFullReference == null)
			{
				track = CreateTrackingReferenceCheckBox.IsChecked.GetValueOrDefault(true);
			}
			// WS2.4：强推且推送的本地分支受保护 → 提交前拦截（入队执行前弹确认，
			// 取消则直接返回，窗口保持打开、控件可用）。
			if (force && gitModule != null && !ProtectedBranchConfirmWindow.Confirm(this, gitModule.Settings.ProtectedBranches, new string[1] { localBranch.Name }))
			{
				return;
			}
			string jobTitle = (squash ? string.Format(Translate("Squash and push '{0}' to '{1}'"), localBranch.Name, remote.Name) : string.Format(Translate("Push '{0}' to '{1}'"), localBranch.Name, remote.Name));
			_repositoryUserControl.JobQueue.Add(jobTitle, delegate(JobMonitor monitor)
			{
				GitCommandResult pushResult;
				if (squash)
				{
					pushResult = SquashAndPush(gitModule, squashHeadSha, squashUpstreamSha, squashMessage, remote.Name, localBranch, remoteBranch, customRefspec, pushAllTags, force, track, monitor);
				}
				else
				{
					pushResult = new PushGitCommand().Execute(gitModule, remote.Name, localBranch, remoteBranch, customRefspec, pushAllTags, force, track, monitor);
				}
				base.Dispatcher.Post(delegate
				{
					if (!pushResult.Succeeded && !monitor.IsCanceled)
					{
						new ErrorWindow(repositoryUserControl, pushResult.Error).ShowDialog();
					}
					repositoryUserControl.InvalidateAndRefresh(SubDomain.Revisions | SubDomain.References);
				});
			});
			Close();
		}

		private void ForcePushCheckBox_Changed(object sender, RoutedEventArgs e)
	{
		if (ForcePushCheckBox.IsChecked.GetValueOrDefault())
		{
			ForcePushWarningImage.Show();
		}
		else
		{
			ForcePushWarningImage.Hide();
		}
		UpdateForcePushPreview();
		RefreshCommandPreview();
	}

	private void CheckBox_Changed(object sender, RoutedEventArgs e)
	{
		RefreshCommandPreview();
	}

	// v3.12.0：推送前 Squash 执行流程：soft reset 到上游 → 重新提交为一条 → 推送。
	// 提交前重新查询未推送提交，避免窗口打开期间新增提交导致信息遗漏；
	// 若实际未推送数 < 2（例如期间已推送），则跳过 Squash 直接推送。
	private GitCommandResult SquashAndPush(GitModule gitModule, Sha? headSha, Sha? upstreamSha, string message, string remote, LocalBranch localBranch, RemoteBranch remoteBranch, string customRefspec, bool pushAllTags, bool force, bool track, JobMonitor monitor)
	{
		if (!headSha.HasValue || !upstreamSha.HasValue)
		{
			return new PushGitCommand().Execute(gitModule, remote, localBranch, remoteBranch, customRefspec, pushAllTags, force, track, monitor);
		}
		GetUnpushedCommitsGitCommand.UnpushedCommit[] array = _unpushedCommits;
		GitCommandResult<GetUnpushedCommitsGitCommand.UnpushedCommit[]> gitCommandResult = new GetUnpushedCommitsGitCommand().Execute(gitModule, headSha.Value, upstreamSha.Value);
		if (gitCommandResult.Succeeded && gitCommandResult.Result.Length != 0)
		{
			array = gitCommandResult.Result;
		}
		if (array == null || array.Length < 2)
		{
			return new PushGitCommand().Execute(gitModule, remote, localBranch, remoteBranch, customRefspec, pushAllTags, force, track, monitor);
		}
		string text = ((!string.IsNullOrWhiteSpace(message)) ? message : GenerateSquashCommitMessage(array));
		GitCommandResult gitCommandResult2 = new ResetCurrentBranchToRevisionGitCommand().Execute(gitModule, upstreamSha.Value, BranchResetType.Soft, monitor);
		if (!gitCommandResult2.Succeeded)
		{
			return GitCommandResult.Failure(gitCommandResult2.Error);
		}
		GitCommandResult gitCommandResult3 = new CommitGitCommand().Execute(gitModule, text, false, false, monitor);
		if (!gitCommandResult3.Succeeded)
		{
			return GitCommandResult.Failure(gitCommandResult3.Error);
		}
		return new PushGitCommand().Execute(gitModule, remote, localBranch, remoteBranch, customRefspec, pushAllTags, force, track, monitor);
	}

	// v3.12.0：后台查询当前分支相对上游的未推送提交，完成后刷新 Squash 复选框状态。
	private void RefreshUnpushedCommits()
	{
		_unpushedCommits = null;
		SquashMessageTextBox.Text = "";
		UpdateSquashUi();
		LocalBranch localBranch = LocalBranchesComboBox.SelectedItem as LocalBranch;
		RemoteBranch upstream = FindUpstream(_allRemoteBranches, localBranch);
		if (localBranch == null || upstream == null)
		{
			return;
		}
		GitModule gitModule = _repositoryUserControl.GitModule;
		Sha headSha = localBranch.Sha;
		Sha upstreamSha = upstream.Sha;
		_repositoryUserControl.JobQueue.Add(Translate("Get unpushed commits"), delegate
		{
			GitCommandResult<GetUnpushedCommitsGitCommand.UnpushedCommit[]> result = new GetUnpushedCommitsGitCommand().Execute(gitModule, headSha, upstreamSha);
			base.Dispatcher.Post(delegate
			{
				if (LocalBranchesComboBox.SelectedItem == localBranch)
				{
					if (result.Succeeded)
					{
						_unpushedCommits = result.Result;
					}
					else
					{
						_unpushedCommits = null;
						Log.Error(result.Error.FriendlyDescription);
					}
					UpdateSquashUi();
				}
			});
		}, JobFlags.Hidden);
	}

	// v3.13.0（WS2.2）：后台查询当前选中分支→目标远程分支的远程独有提交（JobQueue 模式
	// 同 RefreshUnpushedCommits）。供强推覆盖预览（UpdateForcePushPreview）。
	// 默认选中项是 "default (origin/xxx)" 伪项（RemoteBranch=null，目标=分支 upstream），
	// 必须解析成真实远程分支，否则最常见的"按 upstream 推送"场景永不显示覆盖预览。
	private RemoteBranch GetRemoteBranchForOverwritePreview(LocalBranch localBranch)
	{
		RemoteBranchItem remoteBranchItem = RemoteBranchesComboBox.SelectedItem as RemoteBranchItem;
		if (remoteBranchItem == null || localBranch == null || _customRefspec != null)
		{
			return null;
		}
		return remoteBranchItem.RemoteBranch ?? ((remoteBranchItem.ItemType == RemoteBranchItemType.Custom) ? FindUpstream(_allRemoteBranches, localBranch) : null);
	}

	private void RefreshRemoteOnlyCommits()
	{
		_remoteOnlyCommits = null;
		UpdateForcePushPreview();
		LocalBranch localBranch = LocalBranchesComboBox.SelectedItem as LocalBranch;
		RemoteBranch remoteBranch = GetRemoteBranchForOverwritePreview(localBranch);
		GitModule gitModule = _repositoryUserControl?.GitModule;
		if (localBranch == null || remoteBranch == null || gitModule == null)
		{
			return;
		}
		string from = localBranch.Sha.ToString();
		string to = remoteBranch.Sha.ToString();
		_repositoryUserControl.JobQueue.Add(Translate("Get commits to overwrite"), delegate
		{
			GitCommandResult<GetCommitsBetweenGitCommand.CommitsBetweenResult> result = new GetCommitsBetweenGitCommand().Execute(gitModule, from, to);
			base.Dispatcher.Post(delegate
			{
				if (LocalBranchesComboBox.SelectedItem == localBranch && GetRemoteBranchForOverwritePreview(LocalBranchesComboBox.SelectedItem as LocalBranch)?.FullReference == remoteBranch.FullReference)
				{
					_remoteOnlyCommits = (result.Succeeded ? result.Result : null);
					if (!result.Succeeded)
					{
						Log.Error(result.Error.FriendlyDescription);
					}
					UpdateForcePushPreview();
				}
			});
		}, JobFlags.Hidden);
	}

	// v3.13.0（WS2.2）：force 打开且远程领先本地（存在将被覆盖的远程提交）时显示
	// “将覆盖 N 个远程提交”+ CommitsPreviewSection（Expander 默认收起）；否则隐藏。
	private void UpdateForcePushPreview()
	{
		int num = _remoteOnlyCommits?.Count ?? 0;
		if (ForcePushCheckBox.IsChecked.GetValueOrDefault() && num > 0)
		{
			ForcePushPreviewSection.SetCommits(string.Format(Translate("Will overwrite {0} remote commits"), num), _remoteOnlyCommits.Commits.Map((GetCommitsBetweenGitCommand.CommitPreview x) => new CommitsPreviewSection.Item(x.Sha, x.Subject, x.FullSha)));
			ForcePushPreviewSection.Show();
		}
		else
		{
			ForcePushPreviewSection.Collapse();
		}
	}

	private void UpdateSquashUi()
	{
		int num = _unpushedCommits?.Length ?? 0;
		bool flag = num >= 2;
		SquashCheckBox.IsEnabled = flag;
		if (!flag)
		{
			SquashCheckBox.IsChecked = false;
			SquashCheckBox.Content = Translate("Squash unpushed commits");
		}
		else
		{
			SquashCheckBox.Content = string.Format(Translate("Squash {0} unpushed commits"), num);
		}
		if (flag && SquashCheckBox.IsChecked.GetValueOrDefault())
		{
			if (SquashMessageTextBox.Text.Length == 0)
			{
				SquashMessageTextBox.Text = GenerateSquashCommitMessage(_unpushedCommits);
			}
			SquashMessageLabel.Show();
			SquashMessageTextBox.Show();
		}
		else
		{
			SquashMessageLabel.Collapse();
			SquashMessageTextBox.Collapse();
		}
	}

	private void SquashCheckBox_Changed(object sender, RoutedEventArgs e)
	{
		UpdateSquashUi();
		RefreshCommandPreview();
	}

	// v3.12.0：Squash 后的提交信息默认值：最早一条提交的标题 + 全部标题列表（旧→新）。
	private static string GenerateSquashCommitMessage(GetUnpushedCommitsGitCommand.UnpushedCommit[] commits)
	{
		if (commits == null || commits.Length == 0)
		{
			return "";
		}
		System.Text.StringBuilder stringBuilder = new System.Text.StringBuilder();
		stringBuilder.Append(commits[commits.Length - 1].Subject);
		if (commits.Length > 1)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine();
			for (int num = commits.Length - 1; num >= 0; num--)
			{
				stringBuilder.Append("* ").AppendLine(commits[num].Subject);
			}
		}
		return stringBuilder.ToString();
	}

	private bool IsSquashRequested(LocalBranch localBranch, out RemoteBranch upstream)
	{
		upstream = FindUpstream(_allRemoteBranches, localBranch);
		if (SquashCheckBox.IsEnabled && SquashCheckBox.IsChecked.GetValueOrDefault() && upstream != null)
		{
			return _unpushedCommits != null && _unpushedCommits.Length >= 2;
		}
		return false;
	}

	private static string FirstCommitMessageLine(string text)
	{
		string text2 = text.Trim();
		int num = text2.IndexOf('\n');
		if (num != -1)
		{
			text2 = text2.Substring(0, num).Trim();
		}
		return text2;
	}

	private void LocalBranchesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (!(LocalBranchesComboBox.SelectedItem is LocalBranch localBranch))
		{
			return;
		}
		_customRefspec = null;
		if (localBranch.UpstreamFullReference != null)
		{
			CreateTrackingReferenceCheckBox.IsChecked = false;
			CreateTrackingReferenceCheckBox.Collapse();
		}
		else
		{
			CreateTrackingReferenceCheckBox.IsChecked = true;
			CreateTrackingReferenceCheckBox.Show();
		}
		if (!_stopRefresh)
		{
			RemoteBranch upstream = FindUpstream(_allRemoteBranches, localBranch);
			string recentRemote = _repositoryUserControl.GitModule.Settings.RecentRemote;
			Remote remote = IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == upstream?.Remote) ?? IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == recentRemote) ?? IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == Consts.Git.DefaultRemoteName) ?? _remotes.FirstItem();
			if (remote != null)
			{
				_stopRefresh = true;
				SelectRemote(remote);
				_stopRefresh = false;
			}
			RefreshRemoteBranches();
			UpdateSubmitButton();
			RefreshUnpushedCommits();
			RefreshRemoteOnlyCommits();
		}
		RefreshCommandPreview();
	}

	private void RemotesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_stopRefresh)
		{
			return;
		}
		_customRefspec = null;
		RemoteItem selectedItem = ((e.RemovedItems.Count > 0) ? (e.RemovedItems[0] as RemoteItem) : null);
		if (!(RemotesComboBox.SelectedItem is RemoteItem remoteItem))
		{
			return;
		}
		GitModule gitModule = _repositoryUserControl.GitModule;
		if (gitModule == null)
		{
			return;
		}
		if (remoteItem.ItemType == RemoteItemType.AddExistingRemote)
		{
			EditRemoteWindow editRemoteWindow = new EditRemoteWindow(_repositoryUserControl, gitModule);
			editRemoteWindow.SetOwnerCompat(this);
			if (editRemoteWindow.ShowDialog().GetValueOrDefault())
			{
				if (!editRemoteWindow.GitResult.Succeeded)
				{
					new ErrorWindow(_repositoryUserControl, editRemoteWindow.GitResult.Error).ShowDialog();
				}
				_repositoryUserControl.Invalidate(SubDomain.Remotes | SubDomain.References);
				GitCommandResult<GitConfig> gitCommandResult = new GetGitConfigGitCommand().Execute(gitModule);
				if (!gitCommandResult.Succeeded)
				{
					Log.Error(gitCommandResult.Error.FriendlyDescription);
				}
				else
				{
					GitConfig result = gitCommandResult.Result;
					GitCommandResult<RepositoryRemotes> gitCommandResult2 = new GetRemotesGitCommand().Execute(result);
					if (!gitCommandResult2.Succeeded)
					{
						Log.Error(gitCommandResult2.Error.FriendlyDescription);
					}
					else
					{
						_remotes = gitCommandResult2.Result.Items;
						RefreshRemotes();
						SelectRemote(_remotes.FirstItem());
					}
				}
			}
			else
			{
				RemotesComboBox.SelectedItem = selectedItem;
			}
		}
		RefreshRemoteBranches();
		UpdateSubmitButton();
		RefreshCommandPreview();
	}

	private void RemoteBranchesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		RemoteBranchItem selectedItem = ((e.RemovedItems.Count > 0) ? (e.RemovedItems[0] as RemoteBranchItem) : null);
		if (!(RemoteBranchesComboBox.SelectedItem is RemoteBranchItem remoteBranchItem))
		{
			return;
		}
		Remote selectedRemote = SelectedRemote;
		if (selectedRemote == null)
		{
			return;
		}
		GitModule gitModule = _repositoryUserControl.GitModule;
		if (remoteBranchItem.ItemType == RemoteBranchItemType.AddCustom && LocalBranchesComboBox.SelectedItem is LocalBranch localBranch)
		{
			string localBranchName = gitModule.Settings.PushLastCustomRefspec ?? localBranch.Name;
			AddCustomRefspecWindow addCustomRefspecWindow = new AddCustomRefspecWindow(selectedRemote.Name, localBranchName);
			addCustomRefspecWindow.SetOwnerCompat(this);
			if (addCustomRefspecWindow.ShowDialog().GetValueOrDefault())
			{
				_customRefspec = addCustomRefspecWindow.OutRefspec;
				gitModule.Settings.PushLastCustomRefspec = addCustomRefspecWindow.OutRefspec;
				gitModule.Settings.Save();
				RefreshRemoteBranches();
			}
			else
			{
				RemoteBranchesComboBox.SelectedItem = selectedItem;
			}
		}
		UpdateSubmitButton();
		RefreshCommandPreview();
		RefreshRemoteOnlyCommits();
	}

		private void RefreshRemoteBranches()
		{
			if (SelectedRemote == null)
			{
				return;
			}
			string selectedRemoteName = SelectedRemote.Name;
			List<RemoteBranch> list = _allRemoteBranches.Filter((RemoteBranch x) => x.Remote == selectedRemoteName);
			RemoteBranchItem[] array = list.Map((RemoteBranch x) => RemoteBranchItem.CreateRemoteBranchItem(x));
			object selectedItem = LocalBranchesComboBox.SelectedItem;
			LocalBranch selectedLocalBranch = selectedItem as LocalBranch;
			if (selectedLocalBranch == null)
			{
				RemoteBranchesComboBox.ItemsSource = array;
				return;
			}
			string text = null;
			RemoteBranch remoteBranch = null;
			RemoteBranch remoteBranch2 = FindUpstream(list, selectedLocalBranch);
			if (remoteBranch2 != null)
			{
				text = string.Format(Translate("default ({0})"), remoteBranch2.Name);
			}
			else
			{
				string trackingReferenceName = GetLocalBranchTrackingReferenceName(selectedLocalBranch);
				if (trackingReferenceName != null)
				{
					remoteBranch = IReadOnlyListExtensions.FirstItem(list, (RemoteBranch x) => x.ShortName == trackingReferenceName);
					if (remoteBranch == null)
					{
						text = string.Format(Translate("new ({0})"), selectedRemoteName + "/" + trackingReferenceName);
					}
				}
				else if (remoteBranch == null)
				{
					remoteBranch = IReadOnlyListExtensions.FirstItem(list, (RemoteBranch x) => x.ShortName == selectedLocalBranch.Name);
					if (remoteBranch == null)
					{
						text = string.Format(Translate("new ({0})"), selectedRemoteName + "/" + selectedLocalBranch.Name);
					}
				}
			}
			List<RemoteBranchItem> list2 = new List<RemoteBranchItem>(list.Count + 5);
			RemoteBranchItem remoteBranchItem = null;
			if (text != null)
			{
				remoteBranchItem = RemoteBranchItem.CreateCustomItem(text, null, showIcon: true);
				list2.Add(remoteBranchItem);
				list2.Add(RemoteBranchItem.CreateSeparator());
			}
			RemoteBranchItem remoteBranchItem2 = null;
			RemoteBranchItem[] array2 = array;
			foreach (RemoteBranchItem remoteBranchItem3 in array2)
			{
				list2.Add(remoteBranchItem3);
				if (remoteBranch == remoteBranchItem3.RemoteBranch)
				{
					remoteBranchItem2 = remoteBranchItem3;
				}
			}
			if (list.Count > 0)
			{
				list2.Add(RemoteBranchItem.CreateSeparator());
			}
			RemoteBranchItem remoteBranchItem4 = null;
			if (_customRefspec != null)
			{
				if (_customRefspec.StartsWith("refs/"))
				{
					remoteBranchItem4 = RemoteBranchItem.CreateCustomItem(_customRefspec);
					list2.Add(remoteBranchItem4);
				}
				else
				{
					string name = SelectedRemote.Name;
					string customRefspec = _customRefspec;
					string fullReference = "refs/remotes/" + customRefspec;
					string text2 = name + "/" + customRefspec;
					RemoteBranch remoteBranch3 = new RemoteBranch(selectedLocalBranch.Sha, fullReference, text2, customRefspec, name, selectedLocalBranch.CommitterDate);
					remoteBranchItem4 = RemoteBranchItem.CreateCustomItem(text2, remoteBranch3, showIcon: true);
					list2.Add(remoteBranchItem4);
				}
			}
			list2.Add(RemoteBranchItem.CreateAddCustomItem());
			RemoteBranchesComboBox.ItemsSource = list2.ToArray();
			RemoteBranchesComboBox.SelectedItem = remoteBranchItem4 ?? remoteBranchItem ?? remoteBranchItem2;
		}

		[Null]
		private string GetLocalBranchTrackingReferenceName(LocalBranch branch)
		{
			string upstreamFullReference = branch.UpstreamFullReference;
			if (upstreamFullReference == null)
			{
				return null;
			}
			string text = upstreamFullReference.Substring("refs/remotes/".Length);
			int num = text.IndexOf('/');
			if (num != -1 && num + 1 < text.Length)
			{
				return text.Substring(num + 1);
			}
			return null;
		}

		private void CheckSubmodules()
		{
			if (SelectedRemote == null)
			{
				return;
			}
			object selectedItem = LocalBranchesComboBox.SelectedItem;
			LocalBranch localBranch = selectedItem as LocalBranch;
			if (localBranch == null)
			{
				return;
			}
			RepositoryData repositoryData = _repositoryUserControl.RepositoryData;
			if (repositoryData == null || repositoryData.Submodules.Items.Length == 0)
			{
				return;
			}
			GitModule gitModule = _repositoryUserControl.GitModule;
			string[] submodulePaths = repositoryData.Submodules.Items.Map((Submodule x) => x.Path);
			_repositoryUserControl.JobQueue.Add(Translate("Unpushed submodules check"), delegate(JobMonitor monitor)
			{
				GitCommandResult<string[]> unpushedSubmodulesResponse = new GetUnpushedSubmodulesGitCommand().Execute(gitModule, localBranch.Sha, submodulePaths, monitor);
				base.Dispatcher.Post(delegate
				{
					if (!unpushedSubmodulesResponse.Succeeded)
					{
						Log.Error(unpushedSubmodulesResponse.Error.FriendlyDescription);
					}
					else if (unpushedSubmodulesResponse.Result.Length != 0)
					{
						SetStatus(ForkPlusDialogStatus.Warning, string.Format(Translate("Submodule '{0}' contains unpushed changes"), unpushedSubmodulesResponse.Result.FirstItem()));
					}
				});
		}, JobFlags.Hidden);
	}

	private void Refresh()
		{
			RepositoryData repositoryData = _repositoryUserControl.RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			GitModule gitModule = _repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			_stopRefresh = true;
			_localBranches = repositoryData.References.LocalBranches;
			_remotes = repositoryData.Remotes.Items.ToSortedArray(Remote.ComparerIgnoreCaseNumeric);
			_allRemoteBranches = repositoryData.References.RemoteBranches;
			LocalBranchesComboBox.ItemsSource = _localBranches;
			LocalBranch activeBranch = repositoryData.References.ActiveBranch;
			LocalBranchesComboBox.SelectedItem = IReadOnlyListExtensions.FirstItem(_localBranches, (LocalBranch x) => x.FullReference == _localBranchToSelect?.FullReference) ?? activeBranch ?? _localBranches.FirstItem();
			RefreshRemotes();
			Remote remote = null;
			string upstream = activeBranch?.UpstreamFullReference;
			if (upstream != null)
			{
				RemoteBranch activeUpstream = IReadOnlyListExtensions.FirstItem(_allRemoteBranches, (RemoteBranch x) => x.FullReference == upstream);
				if (activeUpstream != null)
				{
					remote = IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == activeUpstream.Remote);
				}
			}
			string recentRemote = gitModule.Settings.RecentRemote;
			Remote remote2 = IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == _remoteToSelect?.Name) ?? remote ?? IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == recentRemote) ?? IReadOnlyListExtensions.FirstItem(_remotes, (Remote x) => x.Name == Consts.Git.DefaultRemoteName) ?? _remotes.FirstItem();
			_stopRefresh = false;
			SelectRemote(remote2);
		}

		private void RefreshRemotes()
		{
			if (_remotes.Length == 1)
			{
				RemotesLabel.Collapse();
				RemotesComboBox.Collapse();
			}
			List<RemoteItem> list = new List<RemoteItem>(_remotes.Length + 1);
			list.AddRange(_remotes.Map((Remote x) => RemoteItem.CreateRemoteItem(x)));
			if (_remotes.Length == 0)
			{
				list.Add(RemoteItem.CreateAddExistingRemoteItem());
			}
			RemoteItems = list.ToArray();
			RemotesComboBox.ItemsSource = RemoteItems;
		}

		private void SelectRemote(Remote remote)
		{
			RemotesComboBox.SelectedItem = System.Linq.Enumerable.FirstOrDefault(RemoteItems ?? Array.Empty<RemoteItem>(), (RemoteItem x) => x.ItemType == RemoteItemType.Remote && x.Remote == remote);
		}

		private static RemoteBranch FindUpstream(IReadOnlyList<RemoteBranch> remoteBranches, LocalBranch localBranch)
		{
			string upstreamFullReference = localBranch?.UpstreamFullReference;
			if (upstreamFullReference == null)
			{
				return null;
			}
			return remoteBranches.FirstItem((RemoteBranch x) => x.FullReference == upstreamFullReference);
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
