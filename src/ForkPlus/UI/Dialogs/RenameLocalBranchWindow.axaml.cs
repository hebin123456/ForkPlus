using System;
using Avalonia.Controls;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Interactivity;

namespace ForkPlus.UI.Dialogs
{
	public partial class RenameLocalBranchWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repository;
		private readonly GitModule _gitModule;

		private bool HasRepository => _gitModule != null && ReferenceEquals(_repository?.GitModule, _gitModule);

		private readonly RepositoryReferences _references;

		private readonly LocalBranch _localBranch;

		private readonly RemoteBranch _remoteBranch;

		private bool RenameRemote => _remoteBranch != null && RenameRemoteBranchCheckbox?.IsChecked == true;

		protected override bool IsSubmitAllowed
		{
			get
			{
				if (!HasRepository || !base.IsSubmitAllowed) return false;
				SetStatus(ForkPlusDialogStatus.None, null);
				string name = BranchNameTextBox.Text;
				if (string.IsNullOrWhiteSpace(name) || string.Equals(name, _localBranch.Name, StringComparison.OrdinalIgnoreCase))
					return false;

				string error = ReferenceNameValidator.Validate(name);
				if (error == null && _references.LocalBranches.AnyItem(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
					error = PreferencesLocalization.FormatCurrent("Branch '{0}' already exists", name);
				if (error == null && RenameRemote && _references.RemoteBranches.AnyItem(x =>
					x.Remote == _remoteBranch.Remote && string.Equals(x.ShortName, name, StringComparison.OrdinalIgnoreCase)))
					error = PreferencesLocalization.FormatCurrent("Branch '{0}' already exists", _remoteBranch.Remote + "/" + name);
				if (error == null) return true;
				SetStatus(ForkPlusDialogStatus.Warning, error);
				return false;
			}
		}

		protected override string OperationWarning => RenameRemote
			? PreferencesLocalization.FormatCurrent("Renaming deletes the old remote branch '{0}'. Other users may need to update tracking.", _remoteBranch.Name)
			: null;

		protected override string GetCommandPreview()
		{
			var name = BranchNameTextBox.Text;
			if (!HasRepository || ReferenceNameValidator.Validate(name) != null || _localBranch.Name == name) return null;
			string command = "git branch -m " + _localBranch.Name + " " + name;
			if (RenameRemote)
				command += "\n" + RenameRemoteBranchGitCommand.Preview(_remoteBranch, name)
					+ "\n" + UpdateTrackingReferenceGitCommand.Preview(name, "refs/remotes/" + _remoteBranch.Remote + "/" + name);
			return command;
		}

		public RenameLocalBranchWindow(GitModule gitModule, RepositoryReferences references, LocalBranch localBranch, [Null] string newName)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, references, localBranch, newName) { }

		internal RenameLocalBranchWindow(RepositoryUserControl repository, GitModule gitModule, RepositoryReferences references, LocalBranch localBranch, [Null] string newName)
		{
			_repository = repository;
			_gitModule = gitModule;
			_references = references;
			_localBranch = localBranch;
			InitializeComponent();
			GitPointView.Value = localBranch;
			RemoteBranch remoteBranch = IReadOnlyListExtensions.FirstItem(_references.RemoteBranches, (RemoteBranch x) => x.FullReference == localBranch.UpstreamFullReference);
			if (remoteBranch != null && remoteBranch.ShortName == _localBranch.Name)
			{
				_remoteBranch = remoteBranch;
				RenameRemoteBranchCheckbox.Show();
				RenameRemoteBranchCheckbox.Content = string.Format(Translate("Also rename {0}"), remoteBranch.Name.Replace("_", "__"));
			}
			else
			{
				RenameRemoteBranchCheckbox.Collapse();
			}
			base.DialogTitle = Translate("Rename Local Branch");
			base.DialogDescription = Translate("Choose a new name for the selected branch.");
			base.SubmitButtonTitle = Translate("Rename");
			BranchNameTextBox.Text = newName ?? localBranch.Name;
			BranchNameTextBox.SelectAll();
			ReferenceTextBox branchNameTextBox = BranchNameTextBox;
			ForkPlus.Git.Reference[] references2 = references.Items.CompactMap((ForkPlus.Git.Reference x) => x as Branch);
			branchNameTextBox.SetAutocompleteProvider(new ReferenceNameAutocompleteProvider(references2));
			UpdateSubmitButton();
		}

		internal string PartialRenameHint { get; private set; }

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			if (!ProtectedBranchConfirmWindow.Confirm(this, _gitModule.Settings.ProtectedBranches, new[] { _localBranch.Name }))
				return;
			string newName = BranchNameTextBox.Text;
			RemoteBranch upstream = RenameRemote ? _remoteBranch : null;
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, Translate("Renaming branch..."));
			_repository.JobQueue.Add(string.Format(Translate("Rename branch '{0}'"), _localBranch.Name), monitor =>
			{
				var result = new RenameLocalBranchGitCommand().Execute(_gitModule, _localBranch.Name, newName, monitor);
				if (!result.Succeeded)
				{
					Close(result);
					return;
				}

				var renamed = new LocalBranch(_localBranch.Sha, "refs/heads/" + newName, newName, _localBranch.IsActive, null, _localBranch.CommitterDate);
				RemoteBranch renamedUpstream = null;
				if (upstream != null)
				{
					Dispatcher.Post(() => SetStatus(ForkPlusDialogStatus.InProgress, Translate("Renaming remote branch...")));
					result = monitor.IsCanceled ? GitCommandResult.Failure(new GitCommandError.Cancelled())
						: new RenameRemoteBranchGitCommand().Execute(_gitModule, upstream, newName, monitor);
					if (result.Succeeded)
					{
						string fullName = upstream.Remote + "/" + newName;
						renamedUpstream = new RemoteBranch(upstream.Sha, "refs/remotes/" + fullName, fullName, newName, upstream.Remote, upstream.CommitterDate);
						Dispatcher.Post(() => SetStatus(ForkPlusDialogStatus.InProgress, Translate("Updating tracking reference...")));
						result = monitor.IsCanceled ? GitCommandResult.Failure(new GitCommandError.Cancelled())
							: new UpdateTrackingReferenceGitCommand().Execute(_gitModule, renamed, renamedUpstream, monitor);
					}
				}

				// A rejected push does not undo the local rename. Persist only names
				// that actually changed, including when updating the upstream fails.
				SaveRenamedReferences(renamed, renamedUpstream);
				Dispatcher.Post(() =>
				{
					if (!result.Succeeded)
						PartialRenameHint = Translate(renamedUpstream == null
							? "The local branch was renamed. Fetch and check the remote branches and tracking."
							: "Both branches were renamed. Fetch the new remote branch and set it as the upstream.");
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

		private void SaveRenamedReferences(LocalBranch renamed, RemoteBranch renamedUpstream)
		{
			var settings = _gitModule.Settings;
			bool changed = false;
			string[] Update(string[] refs)
			{
				if (refs == null) return null;
				string[] updated = null;
				for (int i = 0; i < refs.Length; i++)
				{
					string name = refs[i] == _localBranch.FullReference ? renamed.FullReference
						: renamedUpstream != null && refs[i] == _remoteBranch.FullReference ? renamedUpstream.FullReference : null;
					if (name == null) continue;
					updated ??= (string[])refs.Clone();
					updated[i] = name;
					changed = true;
				}
				return updated ?? refs;
			}
			settings.PinnedReferences = Update(settings.PinnedReferences);
			settings.FilterReferences = Update(settings.FilterReferences);
			settings.HiddenReferences = Update(settings.HiddenReferences);
			if (changed) settings.Save();
		}

		private void BranchName_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void RenameRemoteBranchCheckbox_Changed(object sender, RoutedEventArgs e)
		{
			SubmitButtonTitle = Translate(RenameRemote ? "Rename both" : "Rename");
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
