using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.Dialogs;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.UserControls
{
	public partial class MergeConflictUserControl : UserControl
	{
		private RepositoryUserControl _repositoryUserControl;

		private DiffContent _fileContent;

		private RepositoryState _repositoryState;

		private ChangedFile _changedFile;

		private readonly AiConflictResolution _aiResolution = new();

		private GitModule GitModule => _repositoryUserControl.GitModule;

		public MergeConflictUserControl()
		{
			InitializeComponent();
			Unloaded += (_, _) => _aiResolution.Cancel();
			PreferencesLocalization.Apply(this, ForkPlusSettings.Default.UiLanguage);
			LocalGitPointView.CustomFontStyle = true;
			RemoteGitPointView.CustomFontStyle = true;
		}

		public void SetConflict(RepositoryUserControl repositoryUserControl, DiffContent fileContent, RepositoryState repositoryState, ChangedFile changedFile, bool resolved)
		{
			// Status refreshes recreate ChangedFile instances for the same path while a request is running.
			if (resolved || _repositoryUserControl != repositoryUserControl || _changedFile?.Path != changedFile.Path)
				_aiResolution.Cancel();
			_repositoryUserControl = repositoryUserControl;
			_fileContent = fileContent;
			_repositoryState = repositoryState;
			_changedFile = changedFile;
			FileIcon.Source = IconTools.GetImageSourceForExtension(Path.GetExtension(changedFile.Path));
			FileNameTextBlock.FilePath = changedFile.Path;
			global::Avalonia.Controls.ToolTip.SetTip(FileNameTextBlock,changedFile.Path);
			FileDiffControl.RepositoryUserControl = repositoryUserControl;
			// AI Resolve 按钮：仅在 AI 配置完毕且未解决时显示
			if (!resolved && OpenAiService.IsAiReviewConfigured() && IsMergeAllowed(changedFile))
			{
				AiResolveButton.Show();
			}
			else
			{
				AiResolveButton.Collapse();
			}
			if (resolved)
			{
				Path.GetFileName(changedFile.Path);
				ConflictVersionsContainer.Collapse();
				ConflictResolvedContainer.Show();
				GitCommandResult<DiffContent> gitCommandResult = new GetWorkingDirectoryFileChangesGitCommand().Execute(GitModule, changedFile, null, ForkPlusSettings.Default.DiffContextSize, GitModule.Settings.TabWidth, ForkPlusSettings.Default.DiffIgnoreWhitespaces, ForkPlusSettings.Default.DiffShowEntireFile, loadLargeUntrackedFiles: false, resolvedConflict: true);
				FileDiffControl.Content = GitCommandResult<DiffContent>.Success(gitCommandResult.Result);
				return;
			}
			ConflictVersionsContainer.Show();
			ConflictResolvedContainer.Collapse();
			if (IsMergeAllowed(changedFile))
			{
				LocalCheckBox.IsChecked = true;
				RemoteCheckBox.IsChecked = true;
			}
			else
			{
				LocalCheckBox.IsChecked = false;
				RemoteCheckBox.IsChecked = false;
			}
			UpdateResolveButton();
			IGitPoint localGitPoint = MergeConflictRepositoryStateHelper.GetLocalGitPoint(repositoryState);
			IGitPoint remoteGitPoint = MergeConflictRepositoryStateHelper.GetRemoteGitPoint(repositoryState);
			UpdateMergeConflictDetails(_changedFile.Status, LocalChangeTypeImage, LocalChangeTypeTextBlock, LocalGitPointView, localGitPoint);
			UpdateMergeConflictDetails(_changedFile.WorkingDirectoryStatus, RemoteChangeTypeImage, RemoteChangeTypeTextBlock, RemoteGitPointView, remoteGitPoint);
			GitModule gitModule = repositoryUserControl.GitModule;
			string srcSha = GetSha(remoteGitPoint);
			string dstSha = GetSha(localGitPoint);
			repositoryUserControl.JobQueue.Add(PreferencesLocalization.Current("GetConflictDetails"), delegate
			{
				GetConflictFileModificationsGitCommand.ConflictModifications fileModificationsResponse = new GetConflictFileModificationsGitCommand().Execute(gitModule, repositoryState, srcSha, dstSha, changedFile.Path);
				base.Dispatcher.Invoke(delegate
				{
					UpdateRevisionsListBox(DstRevisionsListBox, DstSeparator, fileModificationsResponse.DstRevisions);
					UpdateRevisionsListBox(SrcRevisionsListBox, SrcSeparator, fileModificationsResponse.SrcRevisions);
				});
			}, JobFlags.Hidden);
		}

		[Null]
		private static string GetSha(IGitPoint gitPoint)
		{
			if (gitPoint is ForkPlus.Git.Reference { Sha: var sha })
			{
				return sha.ToString();
			}
			return null;
		}

		private static void UpdateRevisionsListBox(ListBox listBox, Separator separator, Revision[] revisions)
		{
			MergeRevisionViewModel[] array = revisions.Map((Revision x) => new MergeRevisionViewModel(x));
			if (array.Length != 0)
			{
				listBox.Show();
				listBox.ItemsSource = array;
				separator.Show();
			}
			else
			{
				listBox.Collapse();
				separator.Collapse();
			}
		}

		private static void UpdateMergeConflictDetails(StatusType statusType, Image statusImage, TextBlock changeTypeTextBlock, GitPointView gitPointView, IGitPoint gitPoint)
		{
			statusImage.Source = statusType.GetConflictImageSource();
			global::Avalonia.Controls.ToolTip.SetTip(statusImage,statusType.ToFriendlyName());
			changeTypeTextBlock.Text = statusType.ToFriendlyName();
			gitPointView.Value = gitPoint;
			global::Avalonia.Controls.ToolTip.SetTip(gitPointView,gitPoint?.FriendlyName);
		}

		private void StageButton_Click(object sender, RoutedEventArgs e)
		{
			// v3.8.3：链式访问可能 NRE
			if (_changedFile != null && _repositoryUserControl?.Content?.CommitUserControl != null)
			{
				_repositoryUserControl.Content.CommitUserControl.StageSelectedFiles();
			}
		}

		private void AiResolveButton_Click(object sender, RoutedEventArgs e)
		{
			var repository = _repositoryUserControl;
			var file = _changedFile;
			_aiResolution.Start(repository, file, AiResolveButton, () => _changedFile?.Path == file.Path && _repositoryUserControl == repository,
				result =>
				{
					if (!result.Succeeded)
						new ErrorWindow(repository, result.Error).ShowDialog();
					else
						repository.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
				});
		}

		private void MergeCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			UpdateResolveButton();
		}

		private void ResolveButton_Click(object sender, RoutedEventArgs e)
		{
			if (_changedFile == null)
			{
				return;
			}
			if (LocalCheckBox.IsChecked.GetValueOrDefault() && RemoteCheckBox.IsChecked.GetValueOrDefault())
			{
				Log.Info("Merge conflict in '" + _changedFile.Path + "' using merge tool");
				Log.Info($"Local change type: {_changedFile.Status}");
				Log.Info($"Remote change type: {_changedFile.WorkingDirectoryStatus}");
				if (_changedFile.Status == StatusType.Deleted || _changedFile.WorkingDirectoryStatus == StatusType.Deleted)
				{
					Log.Warn("Cannot merge a conflict when one of files is deleted.");
				}
				else
				{
					new ShowSideBySideMergeWindowCommand().Execute(_repositoryUserControl, _repositoryState, _changedFile);
				}
			}
			else if (LocalCheckBox.IsChecked.GetValueOrDefault())
			{
				GitCommandResult gitCommandResult = ((!(_changedFile is SubmoduleChangedFile changedFile) || !(_fileContent is SubmoduleDiffContent submoduleDiffContent)) ? new ResolveConflictGitCommand().Execute(GitModule, _changedFile, UnmergedFileVersionType.Local) : new ResolveConflictGitCommand().Execute(GitModule, changedFile, submoduleDiffContent.DstSha));
				if (!gitCommandResult.Succeeded)
				{
					new ErrorWindow(_repositoryUserControl, gitCommandResult.Error).ShowDialog();
				}
				_repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
			}
			else if (RemoteCheckBox.IsChecked.GetValueOrDefault())
			{
				GitCommandResult gitCommandResult2 = ((!(_changedFile is SubmoduleChangedFile changedFile2) || !(_fileContent is SubmoduleDiffContent submoduleDiffContent2)) ? new ResolveConflictGitCommand().Execute(GitModule, _changedFile, UnmergedFileVersionType.Remote) : new ResolveConflictGitCommand().Execute(GitModule, changedFile2, submoduleDiffContent2.SrcSha));
				if (!gitCommandResult2.Succeeded)
				{
					new ErrorWindow(_repositoryUserControl, gitCommandResult2.Error).ShowDialog();
				}
				_repositoryUserControl.InvalidateAndRefresh(SubDomain.Status, null, RepositoryViewMode.CommitViewMode);
			}
		}

		private void ResolveInExternalMergerButton_Click(object sender, RoutedEventArgs e)
		{
			if (_changedFile == null || !LocalCheckBox.IsChecked.GetValueOrDefault() || !RemoteCheckBox.IsChecked.GetValueOrDefault())
			{
				return;
			}
			if (!IsMergeAllowed(_changedFile))
			{
				Log.Warn("Cannot merge a conflict when one of files is deleted.");
				return;
			}
			List<ExternalTool> list = ExternalToolManager.RevealAvailableMergeTools().Filter((ExternalTool x) => x.IsVisible);
			if (list.Count > 0)
			{
				ExternalTool mergeTool = list.FirstItemStruct((ExternalTool x) => x.IsPrimary) ?? list[0];
				RepositoryUserControl.Commands.RunExternalMergeTool.Execute(_repositoryUserControl, _changedFile.Path, mergeTool);
			}
		}

		private void UpdateResolveButton()
		{
			// v3.8.3：CheckBox 可能在 SetConflict 完成前被操作，_changedFile 可能为 null
			if (_changedFile == null)
			{
				return;
			}
			ResolveInExternalMergerButton.Hide();
			ResolveInExternalMergerDropdownButton.Collapse();
			if (LocalCheckBox.IsChecked.GetValueOrDefault() && RemoteCheckBox.IsChecked.GetValueOrDefault())
			{
				if (IsMergeAllowed(_changedFile))
				{
					ResolveButton.Content = PreferencesLocalization.Current("Merge");
					ResolveButton.Enable();
					List<ExternalTool> list = ExternalToolManager.RevealAvailableMergeTools().Filter((ExternalTool x) => x.IsVisible);
					if (list.Count > 0)
					{
						ResolveInExternalMergerButton.Show();
						ExternalTool externalTool = list.FirstItemStruct((ExternalTool x) => x.IsPrimary) ?? list[0];
						ResolveInExternalMergerButton.Content = PreferencesLocalization.FormatCurrent("Merge in {0}", externalTool.Name);
						if (list.Count > 1)
						{
{							global::ForkPlus.UI.WpfCompat.StyleCompat.SetStyle(ResolveInExternalMergerButton, global::ForkPlus.UI.Theme.CommitUserControl.CommitButtonVisibleDropdownStyle);
}							ResolveInExternalMergerDropdownButton.Show();
						}
						else
						{
{							global::ForkPlus.UI.WpfCompat.StyleCompat.SetStyle(ResolveInExternalMergerButton, global::ForkPlus.UI.Theme.CommitUserControl.CommitButtonHiddenDropdownStyle);
}							ResolveInExternalMergerDropdownButton.Collapse();
						}
					}
				}
				else
				{
					ResolveButton.Content = PreferencesLocalization.Current("Select version to resolve with");
					ResolveButton.Disable();
				}
			}
			else if (LocalCheckBox.IsChecked.GetValueOrDefault())
			{
				ResolveButton.Content = ((_changedFile.Status == StatusType.Deleted) ? PreferencesLocalization.Current("Delete file") : PreferencesLocalization.FormatCurrent("Choose {0}", LocalGitPointView.Value.FriendlyName));
				ResolveButton.Enable();
			}
			else if (RemoteCheckBox.IsChecked.GetValueOrDefault())
			{
				ResolveButton.Content = ((_changedFile.WorkingDirectoryStatus == StatusType.Deleted) ? PreferencesLocalization.Current("Delete file") : PreferencesLocalization.FormatCurrent("Choose {0}", RemoteGitPointView.Value.FriendlyName));
				ResolveButton.Enable();
			}
			else
			{
				ResolveButton.Content = PreferencesLocalization.Current("Merge");
				ResolveButton.Disable();
			}
		}

		private static bool IsMergeAllowed(ChangedFile unmergedFile)
		{
			if (unmergedFile.Status != StatusType.Deleted)
			{
				return unmergedFile.WorkingDirectoryStatus != StatusType.Deleted;
			}
			return false;
		}

		private void ShaButton_Click(object sender, RoutedEventArgs e)
		{
			// v3.8.3：_repositoryUserControl 和 _changedFile 可能为 null
			if (sender is Button { DataContext: MergeRevisionViewModel dataContext }
				&& _repositoryUserControl != null && _changedFile != null)
			{
				_repositoryUserControl.ActivateRevisionView();
				_repositoryUserControl.SelectRevision(dataContext.Sha, _changedFile.Path);
			}
		}

		private void ResolveInExternalMergerDropdownButtonContextMenu_Opened(object sender, RoutedEventArgs e)
		{
			ContextMenu contextMenu = sender as ContextMenu;
			contextMenu.Items.Clear();
			if (_changedFile == null)
			{
				return;
			}
			List<ExternalTool> list = ExternalToolManager.RevealAvailableMergeTools().Filter((ExternalTool x) => x.IsVisible);
			if (list.Count < 2 || !LocalCheckBox.IsChecked.GetValueOrDefault() || !RemoteCheckBox.IsChecked.GetValueOrDefault())
			{
				return;
			}
			if (!IsMergeAllowed(_changedFile))
			{
				Log.Warn("Cannot merge a conflict when one of files is deleted.");
				return;
			}
			foreach (ExternalTool mergeTool in list)
			{
				MenuItem newItem = RepositoryUserControl.Commands.RunExternalMergeTool.CreateMenuItem(mergeTool.Name ?? "", delegate
				{
					RepositoryUserControl.Commands.RunExternalMergeTool.Execute(_repositoryUserControl, _changedFile.Path, mergeTool);
				}, isEnabled: true, null, mergeTool.IsPrimary);
				contextMenu.Items.Add(newItem);
			}
		}

	}
}
