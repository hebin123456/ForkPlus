using System;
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
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	public partial class CreateTagWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;

		private readonly Tag[] _tags;

		private readonly Remote[] _remotes;

		private readonly IGitPoint _gitPoint;

		protected override bool IsSubmitAllowed
		{
			get
			{
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				string tagName = TagNameTextBox.Text.ToLower();
				if (string.IsNullOrEmpty(tagName))
				{
					return false;
				}
				string text = ReferenceNameValidator.Validate(tagName);
				if (text != null)
				{
					SetStatus(ForkPlusDialogStatus.Warning, text);
					return false;
				}
				if (_tags.AnyItem((Tag x) => x.Name.ToLower() == tagName))
				{
					SetStatus(ForkPlusDialogStatus.Warning, "Tag '" + TagNameTextBox.Text + "' already exists");
					return false;
				}
				return true;
			}
		}

		protected override string GetCommandPreview()
		{
			// 修复（2026-09-18，"新建标签弹窗没有 git 命令预览"）：名称未输入时此前返回 null，
			// 预览区整体隐藏——其他弹窗（checkout/fetch 等）打开即可见命令预览。改为空名时用
			// 占位符 <tag-name> 展示命令骨架，输入名称后即时替换为真实命令。
			string tagName = TagNameTextBox.Text;
			if (string.IsNullOrWhiteSpace(tagName))
			{
				tagName = "<tag-name>";
			}
			var parts = new System.Collections.Generic.List<string> { "git", "tag", "-a" };
			// WS：签名标签（git tag -s）在预览中同步展示
			if (SignCheckBox.IsChecked.GetValueOrDefault())
			{
				parts.Add("-s");
			}
			string message = TagMessageTextBox.Text;
			if (!string.IsNullOrEmpty(message))
			{
				parts.Add("-m");
				parts.Add(message.Contains(" ") ? "\"" + message + "\"" : message);
			}
			parts.Add(tagName);
			string commit = _gitPoint?.FriendlyName;
			if (!string.IsNullOrEmpty(commit))
			{
				parts.Add(commit);
			}
			string command = string.Join(" ", parts);
			if (PushCheckBox.IsChecked.GetValueOrDefault() && _remotes != null)
			{
				foreach (Remote remote in _remotes)
				{
					command += "\ngit push " + remote.Name + " refs/tags/" + tagName;
				}
			}
			return command;
		}

		public CreateTagWindow(GitModule gitModule, RepositoryReferences refs, Remote[] remotes, IGitPoint startPoint)
		{
			InitializeComponent();
			_gitModule = gitModule;
			_tags = refs.Tags;
			_remotes = remotes;
			_gitPoint = startPoint;
			GitPointView.Value = startPoint;
			base.DialogTitle = Translate("Create Tag");
			base.DialogDescription = Translate("Create annotated tag at the selected point");
			ReferenceTextBox tagNameTextBox = TagNameTextBox;
			ForkPlus.Git.Reference[] tags = _tags;
			tagNameTextBox.SetAutocompleteProvider(new ReferenceNameAutocompleteProvider(tags));
		PushCheckBox.Content = Translate((remotes.Length > 1) ? "Push to all remotes" : "Push");
		PushCheckBox.IsChecked = ForkPlusSettings.Default.CreateTag_Push;
		// WS：签名标签开关（git tag -s），持久化模式与 CreateTag_Push 一致
		SignCheckBox.Content = Translate("Sign");
		SignCheckBox.IsChecked = ForkPlusSettings.Default.CreateTag_Sign;
		RefreshButtonTitle();
			// InitializeComponent 期间 AddCommandPreview 已执行，但此时 TagNameTextBox 等控件尚未赋值，
			// 导致首次 RefreshCommandPreview 返回 null 折叠了预览。此处补刷一次以显示默认命令。
			RefreshCommandPreview();
		}

		protected override void OnSubmit()
		{
			RepositoryUserControl activeRepositoryUserControl = MainWindow.ActiveRepositoryUserControl;
			if (activeRepositoryUserControl == null)
			{
				return;
			}
			string tagName = TagNameTextBox.Text;
			string tagMessage = TagMessageTextBox.Text;
			bool push = PushCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.CreateTag_Push = push;
			bool sign = SignCheckBox.IsChecked.GetValueOrDefault();
			ForkPlusSettings.Default.CreateTag_Sign = sign;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			string name = Translate(push ? ("Create and push tag '" + tagName + "'") : ("Create tag '" + tagName + "'"));
			activeRepositoryUserControl.AddReferenceChange(name, delegate(JobMonitor monitor)
		{
			GitCommandResult result = PerformCreateTag(tagName, tagMessage, push, sign, monitor);
			base.Dispatcher.Post(delegate
			{
				Close(result);
			});
			return result;
		}, JobFlags.SaveToLog);
		}

		private void TagNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			UpdateSubmitButton();
			RefreshCommandPreview();
		}

		private void TagMessageTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private void PushCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshButtonTitle();
			RefreshCommandPreview();
		}

		private void SignCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			RefreshCommandPreview();
		}

		private GitCommandResult PerformCreateTag(string tagName, string tagMessage, bool push, bool sign, JobMonitor monitor)
		{
			base.Dispatcher.Post(delegate
			{
				SetStatus(ForkPlusDialogStatus.InProgress, "Creating '" + tagName + "'...");
			});
			GitCommandResult gitCommandResult = new CreateTagGitCommand().Execute(_gitModule, tagName, tagMessage, _gitPoint, monitor, sign);
			if (!gitCommandResult.Succeeded)
			{
				return gitCommandResult;
			}
			if (!push)
			{
				return gitCommandResult;
			}
			string tagFullReference = "refs/tags/" + tagName;
			Remote[] remotes = _remotes;
			foreach (Remote remote in remotes)
			{
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, "Pushing '" + tagName + "' to '" + remote.Name + "'...");
				});
				GitCommandResult gitCommandResult2 = new PushTagGitCommand().Execute(_gitModule, remote.Name, tagFullReference, monitor);
				if (!gitCommandResult2.Succeeded)
				{
					return gitCommandResult2;
				}
			}
			return gitCommandResult;
		}

		private void RefreshButtonTitle()
		{
			base.SubmitButtonTitle = Translate(PushCheckBox.IsChecked.GetValueOrDefault() ? "Create and Push" : "Create");
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
