using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>Local, interactive examples. The tour never opens repositories or executes commands.</summary>
	public partial class OnboardingTourWindow : ForkPlusDialogWindow
	{
		private const int StepCount = 4;
		private bool _sourceStaged;
		private bool _docsStaged;
		public int CurrentStep { get; private set; }
		internal bool IsMultiRepository { get; private set; }
		public string StepIndicatorText => StepIndicatorTextBlock?.Text ?? "";
		private static string T(string text) => PreferencesLocalization.Current(text);

		public OnboardingTourWindow() : this(false) { }

		internal OnboardingTourWindow(bool multiRepository)
		{
			ShowHeader = ShowLogo = ShowFooter = false;
			InitializeComponent();
			Title = T("Getting Started");
			IsMultiRepository = multiRepository;
			ClientRepo.IsCheckedChanged += RefreshPreview;
			CoreRepo.IsCheckedChanged += RefreshPreview;
			DocsRepo.IsCheckedChanged += RefreshPreview;
			ShowCommit(false);
			ShowStagedFiles();
			ShowOperation(false);
			RefreshPreview(null, null);
			AddTopic("Make It Yours",
				"Choose a language, theme and tab layout. Custom Colors shows a live diff as you edit colors and saves your changes automatically.");
			AddTopic("The Toolbar",
				"Pull fetches and integrates remote changes, Push publishes your local commits, and Branch creates or switches branches. The badges on the buttons show how many commits you are ahead or behind.");
			AddTopic("Branch Sidebar",
				"Double-click a local branch to check it out. Right-click it to merge, rebase or open it in a separate worktree.");
			AddTopic("Reflog Timeline",
				"Open Reflog on the toolbar and preview an earlier commit. Create a recovery branch to keep it without moving your current branch.");
			AddTopic("Resolving Conflicts",
				"Review both sides in the merge editor. For an AI suggestion, inspect the diff before applying and staging.");
			AddTopic("Repository Statistics",
				"Repository Statistics... counts code, comments and blank lines per language — powered by tokei with support for 200+ languages — and visualizes the mix as a pie chart. Switch the ref between workspace, branch or tag to compare.");
			AddTopic("Repository Treemap",
				"Find large folders in Repository Treemap. For a smaller worktree, use Repository → Sparse checkout to preview which files will stay or be hidden.");
			AddTopic("Diff View Plugins",
				"In Preferences → Plugins, search by file extension, enable a viewer or adjust its priority. Higher priorities match first.");
			RefreshStep();
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (e.Handled || e.KeyModifiers != KeyModifiers.None)
			{
				base.OnKeyDown(e);
				return;
			}
			switch (e.Key)
			{
				case Key.Escape: OnCancel(); break;
				case Key.Left: Move(-1); break;
				case Key.Right: Move(1); break;
				default: base.OnKeyDown(e); return;
			}
			e.Handled = true;
		}

		private void Route_Click(object sender, RoutedEventArgs e)
		{
			IsMultiRepository = sender == MultiRoute || sender == WorkspaceSample;
			RefreshStep();
		}

		private void Move(int direction)
		{
			int target = CurrentStep + direction;
			if (target < 0 || target >= StepCount) return;
			CurrentStep = target;
			RefreshStep();
		}

		private void BackButton_Click(object sender, RoutedEventArgs e) => Move(-1);
		private void SkipButton_Click(object sender, RoutedEventArgs e) => OnCancel();

		private void NextButton_Click(object sender, RoutedEventArgs e)
		{
			if (CurrentStep == StepCount - 1) CloseWithOk();
			else Move(1);
		}

		private void RefreshStep()
		{
			bool mm = IsMultiRepository;
			SingleRoute.Classes.Set("locate", !mm);
			MultiRoute.Classes.Set("locate", mm);
			RepositorySample.Classes.Set("locate", !mm);
			WorkspaceSample.Classes.Set("locate", mm);
			OpenSample.IsVisible = CurrentStep == 0;
			CommitSample.IsVisible = CurrentStep == 1 && !mm;
			StartSample.IsVisible = CurrentStep == 1 && mm;
			StageSample.IsVisible = CurrentStep == 2 && !mm;
			SyncSample.IsVisible = CurrentStep == 2 && mm;
			MoreSample.IsVisible = CurrentStep == StepCount - 1;
			ExampleNote.IsVisible = !MoreSample.IsVisible;
			(string title, string text) = (CurrentStep, mm) switch
			{
				(0, false) => ("Welcome to ForkPlus",
					"Open a repository to get started. If you open a parent folder, confirm the scan to find repositories inside. Git MM workspaces appear once."),
				(0, true) => ("Open the workspace root",
					"Choose the Git MM root. A folder scan lists the workspace once. Browse its subrepositories inside that tab."),
				(1, false) => ("Explore a commit",
					"Select either commit to see its files and diff. In History, use the branch list to change the scope."),
				(1, true) => ("Start a branch across repositories",
					"Select the subrepositories for your branch. Check the names in the command preview before starting."),
				(2, false) => ("Choose files for a commit",
					"Stage a file, then unstage it. In Local Changes, review the staged list and write a message before committing."),
				(2, true) => ("Sync or upload?",
					"Switch between Sync and Upload to see which way changes travel."),
				_ => ("Explore more tools",
					"Open Window → Workspace Overview to check several repositories at once. Return to this tour from Help → Getting Started.")
			};
			StepTitle.Text = T(title);
			Description.Text = T(text);
			StepScroll.ScrollToHome();
			TourProgress.ColumnDefinitions[0].Width = new GridLength(CurrentStep + 1, GridUnitType.Star);
			TourProgress.ColumnDefinitions[1].Width = new GridLength(StepCount - CurrentStep - 1, GridUnitType.Star);
			StepIndicatorTextBlock.Text = PreferencesLocalization.FormatCurrent("Step {0} of {1}", CurrentStep + 1, StepCount);
			if (BackButton.IsFocused && CurrentStep == 0) NextButton.Focus();
			BackButton.IsVisible = CurrentStep > 0;
			NextButton.Content = T(MoreSample.IsVisible ? "Finish" : "Next");
		}

		private void Commit_Click(object sender, RoutedEventArgs e) => ShowCommit(sender == DocsCommit);

		private void ShowCommit(bool docs)
		{
			DocsCommit.Classes.Set("locate", docs);
			SourceCommit.Classes.Set("locate", !docs);
			CommitPath.Text = docs ? "README.md" : "src/App.cs";
			BeforeLine.Text = docs ? "−  dotnet run" : "−  timeout = 5;";
			AfterLine.Text = docs ? "+  dotnet run -c Release" : "+  timeout = 30;";
		}

		private void Stage_Click(object sender, RoutedEventArgs e)
		{
			if (sender == StageSource) _sourceStaged = !_sourceStaged;
			else _docsStaged = !_docsStaged;
			ShowStagedFiles();
		}

		private void ShowStagedFiles()
		{
			StageSource.Content = T(_sourceStaged ? "Unstage" : "Stage");
			StageDocs.Content = T(_docsStaged ? "Unstage" : "Stage");
			SourceState.Text = T(_sourceStaged ? "Staged" : "Unstaged");
			DocsState.Text = T(_docsStaged ? "Staged" : "Unstaged");
			int count = (_sourceStaged ? 1 : 0) + (_docsStaged ? 1 : 0);
			StagedCount.Text = PreferencesLocalization.FormatCurrent("Staged {0}  ·  Unstaged {1}", count, 2 - count);
		}

		private void RefreshPreview(object sender, RoutedEventArgs e)
		{
			var names = new List<string>();
			if (ClientRepo.IsChecked == true) names.Add("client");
			if (CoreRepo.IsChecked == true) names.Add("core");
			if (DocsRepo.IsChecked == true) names.Add("docs");
			StartCommand.Text = names.Count == 0 ? T("Select sub repositories") :
				"git mm start feature/search -j 4 " + string.Join(" ", names);
		}

		private void Sync_Click(object sender, RoutedEventArgs e) => ShowOperation(sender == UploadOption);

		private void ShowOperation(bool upload)
		{
			UploadOption.Classes.Set("locate", upload);
			SyncOption.Classes.Set("locate", !upload);
			MmAction.Text = upload ? "git mm upload" : "git mm sync";
			MmEffect.Text = T(upload
				? "Upload sends changes for review. Check the commits, title and reviewers before sending."
				: "Sync brings remote changes into the workspace. Check local edits and review the options first.");
		}

		private void AddTopic(string name, string text)
		{
			var button = new Button { Content = T(name), Classes = { "workspaceLink", "tourOption", "tip" } };
			void Select()
			{
				foreach (var child in Topics.Children) child.Classes.Set("locate", child == button);
				TopicText.Text = T(text);
			}
			button.Click += (_, _) => Select();
			Topics.Children.Add(button);
			if (Topics.Children.Count == 1) Select();
		}
	}
}
