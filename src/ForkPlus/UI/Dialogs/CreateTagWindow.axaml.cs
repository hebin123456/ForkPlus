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
		private readonly RepositoryUserControl _repository;
		private readonly GitModule _gitModule;

		private bool HasRepository => _gitModule != null && ReferenceEquals(_repository?.GitModule, _gitModule);

		private readonly Tag[] _tags;

		private readonly Remote[] _remotes;

		private readonly IGitPoint _gitPoint;

		protected override bool IsSubmitAllowed
		{
			get
			{
				if (!HasRepository || !base.IsSubmitAllowed) return false;
				SetStatus(ForkPlusDialogStatus.None, string.Empty);
				string tagName = TagNameTextBox.Text;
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
				if (_tags.AnyItem((Tag x) => string.Equals(x.Name, tagName, StringComparison.OrdinalIgnoreCase)))
				{
					SetStatus(ForkPlusDialogStatus.Warning, PreferencesLocalization.FormatCurrent("Tag '{0}' already exists", tagName));
					return false;
				}
				return true;
			}
		}

		protected override string GetCommandPreview()
		{
			if (!HasRepository || _gitPoint == null) return null;
			string name = TagNameTextBox.Text;
			if (string.IsNullOrWhiteSpace(name)) name = "<tag-name>";
			else if (ReferenceNameValidator.Validate(name) != null) return null;

			string command = CreateTagGitCommand.Preview(name, _gitPoint, SignCheckBox.IsChecked == true);
			if (PushCheckBox.IsChecked == true)
				foreach (var remote in _remotes)
					command += "\ngit push " + remote.Name + " refs/tags/" + name;
			return command;
		}

		public CreateTagWindow(GitModule gitModule, RepositoryReferences refs, Remote[] remotes, IGitPoint startPoint)
			: this(MainWindow.ActiveRepositoryUserControl, gitModule, refs, remotes, startPoint) { }

		internal CreateTagWindow(RepositoryUserControl repository, GitModule gitModule, RepositoryReferences refs, Remote[] remotes, IGitPoint startPoint)
		{
			_repository = repository;
			InitializeComponent();
			_gitModule = gitModule;
			_tags = refs.Tags;
			_remotes = remotes ?? Array.Empty<Remote>();
			_gitPoint = startPoint;
			GitPointView.Value = startPoint;
			base.DialogTitle = Translate("Create Tag");
			base.DialogDescription = Translate("Create annotated tag at the selected point");
			ReferenceTextBox tagNameTextBox = TagNameTextBox;
			ForkPlus.Git.Reference[] tags = _tags;
			tagNameTextBox.SetAutocompleteProvider(new ReferenceNameAutocompleteProvider(tags));
			PushCheckBox.IsVisible = _remotes.Length > 0;
			PushCheckBox.Content = _remotes.Length == 1
				? PreferencesLocalization.FormatCurrent("Push to '{0}'", _remotes[0].Name.Replace("_", "__"))
				: Translate("Push to all remotes");
			PushCheckBox.IsChecked = _remotes.Length > 0 && ForkPlusSettings.Default.CreateTag_Push;
			SignCheckBox.Content = Translate("Sign");
			SignCheckBox.IsChecked = ForkPlusSettings.Default.CreateTag_Sign;
			RefreshButtonTitle();
			RefreshCommandPreview();
		}

		protected override void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			string tagName = TagNameTextBox.Text;
			string tagMessage = TagMessageTextBox.Text;
			bool push = _remotes.Length > 0 && PushCheckBox.IsChecked == true;
			bool sign = SignCheckBox.IsChecked == true;
			if (_remotes.Length > 0) ForkPlusSettings.Default.CreateTag_Push = push;
			ForkPlusSettings.Default.CreateTag_Sign = sign;
			ForkPlusSettings.Default.Save();
			DisableEditableControls();
			string name = PreferencesLocalization.FormatCurrent(push ? "Create and push tag '{0}'" : "Create tag '{0}'", tagName);
			_repository.AddReferenceChange(name, monitor =>
			{
				var result = PerformCreateTag(tagName, tagMessage, push, sign, monitor);
				Dispatcher.Post(() => Close(result));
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
				SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Creating '{0}'...", tagName));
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
				if (monitor.IsCanceled) return GitCommandResult.Failure(new GitCommandError.Cancelled());
				base.Dispatcher.Post(delegate
				{
					SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.FormatCurrent("Pushing '{0}' to '{1}'...", tagName, remote.Name));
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
			base.SubmitButtonTitle = Translate(_remotes?.Length > 0 && PushCheckBox.IsChecked == true ? "Create and Push" : "Create");
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}
	}
}
