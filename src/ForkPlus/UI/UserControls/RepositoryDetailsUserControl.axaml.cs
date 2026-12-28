using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Dialogs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Interactivity;

namespace ForkPlus.UI.UserControls
{
	public partial class RepositoryDetailsUserControl : UserControl, ForkPlus.UI.ILocalizableControl
	{
		public class RemoteViewModel : INotifyPropertyChanged
		{
			private readonly Remote _remote;

			public global::Avalonia.Media.IImage RemoteIcon => _remote.Icon;

			public string Name => _remote.Name;

			public string WebsiteName { get; }

			public string WebsiteUrl { get; }

			public string IssuesUrl { get; }

			public string PullRequestsUrl { get; }

			public bool IsWebsiteVisible { get; }

			public bool IsIssuesVisible { get; }

			public bool IsPullRequestsVisible { get; }

			public event PropertyChangedEventHandler PropertyChanged
			{
				add
				{
				}
				remove
				{
				}
			}

			public RemoteViewModel(Remote remote)
			{
				_remote = remote;
				RepositoryUrlBuilder repositoryUrlBuilder = new RepositoryUrlBuilder(remote);
				WebsiteName = remote.RemoteType.FriendlyName();
				WebsiteUrl = repositoryUrlBuilder.RepositoryWebpageUrl ?? string.Empty;
				IsWebsiteVisible = !string.IsNullOrEmpty(WebsiteName) && !string.IsNullOrEmpty(WebsiteUrl);
				IssuesUrl = repositoryUrlBuilder.IssuesUrl ?? string.Empty;
				IsIssuesVisible = (string.IsNullOrEmpty(IssuesUrl) ? false : true);
				PullRequestsUrl = repositoryUrlBuilder.PullRequestsUrl ?? string.Empty;
				IsPullRequestsVisible = (string.IsNullOrEmpty(PullRequestsUrl) ? false : true);
			}
		}

		public class ReferenceViewModel : INotifyPropertyChanged
		{
			private readonly GetRecentReferencesGitCommand.RecentReference _reference;

			public string Name => _reference.Reference.Name;

			public UserIdentity Committer => _reference.Committer;

			public string CommitterName => _reference.Committer.Name;

			public string RevisionSubject => _reference.RevisionSubject;

			public string RelativeDate { get; }

			public event PropertyChangedEventHandler PropertyChanged
			{
				add
				{
				}
				remove
				{
				}
			}

			public ReferenceViewModel(GetRecentReferencesGitCommand.RecentReference reference)
			{
				_reference = reference;
				RelativeDate = DateTimeHelper.ToRelativeString(_reference.CommitterDate);
			}
		}

		public class RevisionViewModel : INotifyPropertyChanged
		{
			private readonly GetRecentRevisionsGitCommand.RecentRevision _revision;

			public UserIdentity Author => _revision.Author;

			public string AuthorName => _revision.Author.Name;

			public string RevisionSubject => _revision.Subject;

			public string RelativeDate { get; }

			public event PropertyChangedEventHandler PropertyChanged
			{
				add
				{
				}
				remove
				{
				}
			}

			public RevisionViewModel(GetRecentRevisionsGitCommand.RecentRevision revision)
			{
				_revision = revision;
				RelativeDate = DateTimeHelper.ToRelativeString(_revision.AuthorDate);
			}
		}

		private readonly DelayedAction<RepositoryManager.Repository?> _updatePreviewAction;
		private RepositoryManager.Repository? _selectedRepository;
		private CancellationTokenSource _request;
		private GitModule _loadedModule;
		private bool _isWorkspace;
		private bool _statisticsLoaded;

		public RepositoryManagerUserControl RepositoryManagerUserControl { get; set; }

		public RepositoryDetailsUserControl()
		{
			InitializeComponent();
			_updatePreviewAction = new DelayedAction<RepositoryManager.Repository?>(UpdatePreview, 0.09);
			DetachedFromVisualTree += (_, _) =>
			{
				_updatePreviewAction.Cancel();
				_request?.Cancel();
			};
			AttachedToVisualTree += (_, _) =>
			{
				if (_selectedRepository.HasValue) ShowDetails(_selectedRepository);
			};
			SizeChanged += (_, e) => SummaryMetrics.Columns = e.NewSize.Width < 620 ? 2 : 4;
			ApplyLocalization();
		}

