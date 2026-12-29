using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class MergeBranchWindow : ForkPlusDialogWindow
	{
		public class MergeOptionComboBoxItem : INotifyPropertyChanged
		{
			public MergeType MergeType { get; }

			public string Title { get; }

			public string Description { get; }

			public string Command { get; }

			public bool IsSeparator { get; }

			public event PropertyChangedEventHandler PropertyChanged;

			private MergeOptionComboBoxItem(string title, string description, string command, MergeType mergeType, bool isSeparator)
			{
				MergeType = mergeType;
				Title = PreferencesLocalization.Current(title);
				Description = PreferencesLocalization.Current(description);
				Command = command;
				IsSeparator = isSeparator;
			}

			public MergeOptionComboBoxItem(string title, string description, string command, MergeType mergeType)
				: this(title, description, command, mergeType, isSeparator: false)
			{
			}

			public static MergeOptionComboBoxItem Separator()
			{
				return new MergeOptionComboBoxItem("", "", "", MergeType.FastForward, isSeparator: true);
			}
		}

		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly ForkPlus.Git.Reference _source;

		private readonly LocalBranch _destination;

		private readonly MergeOptionComboBoxItem[] _mergeOptionsComboBoxItems = new MergeOptionComboBoxItem[]
		{
			new MergeOptionComboBoxItem("Default", "Fast-forward if possible", "", MergeType.FastForward),
			new MergeOptionComboBoxItem("No Fast-Forward", "Always create a merge commit", "--no-ff", MergeType.NoFastForward),
			new MergeOptionComboBoxItem("Squash", "Squash merge", "--squash", MergeType.Squash),
			new MergeOptionComboBoxItem("Don't Commit", "Merge without commit", "--no-ff --no-commit", MergeType.NoCommit)
		};

		public MergeType SelectedMergeType => ((MergeOptionComboBoxItem)MergeTypeComboBox.SelectedItem).MergeType;

		public MergeBranchWindow(RepositoryUserControl repositoryUserControl, ForkPlus.Git.Reference source, LocalBranch destination)
		{
			_repositoryUserControl = repositoryUserControl;
			_source = source;
			_destination = destination;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Merge Branch");
			base.DialogDescription = PreferencesLocalization.Current("Merge branch into another one");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Merge");
			SourceGitPointView.Value = source;
			DestinationGitPointView.Value = destination;
			MergeTypeComboBox.ItemsSource = _mergeOptionsComboBoxItems;
			MergeType mergeTypeToSelect = ForkPlusSettings.Default.MergeType;
			MergeTypeComboBox.SelectedItem = IReadOnlyListExtensions.FirstItem(_mergeOptionsComboBoxItems, (MergeOptionComboBoxItem x) => x.MergeType == mergeTypeToSelect) ?? _mergeOptionsComboBoxItems[0];
			SetStatus(ForkPlusDialogStatus.InProgress, "Checking merge…");
			Opened += PreviewMerge;
			Closed += (_, _) => _preview.Cancel();
		}

		private readonly CancellationTokenSource _preview = new();
		private bool _stale;

		protected override bool IsSubmitAllowed => !_stale && base.IsSubmitAllowed
			&& MergeTypeComboBox?.SelectedItem is MergeOptionComboBoxItem { IsSeparator: false };

		private async void PreviewMerge(object sender, EventArgs e)
		{
			var token = _preview.Token;
			try
			{
				string path = _repositoryUserControl.GitModule.Path;
				var result = await Task.Run(() => MergeBranchTestGitCommand.PreviewAsync(path,
					_source.Sha.ToString(), _destination.Sha.ToString(), token), token);
				if (token.IsCancellationRequested || !await CheckTips(path, token)) return;
				if (result.Result == MergeBranchTestGitCommand.TestResult.Conflict)
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Merge will cause conflicts");
					ConflictPaths.Text = string.Join(Environment.NewLine, result.Paths)
						+ (result.Count > result.Paths.Length ? Environment.NewLine + "… (+" + (result.Count - result.Paths.Length) + ")" : "");
					ConflictList.IsVisible = result.Count > 0;
				}
				else if (result.Result == MergeBranchTestGitCommand.TestResult.Success)
					SetStatus(ForkPlusDialogStatus.Success, "Merge can be done without conflicts");
				else SetStatus(ForkPlusDialogStatus.Warning, "Merge preview unavailable");
			}
			catch (OperationCanceledException) when (token.IsCancellationRequested) { }
		}

		private async Task<bool> CheckTips(string path, CancellationToken token)
		{
			bool current = await Task.Run(() => MergeBranchTestGitCommand.StillCurrentAsync(path, _source, _destination, token), token);
			if (token.IsCancellationRequested) return false;
			if (!current)
			{
				_stale = true;
				ConflictList.IsVisible = false;
				SetStatus(ForkPlusDialogStatus.Warning, "Check branches and reopen the merge dialog");
			}
			return current;
		}

		protected override string GetCommandPreview()
		{
			if (_source == null || MergeTypeComboBox.SelectedItem is not MergeOptionComboBoxItem { IsSeparator: false } selected)
			{
				return null;
			}
			var parts = new System.Collections.Generic.List<string> { "git", "merge" };
			if (!string.IsNullOrEmpty(selected.Command))
			{
				parts.Add(selected.Command);
			}
			parts.Add(_source.Name);
			var merge = string.Join(" ", parts);
			return _destination.IsActive ? merge : "git checkout " + _destination.Name + "\n" + merge;
		}

		protected override async void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			GitModule gitModule = _repositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			RepositoryData repositoryData = _repositoryUserControl.RepositoryData;
			if (repositoryData == null)
			{
				return;
			}
			MergeType selectedMergeType = SelectedMergeType;
			MergeTypeComboBox.IsEnabled = false;
			SetStatus(ForkPlusDialogStatus.InProgress, "Checking merge…");
			try
			{
				if (!await CheckTips(gitModule.Path, _preview.Token)) return;
			}
			catch (OperationCanceledException) when (_preview.IsCancellationRequested) { return; }
			ForkPlus.Git.Reference source = _source;
			LocalBranch destination = _destination;
			SubmodulesToUpdate submodulesToUpdate = _repositoryUserControl.SubmodulesToUpdate();
			ForkPlusSettings.Default.MergeType = selectedMergeType;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			_repositoryUserControl.AddUndoable(PreferencesLocalization.FormatCurrent("Merge '{0}' into '{1}'", source.Name, destination.Name), delegate(JobMonitor monitor)
		{
			if (!destination.IsActive)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Checkout...");
				});
				GitCommandResult checkoutResult = new CheckoutBranchGitCommand().Execute(gitModule, destination, monitor);
				if (!checkoutResult.Succeeded)
				{
					base.Dispatcher.Post(delegate
					{
						Close(checkoutResult);
					});
					return checkoutResult;
				}
			}
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, "Merging...");
			});
			GitCommandResult mergeResult = new MergeGitCommand().Execute(gitModule, source, selectedMergeType, repositoryData.References, monitor);
			GitCommandResult updateSubmodulesResult = GitCommandResult.Success();
			if (submodulesToUpdate.Length > 0)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Updating submodules...");
				});
				updateSubmodulesResult = new UpdateSubmodulesGitCommand().Execute(gitModule, submodulesToUpdate, monitor);
			}
			base.Dispatcher.Post(delegate
			{
				if (!mergeResult.Succeeded)
				{
					Close(mergeResult);
				}
				else if (!updateSubmodulesResult.Succeeded)
				{
					Close(updateSubmodulesResult);
				}
				else
				{
					Close(mergeResult);
				}
			});
			return mergeResult.Succeeded ? updateSubmodulesResult : mergeResult;
		}, JobFlags.SaveToLog);
	}

		private void MergeTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			RefreshCommandPreview();
			UpdateSubmitButton();
		}

	}
}
