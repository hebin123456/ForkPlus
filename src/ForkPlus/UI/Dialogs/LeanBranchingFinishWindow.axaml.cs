using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Markup;
using ForkPlus.Biturbo;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Git.Commands.LeanBranching;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class LeanBranchingFinishWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly GitModule _module;
		private readonly LocalBranch _source;
		private readonly LocalBranch _target;
		private readonly RemoteBranch _upstream;
		private bool _ready;
		private bool _advanceTarget;
		private MergeType _mergeType;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && _ready;

		public LeanBranchingFinishWindow(RepositoryUserControl repositoryUserControl)
		{
			_repositoryUserControl = repositoryUserControl;
			_module = repositoryUserControl.GitModule;
			InitializeComponent();
			DialogTitle = Translate("Finish Branch");
			SubmitButtonTitle = Translate("Finish");
			var refs = repositoryUserControl.RepositoryData?.References;
			_source = refs?.ActiveBranch;
			_target = _module == null ? null : refs?.LocalMain(_module);
			_upstream = _target == null ? null : refs.Upstream(_target);
			CurrentBranchGitPointView.Value = _source;
			MainBranchGitPointView.Value = _target;
			if (_source != null && _target != null)
				DialogDescription = PreferencesLocalization.FormatCurrent("Finish '{0}' and merge it into '{1}'", _source.Name, _target.Name);
			_ready = PrepareMerge(refs);
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		// Compute the decision once from the same refs as the form. Footer updates must
		// not repeat history queries or overwrite progress text during the merge.
		private bool PrepareMerge(RepositoryReferences refs)
		{
			bool Warn(string message)
			{
				SetStatus(ForkPlusDialogStatus.Warning, message);
				return false;
			}

			var cache = _repositoryUserControl.CommitGraphCache;
			if (_source == null || _target == null || _source.Name == _target.Name || cache == null)
				return Warn(Translate("Repository changed. Reopen the dialog."));
			if (_upstream == null)
				return Warn(PreferencesLocalization.FormatCurrent("No upstream is configured for '{0}'.", _target.Name));

			var count = new GetBehindAheadCountGitCommand();
			var sourceUpstream = refs.Upstream(_source);
			if (sourceUpstream != null)
			{
				var sourceSync = count.Execute(_module, _source.Sha, sourceUpstream.Sha, cache);
				if (!sourceSync.Succeeded) return Warn(Translate("Preview unavailable"));
				if (sourceSync.Result.Right > 0)
					return Warn(PreferencesLocalization.FormatCurrent("You must sync '{0}' first", _source.Name));
			}
			var targetSync = count.Execute(_module, _target.Sha, _upstream.Sha, cache);
			if (!targetSync.Succeeded) return Warn(Translate("Preview unavailable"));
			if (!targetSync.Result.AreInSync())
				return Warn(PreferencesLocalization.FormatCurrent("You must checkout and sync '{0}' first", _target.Name));

			_advanceTarget = targetSync.Result.Right > 0;
			var changes = count.Execute(_module, _source.Sha, _advanceTarget ? _upstream.Sha : _target.Sha, cache);
			if (!changes.Succeeded) return Warn(Translate("Preview unavailable"));
			if (!changes.Result.AreInSync())
				return Warn(PreferencesLocalization.FormatCurrent("You must sync '{0}' with '{1}' first", _source.Name, _target.Name));

			_mergeType = !_module.Settings.LeanBranchingNoFastForward && changes.Result.Left == 1
				? MergeType.FastForward : MergeType.NoFastForward;
			return true;
		}

		protected override string GetCommandPreview()
		{
			if (!_ready) return null;
			var lines = new System.Collections.Generic.List<string>();
			if (_advanceTarget)
				lines.Add("git update-ref " + _target.FullReference + " " + _target.UpstreamFullReference);
			lines.Add("git checkout " + _target.Name);
			lines.Add((_mergeType == MergeType.NoFastForward ? "git merge --no-ff " : "git merge ") + _source.Name);
			return string.Join("\n", lines);
		}

		private static bool Unchanged(Branch displayed, Branch current) =>
			current != null && displayed.FullReference == current.FullReference && displayed.Sha == current.Sha;

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			var refs = _repositoryUserControl.RepositoryData?.References;
			var target = _module == _repositoryUserControl.GitModule ? refs?.LocalMain(_module) : null;
			if (!Unchanged(_target, target) || !Unchanged(_source, refs.ActiveBranch) || !Unchanged(_upstream, refs.Upstream(target)))
			{
				_ready = false;
				UpdateSubmitButton();
				RefreshCommandPreview();
				SetStatus(ForkPlusDialogStatus.Warning, "Repository changed. Reopen the dialog.");
				return;
			}
			var submodules = _repositoryUserControl.SubmodulesToUpdate();
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Finishing {0}...", _source.Name));
			_repositoryUserControl.JobQueue.Add(PreferencesLocalization.FormatCurrent("Finish '{0}'", _source.Name), monitor =>
			{
				void Progress(string text) => Dispatcher.Post(() => SetStatus(ForkPlusDialogStatus.InProgress, text));
				void Done(GitCommandResult result) => Dispatcher.Post(() => Close(result));
				if (_advanceTarget)
				{
					Progress(PreferencesLocalization.FormatCurrent("Fast-forward '{0}' to '{1}'", _target.Name, _upstream.Name));
					var advance = new FastForwardGitCommand().Execute(_module, _target, monitor);
					if (!advance.Succeeded) { Done(advance); return; }
				}
				if (monitor.IsCanceled) { Done(GitCommandResult.Failure(new GitCommandError.Cancelled())); return; }
				Progress(Translate("Checkout..."));
				var checkout = new CheckoutBranchGitCommand().Execute(_module, _target, monitor);
				if (!checkout.Succeeded) { Done(checkout); return; }
				if (monitor.IsCanceled) { Done(GitCommandResult.Failure(new GitCommandError.Cancelled())); return; }

				Progress(PreferencesLocalization.FormatCurrent("Merging into '{0}'...", _target.Name));
				var result = new MergeGitCommand().Execute(_module, _source, _mergeType, refs, monitor);
				if (result.Succeeded && !monitor.IsCanceled && submodules.Length > 0)
				{
					Progress(Translate("Updating submodules..."));
					var update = new UpdateSubmodulesGitCommand().Execute(_module, submodules, monitor);
					if (!update.Succeeded) { Done(update); return; }
				}
				Done(result);
			}, JobFlags.SaveToLog);
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