		public void ApplyLocalization()
		{
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			StatisticsUserControl.ApplyLocalization();
		}

		public void ShowDetails(RepositoryManager.Repository? repository)
		{
			// Invalidate both the queued request and the current one, including A -> B -> A.
			// Clear all actionable content synchronously, before the debounce starts.
			_updatePreviewAction.Cancel();
			_request?.Cancel();
			_loadedModule = null;
			_statisticsLoaded = false;
			_selectedRepository = repository;
			_isWorkspace = false;
			FallbackUserControl.IsVisible = UnsafeRepositoryFallbackUserControl.IsVisible = false;
			FallbackUserControl.Tag = UnsafeRepositoryFallbackUserControl.Tag = null;
			DirectoryFallbackUserControl.IsVisible = !repository.HasValue;
			Preview.IsVisible = repository.HasValue;
			OpenButton.IsEnabled = OpeneInExplorerButton.IsEnabled = false;
			SummaryScroll.IsVisible = false;
			SummaryScroll.Offset = default;
			LoadingPreview.IsVisible = repository.HasValue;
			RefreshRepositoryName();
			RemoteGroup.IsVisible = BranchesGroup.IsVisible = TagsGroup.IsVisible = CommitsGroup.IsVisible = false;
			RemotesItemsControl.ItemsSource = BranchesItemsControl.ItemsSource = TagsItemsControl.ItemsSource = CommitsItemsControl.ItemsSource = null;
			ChangedFilesTextBlock.Text = CommitsTextBlock.Text = InitialCommitDateTextBlock.Text = LastCommitDateTextBlock.Text = "—";
			ReadmeContainer.IsVisible = NoHistory.IsVisible = false;
			ReadmeTextBox.Text = "";
			if (repository.HasValue) _updatePreviewAction.InvokeWithDelay(repository);
		}

		public void RefreshRepositoryName()
		{
			string name = _selectedRepository?.Name() ?? "";
			RepositoryName.Text = _isWorkspace ? PreferencesLocalization.FormatCurrent("git mm: {0}", name) : name;
			RepositoryPath.Text = _selectedRepository?.Path ?? "";
			ToolTip.SetTip(RepositoryName, RepositoryName.Text);
			ToolTip.SetTip(RepositoryPath, RepositoryPath.Text);
		}

		private void ShowBody(bool workspace)
		{
			_isWorkspace = workspace;
			if (_selectedRepository is { } repo) RepositoryManagerUserControl?.UpdatePathStatus(repo.Path, workspace, true);
			RefreshRepositoryName();
			LoadingPreview.IsVisible = false;
			OpenButton.IsEnabled = OpeneInExplorerButton.IsEnabled = true;
			MmOverview.IsVisible = workspace;
			Metrics.IsVisible = DetailsTabs.IsVisible = !workspace;
			SummaryScroll.IsVisible = true;
		}

		private async void UpdatePreview(RepositoryManager.Repository? repo)
		{
			if (repo is not { } repository || _selectedRepository?.Path != repository.Path) return;
			_request?.Cancel();
			using var request = _request = new CancellationTokenSource();
			var token = request.Token;
			try
			{
				var result = await Task.Run(() => GitMmUserControl.IsGitMmWorkspace(repository.Path)
					? null : new OpenGitRepositoryGitCommand().Execute(repository.Path), token);
				token.ThrowIfCancellationRequested();
				if (result == null)
				{
					ShowBody(true);
					SubrepositoryCount.Text = Translate("Loading...");
					int count = await Task.Run(() => GitMmUserControl.CountSubrepos(repository.Path, token), token);
					if (!token.IsCancellationRequested)
						SubrepositoryCount.Text = PreferencesLocalization.FormatCurrent("{0} sub repositories", count);
					return;
				}
				if (!result.Succeeded)
				{
					ShowUnavailable(repository, result.Error);
					return;
				}

				_loadedModule = result.Result;
				ShowBody(false);
				ShowStatisticsIfSelected();
				// Keep the full-history walk off the critical path to showing recent commits.
				await Task.WhenAll(LoadCounts(_loadedModule, token), LoadActivity(_loadedModule, token));
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested) { }
			catch (Exception ex)
			{
				if (token.IsCancellationRequested) return;
				Log.Error("UpdatePreview failed", ex);
				if (!SummaryScroll.IsVisible) ShowUnavailable(repository, null);
				else if (_isWorkspace) SubrepositoryCount.Text = Translate("Unavailable");
			}
			finally
			{
				if (_request == request) _request = null;
			}
		}

