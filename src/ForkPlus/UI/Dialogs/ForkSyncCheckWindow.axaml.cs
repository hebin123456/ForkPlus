using System;
using System.Linq;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class ForkSyncCheckWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;
		private readonly GitModule _module;
		private readonly Remote _upstreamRemote;
		private readonly LocalBranch _localBranch;
		private readonly string _branchName;
		private ForkSyncStatus? _status;
		private bool _offersPull;

		public ForkSyncCheckWindow(RepositoryUserControl repositoryUserControl, Remote upstreamRemote,
			LocalBranch localBranch, string branchName, ForkSyncStatus? status)
		{
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl.GitModule;
			_upstreamRemote = upstreamRemote;
			_localBranch = localBranch;
			_branchName = branchName;
			_status = status;
			InitializeComponent();
			DialogTitle = PreferencesLocalization.Current("Remote Sync Status");
			DialogDescription = localBranch.Name + "  ←  " + upstreamRemote.Name + "/" + branchName;
			Closed += (_, _) => SetIcon(null);
			ConfigureForStatus();
		}

		protected override bool IsSubmitAllowed => _status.HasValue && base.IsSubmitAllowed;

		public void UpdateResult(ForkSyncStatus status)
		{
			_status = status;
			ConfigureForStatus();
			UpdateSubmitButton();
		}

		private void ConfigureForStatus()
		{
			bool checking = !_status.HasValue;
			CheckProgress.IsVisible = CheckProgress.IsIndeterminate = checking;
			Details.IsVisible = !checking;
			ShowSubmitButton = !checking;
			_offersPull = false;
			ShowCancelButton = checking;
			CancelButtonTitle = PreferencesLocalization.Current("Cancel");
			SubmitButtonTitle = PreferencesLocalization.Current("OK");
			ActionHint.IsVisible = false;
			if (checking)
			{
				SetIcon(null);
				StatusText.Text = PreferencesLocalization.Current("Checking... Please wait.");
				return;
			}

			var (title, description, icon) = _status.Value switch
			{
				ForkSyncStatus.SafeToPush => ("Safe to push",
					"The local branch already contains all commits from the checked branch.", SuccessIcon),
				ForkSyncStatus.ShouldSyncNoConflict => ("Recommended to sync",
					"The remote branch has new commits. No merge conflicts were detected.", WarningIcon),
				ForkSyncStatus.MustSyncWithConflict => ("Conflicts detected",
					"Pull the remote changes and resolve conflicts before pushing.", ErrorIcon),
				ForkSyncStatus.NoUpstreamBranch => ("Upstream branch not found",
					"Check the remote and branch name, then try again.", WarningIcon),
				_ => ("Unable to determine sync status",
					"Check the remote changes manually before pushing.", WarningIcon)
			};
			SetIcon(icon);
			StatusText.Text = PreferencesLocalization.Current(title);
			DetailText.Text = PreferencesLocalization.Current(description);
			if (_status is ForkSyncStatus.ShouldSyncNoConflict or ForkSyncStatus.MustSyncWithConflict)
			{
				_offersPull = FindPullSource() != null;
				ShowCancelButton = _offersPull;
				if (_offersPull)
					SubmitButtonTitle = PreferencesLocalization.Current("Pull...");
			}
		}

		// The context menu can inspect any local branch. Pull always changes
		// the active branch, so never fall back to its default tracking remote.
		private RemoteBranch FindPullSource()
		{
			var data = _repositoryUserControl.RepositoryData;
			if (_repositoryUserControl.GitModule != _module || data?.References?.ActiveBranch?.FullReference != _localBranch.FullReference)
			{
				ActionHint.Text = PreferencesLocalization.Current("Switch to the checked local branch before pulling.");
			}
			else
			{
				var source = data.References.RemoteBranches?.FirstOrDefault(branch =>
					branch.Remote == _upstreamRemote.Name && branch.ShortName == _branchName);
				if (source != null && data.Remotes?.Items?.Any(r => r.Name == _upstreamRemote.Name) == true)
					return source;
				ActionHint.Text = PreferencesLocalization.Current("The checked remote branch is no longer available. Check again.");
			}
			ActionHint.IsVisible = true;
			return null;
		}

		private void SetIcon(Uri uri)
		{
			var old = StatusIcon.Source as Bitmap;
			StatusIcon.Source = null;
			old?.Dispose();
			StatusIcon.IsVisible = uri != null;
			if (uri == null) return;
			using var stream = AssetLoader.Open(uri);
			StatusIcon.Source = new Bitmap(stream);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (!ShowCancelButton && e.Key == Key.Escape)
			{
				e.Handled = true;
				OnCancel();
				return;
			}
			base.OnKeyDown(e);
		}

		protected override void OnSubmit()
		{
			if (!_status.HasValue) return;
			if (_offersPull)
			{
				var source = FindPullSource();
				if (source == null)
				{
					ConfigureForStatus();
					return;
				}
				RepositoryUserControl.Commands.ShowPullWindow.Execute(_repositoryUserControl, source);
			}
			base.OnSubmit();
		}
	}
}
