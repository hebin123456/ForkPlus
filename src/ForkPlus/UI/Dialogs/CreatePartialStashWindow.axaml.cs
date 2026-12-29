using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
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
	public partial class CreatePartialStashWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		private readonly RepositoryUserControl _repositoryUserControl;

		private bool HasRepository => _gitModule != null && ReferenceEquals(_repositoryUserControl?.GitModule, _gitModule);

		protected override bool IsSubmitAllowed => HasRepository && base.IsSubmitAllowed && GetFirstSelectedFile() != null;

		public CreatePartialStashWindow(GitModule gitModule, ChangedFile[] filesToStash, ChangedFile[] allChangedFiles)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, filesToStash, allChangedFiles)
		{
		}

		public CreatePartialStashWindow(RepositoryUserControl repositoryUserControl, GitModule gitModule, ChangedFile[] filesToStash, ChangedFile[] allChangedFiles)
		{
			_repositoryUserControl = repositoryUserControl;
			_gitModule = gitModule;
			InitializeComponent();
			base.DialogTitle = Translate("Save stash");
			base.DialogDescription = Translate("Save your local modifications to a new stash. BOTH staged and unstaged changes will be stashed");
			base.SubmitButtonTitle = Translate("Save Stash");
			ResizeMode = ResizeMode.CanResizeWithGrip;
			StashMessageTextBox.Placeholder = Translate("Stash message (optional)");
			HashSet<string> hashSet = new HashSet<string>();
			List<PartialStashFileViewModel> list = new List<PartialStashFileViewModel>();
			foreach (ChangedFile changedFile in allChangedFiles)
			{
				string filePath = changedFile.Path;
				if (!hashSet.Contains(filePath))
				{
					hashSet.Add(filePath);
					bool selected = filesToStash.ContainsItem((ChangedFile x) => x.Path == filePath);
					list.Add(new PartialStashFileViewModel(changedFile, filePath, selected));
				}
			}
			list.Sort((PartialStashFileViewModel x, PartialStashFileViewModel y) => NaturalStringComparer.Instance.Compare(x.FilePath, y.FilePath));
			PartialStashListBox.ItemsSource = list;
			PartialStashFileViewModel firstSelectedFile = GetFirstSelectedFile();
			if (firstSelectedFile != null)
			{
				PartialStashListBox.ScrollIntoView(firstSelectedFile);
			}
			AiGenerateStashNameButton.RefreshVisibility();
			global::Avalonia.Controls.ToolTip.SetTip(AiGenerateStashNameButton,Translate("Use AI to generate a stash message"));
			UpdateSubmitButton();
			base.Dispatcher.Post(delegate
			{
				StashMessageTextBox.Focus();
			});
		RefreshCommandPreview();
	}

		private void AiGenerateStashNameButton_Click(object sender, RoutedEventArgs e)
		{
			var selectedPaths = new List<string>();
			foreach (PartialStashFileViewModel item in (IEnumerable)PartialStashListBox.Items)
			{
				if (item.Selected)
				{
					selectedPaths.Add(item.FilePath);
				}
			}
			AiStashMessageHelper.Generate(this, _gitModule, AiGenerateStashNameButton, StashMessageTextBox, selectedPaths);
		}

		private void FileCheckBox_Changed(object sender, RoutedEventArgs e)
	{
		// Migration note（迁移回归修复，2026-09-05 E2E 模块14 探针实证）：
		// WPF 下 Checked/Unchecked 触发时 TwoWay 绑定已把 IsChecked 写回
		// ViewModel.Selected；Avalonia 的 IsCheckedChanged 先于绑定回写触发——
		// 此时从 VM 读到的是旧值，导致取消全部勾选后提交按钮仍启用、命令预览
		// 仍显示旧文件集（OnSubmit 读 VM 又会 stash 错误的文件集合）。
		// 故此处直接读 CheckBox.IsChecked 同步推回 VM，消除对绑定回写时序的依赖。
		if (sender is CheckBox checkBox && checkBox.DataContext is PartialStashFileViewModel viewModel)
		{
			viewModel.Selected = checkBox.IsChecked == true;
		}
		UpdateSubmitButton();
		RefreshCommandPreview();
	}

	private void StashMessage_TextChanged(object sender, TextChangedEventArgs e)
	{
		RefreshCommandPreview();
	}

		protected override string GetCommandPreview()
	{
		List<string> files = new List<string>();
		foreach (PartialStashFileViewModel item in (IEnumerable)PartialStashListBox.Items)
		{
			if (item.Selected)
			{
				files.Add(item.FilePath);
			}
		}
		if (files.Count == 0)
		{
			return null;
		}
		List<string> parts = new List<string> { "git", "stash", "push" };
		string stashMessage = StashMessageTextBox.Text;
		if (!string.IsNullOrWhiteSpace(stashMessage))
		{
			string quoted = stashMessage.IndexOf(' ') >= 0 ? ("\"" + stashMessage + "\"") : stashMessage;
			parts.Add("-m");
			parts.Add(quoted);
		}
		parts.Add("--");
		foreach (string f in files)
		{
			parts.Add(f.IndexOf(' ') >= 0 ? ("\"" + f + "\"") : f);
		}
		return string.Join(" ", parts);
	}

	protected override void OnSubmit()
	{
			if (!IsSubmitAllowed) return;
		List<ChangedFile> filesToStash = new List<ChangedFile>();
			foreach (PartialStashFileViewModel item in (IEnumerable)PartialStashListBox.Items)
			{
				if (item.Selected)
				{
					filesToStash.Add(item.ChangedFile);
				}
			}
			string stashMessage = (string.IsNullOrWhiteSpace(StashMessageTextBox.Text) ? null : StashMessageTextBox.Text);
			DisableEditableControls();
			SetStatus(ForkPlusDialogStatus.InProgress, "Stashing...");
			_repositoryUserControl.JobQueue.Add(Translate("Partial stash"), delegate(JobMonitor monitor)
			{
				GitCommandResult result = new SaveStashGitCommand().Execute(_gitModule, stashMessage, filesToStash.ToArray(), monitor);
				base.Dispatcher.Post(delegate
				{
					Close(result);
				});
			}, JobFlags.SaveToLog);
		}

		private PartialStashFileViewModel GetFirstSelectedFile()
		{
			foreach (PartialStashFileViewModel item in (IEnumerable)PartialStashListBox.Items)
			{
				if (item.Selected)
				{
					return item;
				}
			}
			return null;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