		private void ShowUnavailable(RepositoryManager.Repository repository, GitCommandError error)
		{
			Preview.IsVisible = false;
			if (error is GitCommandError.UnsafeRepository unsafeRepository)
			{
				UnsafeRepositoryFallbackUserControl.Tag = unsafeRepository;
				UnsafeRepositoryFallbackUserControl.FallbackTitle = PreferencesLocalization.FormatCurrent("{0} is located in directory owned by someone else", repository.Name());
				UnsafeRepositoryFallbackUserControl.FallbackMessage = PreferencesLocalization.FormatCurrent("Is '{0}' location safe?", unsafeRepository.ProposedRepositoryPath);
				UnsafeRepositoryFallbackUserControl.Button1Title = PreferencesLocalization.FormatCurrent("Mark {0} as safe", repository.Name());
				UnsafeRepositoryFallbackUserControl.IsVisible = true;
				return;
			}
			RepositoryManagerUserControl?.UpdatePathStatus(repository.Path, false, false);
			MissingPath.Text = repository.Path;
			FallbackUserControl.Tag = repository.Path;
			FallbackUserControl.IsVisible = true;
		}

		private async Task LoadCounts(GitModule module, CancellationToken token)
		{
			var files = await Task.Run(() => new GetChangedFilesCountGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (files.Succeeded) ChangedFilesTextBlock.Text = files.Result.ToString();
			var count = await Task.Run(() => new GetRevisionCountGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (count.Succeeded) CommitsTextBlock.Text = count.Result.ToString();
			if (count.Succeeded && count.Result == 0)
			{
				NoHistory.IsVisible = true;
				return;
			}
			var last = await Task.Run(() => new GetLastRevisionDateGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (last.HasValue) LastCommitDateTextBlock.Text = DateTimeHelper.ToRelativeString(last.Value);
			var first = await Task.Run(() => new GetInitialRevisionDateGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (first.HasValue) InitialCommitDateTextBlock.Text = DateTimeHelper.ToRelativeString(first.Value);
		}

		private async Task LoadActivity(GitModule module, CancellationToken token)
		{
			var remotes = await Task.Run(() => new GetRemotesGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (remotes.Succeeded)
			{
				RemotesItemsControl.ItemsSource = remotes.Result.Items.Map(remote => new RemoteViewModel(remote));
				RemoteGroup.IsVisible = RemotesItemsControl.Items.Count > 0;
			}
			var refs = await Task.Run(() => new GetRecentReferencesGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (refs.Succeeded)
			{
				BranchesItemsControl.ItemsSource = refs.Result.RemoteBranches.Map(item => new ReferenceViewModel(item));
				TagsItemsControl.ItemsSource = refs.Result.Tags.Map(item => new ReferenceViewModel(item));
				BranchesGroup.IsVisible = BranchesItemsControl.Items.Count > 0;
				TagsGroup.IsVisible = TagsItemsControl.Items.Count > 0;
			}
			var revisions = await Task.Run(() => new GetRecentRevisionsGitCommand().Execute(module), token);
			token.ThrowIfCancellationRequested();
			if (revisions.Succeeded)
			{
				CommitsItemsControl.ItemsSource = revisions.Result.Map(rev => new RevisionViewModel(rev));
				CommitsGroup.IsVisible = CommitsItemsControl.Items.Count > 0;
			}
			var (text, truncated) = await Task.Run(() => ReadmePreview(module.Path), token);
			token.ThrowIfCancellationRequested();
			ReadmeTextBox.Text = text;
			ReadmeLimit.IsVisible = truncated;
			ReadmeContainer.IsVisible = text.Length > 0;
		}

		internal static (string Text, bool Truncated) ReadmePreview(string directory)
		{
			const int limit = 16 * 1024;
			try
			{
				foreach (string name in new[] { "README.md", "readme.md", "Readme.md" })
				{
					var file = new FileInfo(Path.Combine(directory, name));
					if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length == 0) continue;
					using var reader = file.OpenText();
					var buffer = new char[limit + 1];
					int length = reader.ReadBlock(buffer, 0, buffer.Length);
					if (Array.IndexOf(buffer, '\0', 0, length) >= 0) return ("", false);
					bool truncated = length > limit;
					if (truncated) length = char.IsHighSurrogate(buffer[limit - 1]) ? limit - 1 : limit;
					return (new string(buffer, 0, length), truncated);
				}
			}
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
			return ("", false);
		}

		private void OpenRepositoryButton_Click(object sender, RoutedEventArgs e)
		{
			if (OpenButton.IsEnabled && _selectedRepository is { } repo)
				Application.Current.TabManager()?.OpenRepository(repo.Path);
		}

		private void OpenExisting_Click(object sender, RoutedEventArgs e) => MainWindow.Commands.OpenRepository.Execute();
		private void Clone_Click(object sender, RoutedEventArgs e) => MainWindow.Commands.ShowCloneWindow.Execute();
		private void Create_Click(object sender, RoutedEventArgs e) => MainWindow.Commands.ShowCreateRepositoryWindow.Execute();

		private void Retry_Click(object sender, RoutedEventArgs e)
		{
			if (FallbackUserControl.IsVisible && _selectedRepository is { } repo && Equals(FallbackUserControl.Tag, repo.Path))
				ShowDetails(repo);
		}

		private void FallbackUserControl_Button1Click(object sender, RoutedEventArgs e)
		{
			if (!FallbackUserControl.IsVisible || _selectedRepository is not { } repo ||
				!Equals(FallbackUserControl.Tag, repo.Path) || RepositoryManagerUserControl == null) return;
			RepositoryManager.Instance.DeleteRepositories(new[] { repo.Path });
			RepositoryManager.Instance.Save();
			RepositoryManagerUserControl.Refresh();
		}

		private void UnsafeRepositoryFallbackUserControl_Button1Click(object sender, RoutedEventArgs e)
		{
			if (!UnsafeRepositoryFallbackUserControl.IsVisible || _selectedRepository is not { } repo ||
				UnsafeRepositoryFallbackUserControl.Tag is not GitCommandError.UnsafeRepository error ||
				!WorkspaceScanner.PathComparer.Equals(error.RepositoryPath, repo.Path)) return;
			var result = new AddRepositoryToSafeDirectoriesListGitCommand().Execute(error.ProposedRepositoryPath);
			if (!result.Succeeded)
			{
				new ErrorWindow(null, result.Error).ShowDialog();
				return;
			}
			ShowDetails(repo);
		}

		private void ModernTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			if (e.Source == DetailsTabs) ShowStatisticsIfSelected();
		}

		private void ShowStatisticsIfSelected()
		{
			if (_loadedModule == null || _statisticsLoaded || StatisticsTabItem?.IsSelected != true) return;
			_statisticsLoaded = true;
			StatisticsUserControl.ShowStatistics(_loadedModule);
		}

		private void OpeneInFileExplorerButton_Click(object sender, RoutedEventArgs e)
		{
			if (OpeneInExplorerButton.IsEnabled && _selectedRepository is { } repo)
				MainWindow.Commands.OpenRepositoryInFileExplorer.Execute(repo.Path);
		}

		private static string Translate(string text) => PreferencesLocalization.Current(text);
	}
}
