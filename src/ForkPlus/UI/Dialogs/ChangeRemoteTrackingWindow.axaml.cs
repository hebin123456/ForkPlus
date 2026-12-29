using System;
using System.Collections.Generic;
using System.ComponentModel;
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
	public partial class ChangeRemoteTrackingWindow : ForkPlusDialogWindow
	{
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
				return new RemoteBranchItem(remoteBranch.Name, RemoteBranchItemType.RemoteBranch, remoteBranch, showIcon: true);
			}

			public static RemoteBranchItem CreateNoTrackingItem()
			{
				return new RemoteBranchItem(PreferencesLocalization.Current("No tracking"), RemoteBranchItemType.NoTracking);
			}

			public RemoteBranchItem(string title, RemoteBranchItemType type, [Null] RemoteBranch remoteBranch = null, bool showIcon = false)
			{
				Title = title;
				ShortName = remoteBranch?.ShortName ?? Title;
				ItemType = type;
				RemoteBranch = remoteBranch;
				IconVisibility = showIcon;
			}
		}

		public enum RemoteBranchItemType
		{
			RemoteBranch,
			Separator,
			NoTracking
		}

		private readonly RepositoryUserControl _repository;
		private readonly GitModule _gitModule;

		private bool HasRepository => _gitModule != null && ReferenceEquals(_repository?.GitModule, _gitModule);

		private readonly LocalBranch _localBranch;

		private readonly RepositoryReferences _references;

		private RemoteBranchItem Selection => RemoteBranchesComboBox?.SelectedItem as RemoteBranchItem;

		// A cleared selection or a missing upstream is not consent to remove tracking.
		protected override bool IsSubmitAllowed => HasRepository && base.IsSubmitAllowed && (Selection?.ItemType switch
		{
			RemoteBranchItemType.NoTracking => !string.IsNullOrEmpty(_localBranch.UpstreamFullReference),
			RemoteBranchItemType.RemoteBranch => Selection.RemoteBranch != null
				&& _localBranch.UpstreamFullReference != Selection.RemoteBranch.FullReference,
			_ => false
		});

		protected override string GetCommandPreview()
		{
			if (!IsSubmitAllowed) return null;
			return UpdateTrackingReferenceGitCommand.Preview(_localBranch.Name, Selection.RemoteBranch?.FullReference);
		}

		public ChangeRemoteTrackingWindow(GitModule gitModule, LocalBranch localBranch, RepositoryReferences references)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, localBranch, references) { }

		internal ChangeRemoteTrackingWindow(RepositoryUserControl repository, GitModule gitModule, LocalBranch localBranch, RepositoryReferences references)
		{
			_repository = repository;
			_gitModule = gitModule;
			_localBranch = localBranch;
			_references = references;
			InitializeComponent();
			base.DialogTitle = PreferencesLocalization.Current("Change tracking reference");
			base.DialogDescription = PreferencesLocalization.Current("Choose the remote branch this local branch should follow.");
			base.SubmitButtonTitle = PreferencesLocalization.Current("Change");
			GitPointView.Value = _localBranch;
			Refresh();
			UpdateSubmitButton();
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			RemoteBranch trackingReference = Selection.RemoteBranch;
			string name = PreferencesLocalization.Current((trackingReference == null) ? "Remove tracking reference" : "Update tracking reference");
			string message = PreferencesLocalization.Current((trackingReference == null) ? "Removing tracking reference..." : "Updating tracking reference...");
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, message);
			_repository.JobQueue.Add(name, delegate(JobMonitor monitor)
			{
				GitCommandResult updateTrackingResult = new UpdateTrackingReferenceGitCommand().Execute(_gitModule, _localBranch, trackingReference, monitor);
				base.Dispatcher.Post(delegate
				{
					Close(updateTrackingResult);
				});
			}, JobFlags.SaveToLog);
		}

		private void RemoteBranchesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			bool remove = Selection?.ItemType == RemoteBranchItemType.NoTracking
				&& !string.IsNullOrEmpty(_localBranch.UpstreamFullReference);
			NoTrackingHint.IsVisible = remove;
			SubmitButtonTitle = PreferencesLocalization.Current(remove ? "Stop tracking" : "Change");
			SetStatus(ForkPlusDialogStatus.None, null);
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void Refresh()
		{
			RemoteBranchItem remoteBranchItem = RemoteBranchItem.CreateNoTrackingItem();
			RemoteBranchItem[] array = _references.RemoteBranches.Map((RemoteBranch x) => RemoteBranchItem.CreateRemoteBranchItem(x));
			List<RemoteBranchItem> list = new List<RemoteBranchItem>(array.Length + 1);
			list.Add(remoteBranchItem);
			list.AddRange(array);
			RemoteBranchesComboBox.ItemsSource = list;
			string upstreamFullReference = _localBranch.UpstreamFullReference;
			if (!string.IsNullOrEmpty(upstreamFullReference))
			{
				RemoteBranchesComboBox.SelectedItem = IReadOnlyListExtensions.FirstItem(array, (RemoteBranchItem x) => x.RemoteBranch.FullReference == upstreamFullReference);
				if (Selection == null)
					SetStatus(ForkPlusDialogStatus.Warning, "The upstream is missing. Choose a branch or stop tracking.");
			}
			else
			{
				RemoteBranchesComboBox.SelectedItem = remoteBranchItem;
			}
		}

	}
}
