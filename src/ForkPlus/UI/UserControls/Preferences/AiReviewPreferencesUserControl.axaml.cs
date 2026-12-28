using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.Dialogs;
using ForkPlus.Utils.Http;
using Newtonsoft.Json;

namespace ForkPlus.UI.UserControls.Preferences
{
	public partial class AiReviewPreferencesUserControl : UserControl
	{
		private readonly JobQueue _jobQueue = new();
		private CancellationTokenSource _refreshDelay;
		private bool _refreshNeeded;
		private Job _request;
		private bool _initialized;
		private bool _loadingModels;
		private bool _testing;
		private string _url;
		private string _key;
		private string _boundUrl;
		private string _selectedModel;
		private List<AiSkillEntry> _skills = new();
		private int _lineCount;

		public AiReviewPreferencesUserControl()
		{
			InitializeComponent();
			PreferencesLocalization.ApplyCurrent(this);
			AutomationProperties.SetName(RefreshModelsButton, PreferencesLocalization.Current("Refresh models"));
			SkillContent.TextChanged += (_, _) => UpdateSkillEditor();
			SkillNameTextBox.TextChanged += (_, _) => UpdateSkillEditor();
			SkillContent.AddHandler(InputElement.KeyDownEvent, SkillContent_KeyDown, RoutingStrategies.Tunnel);
			AddCustomSkillButton.Click += AddSkillButton_Click;
			LoadSkillButton.Click += LoadSkillButton_Click;
			ServiceUrlTextBox.TextChanged += CredentialsChanged;
			ApiKeyTextBox.TextChanged += CredentialsChanged;
			ServiceUrlTextBox.LostFocus += (_, _) => ScheduleRefresh();
			ApiKeyTextBox.LostFocus += (_, _) => ScheduleRefresh();
			AutoFetchModelsCheckBox.IsCheckedChanged += AutoFetchModelsCheckBox_Changed;
			ModelComboBox.PropertyChanged += (_, change) =>
			{
				if (change.Property == ComboBox.TextProperty && !_loadingModels && _initialized)
					SaveCurrentModel();
			};
			Unloaded += (_, _) =>
			{
				if (_request != null) SetStatus("");
				CancelRequest();
			};
			Loaded += (_, _) => ScheduleRefresh();
		}

		public void Initialize()
		{
			if (_initialized) return;
			var settings = ForkPlusSettings.Default;
			LoadSkills();
			UpdateSkillEditor();
			ServiceUrlTextBox.Text = settings.AiReviewServiceUrl;
			ApiKeyTextBox.Text = settings.AiReviewApiKey;
			_url = _boundUrl = OpenAiService.NormalizeServiceUrl(ServiceUrlTextBox.Text ?? "");
			_key = ApiKeyTextBox.Text ?? "";
			AutoFetchModelsCheckBox.IsChecked = settings.AiReviewAutoFetchModels;
			RetryCountTextBox.Text = settings.AiReviewRetryCount.ToString();
			TimeoutTextBox.Text = settings.AiReviewTimeoutSeconds.ToString();
			_selectedModel = settings.AiReviewSelectedModel ?? "";
			RefreshModelItems(settings.AiReviewModels, _selectedModel);
			_initialized = true;
			_refreshNeeded = settings.AiReviewModels is not { Length: > 0 };
			ScheduleRefresh();
		}

		public void Save()
		{
			if (!_initialized) return;
			SyncCredentials();
			SaveCurrentModel();
			CancelRequest();
			ForkPlusSettings.Default.Save();
		}

		private void UpdateSkillEditor()
		{
			CtrlEnterHintTextBlock.Text = PreferencesLocalization.Current("Ctrl+Enter to add");
			string content = SkillContent.Text ?? "";
			int lines = 1 + content.AsSpan().Count('\n');
			if (lines != _lineCount)
			{
				var numbers = new StringBuilder();
				for (int i = 1; i <= lines; ++i) numbers.Append(i).AppendLine();
				LineNumbers.Text = numbers.ToString();
				_lineCount = lines;
			}
			AddCustomSkillButton.IsEnabled = !string.IsNullOrWhiteSpace(content);
			bool exists = _skills.Any(skill => skill.Name == SkillNameTextBox.Text?.Trim());
			AddCustomSkillButton.Content = PreferencesLocalization.Current(exists ? "Update skill" : "Add Skill");
		}

		private void SkillContent_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Control)
			{
				e.Handled = true;
				AddSkillButton_Click(sender, e);
			}
		}

		private void AddSkillButton_Click(object sender, RoutedEventArgs e)
		{
			string content = SkillContent.Text?.Trim();
			if (string.IsNullOrEmpty(content)) return;
			string name = SkillNameTextBox.Text?.Trim();
			if (string.IsNullOrEmpty(name))
			{
				name = content.Split(new[] { '\r', '\n' }, 2)[0].Trim();
				if (name.Length > 40) name = name[..40];
			}
			UpsertSkill(name, content);
			SaveSkills();
			SkillContent.Clear();
			SkillNameTextBox.Clear();
		}

		private void UpsertSkill(string name, string content)
		{
			var entry = _skills.FirstOrDefault(skill => skill.Name == name);
			if (entry != null)
				entry.Content = content;
			else
				_skills.Add(new AiSkillEntry { Name = name, Content = content });
		}

		private void OpenSkills_Click(object sender, RoutedEventArgs e)
		{
			SkillNameTextBox.Focus();
			SkillSection.BringIntoView();
		}

		private void LoadSkillButton_Click(object sender, RoutedEventArgs e)
		{
			var dialog = new Microsoft.Win32.OpenFileDialog
			{
				Title = PreferencesLocalization.Current("Select skill file"),
				Filter = PreferencesLocalization.Current("Text files (*.md;*.txt)") + "|*.md;*.txt|" + PreferencesLocalization.Current("All files (*.*)") + "|*.*",
				CheckFileExists = true,
				Multiselect = true
			};
			if (dialog.ShowDialog() != true) return;
			bool changed = false;
			foreach (string file in dialog.FileNames)
			{
				try
				{
					string content = System.IO.File.ReadAllText(file);
					if (string.IsNullOrWhiteSpace(content)) continue;
					UpsertSkill(System.IO.Path.GetFileNameWithoutExtension(file), content);
					changed = true;
				}
				catch (Exception ex)
				{
					new MessageBoxWindow(PreferencesLocalization.Current("Failed to load file"),
						PreferencesLocalization.FormatCurrent("Failed to load file '{0}': {1}", file, ex.Message),
						"OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
				}
			}
			if (changed) SaveSkills();
		}

		private void RefreshSkillList()
		{
			SkillListBox.Items.Clear();
			foreach (var skill in _skills)
			{
				var details = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
				details.Children.Add(new TextBlock
				{
					Text = skill.Name, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis
				});
				var preview = new TextBlock
				{
					Text = skill.Content[..Math.Min(160, skill.Content.Length)].ReplaceLineEndings(" "),
					TextTrimming = TextTrimming.CharacterEllipsis
				};
				preview.Classes.Add("reportContext");
				details.Children.Add(preview);
				var edit = new Button { Content = PreferencesLocalization.Current("Edit") };
				edit.Classes.Add("workspaceLink");
				edit.Click += (_, _) =>
				{
					if (!string.IsNullOrWhiteSpace(SkillContent.Text) || !string.IsNullOrWhiteSpace(SkillNameTextBox.Text))
					{
						SkillContent.Focus();
						CtrlEnterHintTextBlock.Text = PreferencesLocalization.Current("Save or clear your draft before editing another skill.");
						return;
					}
					SkillNameTextBox.Text = skill.Name;
					SkillContent.Text = skill.Content;
					SkillContent.Focus();
				};
				var remove = new Button { Content = PreferencesLocalization.Current("Remove"), Tag = skill };
				remove.Classes.Add("workspaceLink");
				ToolTip.SetTip(remove, PreferencesLocalization.Current("Remove this skill"));
				remove.Click += (_, _) =>
				{
					_skills.Remove(skill);
					SaveSkills();
				};
				Grid.SetColumn(edit, 1);
				Grid.SetColumn(remove, 2);
				SkillListBox.Items.Add(new ListBoxItem
				{
					Content = new Grid
					{
						ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
						ColumnSpacing = 6,
						Children = { details, edit, remove }
					}
				});
			}
			SkillListBox.IsVisible = _skills.Count > 0;
			UpdateSkillEditor();
		}

		private void SaveSkills()
		{
			if (_initialized)
				ForkPlusSettings.Default.AiDevSkillList = JsonConvert.SerializeObject(_skills);
			RefreshSkillList();
		}

		private void LoadSkills()
		{
			try
			{
				var skills = JsonConvert.DeserializeObject<List<AiSkillEntry>>(ForkPlusSettings.Default.AiDevSkillList ?? "[]");
				_skills = skills?.Where(s => s?.Name != null && s.Content != null).ToList() ?? new();
			}
			catch (JsonException)
			{
				_skills = new();
			}
			RefreshSkillList();
		}

		private void CredentialsChanged(object sender, TextChangedEventArgs args)
		{
			if (!_initialized) return;
			SyncCredentials();
		}

		private void SyncCredentials()
		{
			string url = OpenAiService.NormalizeServiceUrl(ServiceUrlTextBox.Text ?? "");
			string key = ApiKeyTextBox.Text ?? "";
			if (url == _url && key == _key) return;

			bool keyChanged = key != _key;
			_url = url;
			_key = key;
			CancelRequest();
			// Never pair a previously saved key with a newly typed endpoint automatically.
			if (keyChanged || string.IsNullOrEmpty(_key)) _boundUrl = _url;
			if (_boundUrl != _url)
			{
				SetStatus(PreferencesLocalization.Current("Address changed. Re-enter the key or test the connection to use it here."));
				return;
			}
			StoreCredentials();
			_refreshNeeded = true;
			SetStatus("");
			ScheduleRefresh();
		}

		private void StoreCredentials()
		{
			var settings = ForkPlusSettings.Default;
			if (settings.AiReviewServiceUrl != _url || settings.AiReviewApiKey != _key)
			{
				settings.AiReviewModels = Array.Empty<string>();
				RefreshModelItems(Array.Empty<string>(), _selectedModel);
			}
			settings.AiReviewServiceUrl = _url;
			settings.AiReviewApiKey = _key;
		}

		private bool HasEndpoint()
		{
			return Uri.TryCreate(_url, UriKind.Absolute, out var uri)
				&& (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
				&& uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0
				&& !string.IsNullOrWhiteSpace(_key);
		}

		private bool CanAutoRefresh()
		{
			return AutoFetchModelsCheckBox.IsChecked == true && _boundUrl == _url && HasEndpoint();
		}

		private async void ScheduleRefresh()
		{
			_refreshDelay?.Cancel();
			if (!_initialized || !_refreshNeeded || !CanAutoRefresh() || _request != null ||
				ServiceUrlTextBox.IsKeyboardFocusWithin || ApiKeyTextBox.IsKeyboardFocusWithin) return;
			using var delay = new CancellationTokenSource();
			_refreshDelay = delay;
			try
			{
				await Task.Delay(550, delay.Token);
				if (_refreshDelay != delay || delay.IsCancellationRequested || !IsLoaded ||
					ServiceUrlTextBox.IsKeyboardFocusWithin || ApiKeyTextBox.IsKeyboardFocusWithin) return;
				_refreshDelay = null;
				if (_refreshNeeded && _request == null && CanAutoRefresh()) StartRequest(test: false);
			}
			catch (OperationCanceledException) when (delay.IsCancellationRequested) { }
			finally { if (_refreshDelay == delay) _refreshDelay = null; }
		}

		private void AutoFetchModelsCheckBox_Changed(object sender, RoutedEventArgs e)
		{
			if (!_initialized) return;
			ForkPlusSettings.Default.AiReviewAutoFetchModels = AutoFetchModelsCheckBox.IsChecked == true;
			if (!ForkPlusSettings.Default.AiReviewAutoFetchModels && !_testing)
			{
				CancelRequest();
				SetStatus("");
			}
			else
			{
				_refreshNeeded = true;
				ScheduleRefresh();
			}
		}

		private void SaveCurrentModel()
		{
			if (_loadingModels || !_initialized) return;
			string selected = ModelComboBox.Text?.Trim() ?? "";
			if (selected != _selectedModel)
			{
				if (_testing) CancelRequest();
				if (_request == null && _boundUrl == _url) SetStatus("");
				_selectedModel = selected;
			}
			if (_boundUrl == _url) ForkPlusSettings.Default.AiReviewSelectedModel = selected;
		}

		private void RefreshModelsButton_Click(object sender, RoutedEventArgs e) => StartRequest(test: false);
		private void TestConnectionButton_Click(object sender, RoutedEventArgs e) => StartRequest(test: true);

		private void StopButton_Click(object sender, RoutedEventArgs e)
		{
			CancelRequest();
			SetStatus(PreferencesLocalization.Current("Stopped"));
		}

		private void CancelRequest()
		{
			_refreshDelay?.Cancel();
			if (_request == null) return;
			_request.Monitor.Cancel();
			_request = null;
			SetBusy(false);
		}

		private void StartRequest(bool test)
		{
			SyncCredentials();
			_refreshDelay?.Cancel();
			if (_request != null) return;
			SaveCurrentModel();
			if (!HasEndpoint())
			{
				SetStatus(PreferencesLocalization.Current("Set service URL and API key first."));
				return;
			}
			if (test && string.IsNullOrWhiteSpace(_selectedModel))
			{
				SetStatus(PreferencesLocalization.Current("Enter or select a model before testing."));
				ModelComboBox.Focus();
				return;
			}
			if (!test && _boundUrl != _url)
			{
				SetStatus(PreferencesLocalization.Current("Address changed. Re-enter the key or test the connection to use it here."));
				return;
			}
			// Capture settings before starting the worker. Later field edits must not change this request.
			_refreshNeeded = false;
			string model = _selectedModel;
			var auth = new ForkPlus.Accounts.PrivateAccessTokenAuthentication(_url, "ai-review", _key);
			var service = new OpenAiService(new Connection(_url, auth, ForkPlusSettings.Default.AiReviewTimeoutSeconds), model);
			_testing = test;
			SetBusy(true);
			SetStatus(PreferencesLocalization.Current(test ? "Testing connection..." : "Refreshing models..."));
			string jobName = PreferencesLocalization.Current(test ? "Test connection" : "Refresh AI models");
			_request = _jobQueue.Add(jobName, monitor =>
			{
				ServiceResult response = null;
				try
				{
					response = test ? service.Test(monitor) : service.ListModels(monitor);
				}
				catch (Exception ex)
				{
					// Provider messages can echo secrets. Keep them out of the log and UI.
					Log.Warn("AI connection check failed: " + ex.GetType().Name);
				}
				Dispatcher.Post(() =>
				{
					if (_request?.Monitor != monitor || monitor.IsCanceled) return;
					_request = null;
					SetBusy(false);
					if (response?.Succeeded != true)
					{
						SetStatus(response?.Error is ServiceError.HttpError http
							? PreferencesLocalization.FormatCurrent("The service returned HTTP {0}. Check the address, API key and model.", (int)http.ErrorCode)
							: PreferencesLocalization.Current("Connection failed. Check the address, API key and model."));
						return;
					}
					if (test)
					{
						if (string.IsNullOrWhiteSpace(((ServiceResult<OpenAiResponse>)response).Result?.Message))
						{
							SetStatus(PreferencesLocalization.Current("The model returned an empty response."));
							return;
						}
						_boundUrl = _url;
						StoreCredentials();
						ForkPlusSettings.Default.AiReviewSelectedModel = model;
						SetStatus(PreferencesLocalization.FormatCurrent("Connection successful. {0} responded.", model));
						return;
					}
					var models = ((ServiceResult<string[]>)response).Result ?? Array.Empty<string>();
					ForkPlusSettings.Default.AiReviewModels = models;
					if (string.IsNullOrWhiteSpace(_selectedModel) && models.Length > 0)
						_selectedModel = ForkPlusSettings.Default.AiReviewSelectedModel = models[0];
					RefreshModelItems(models, _selectedModel);
					SetStatus(PreferencesLocalization.FormatCurrent("Detected {0} models.", models.Length));
				});
			}, JobFlags.Hidden, showMessageWhenDone: false);
		}

		private void RefreshModelItems(string[] models, string selectedModel)
		{
			_loadingModels = true;
			try
			{
				ModelComboBox.Items.Clear();
				foreach (string model in models ?? Array.Empty<string>())
					ModelComboBox.Items.Add(model);
				if (ModelComboBox.Items.Contains(selectedModel)) ModelComboBox.SelectedItem = selectedModel;
				ModelComboBox.Text = selectedModel;
			}
			finally
			{
				_loadingModels = false;
			}
		}

		private void SetBusy(bool busy)
		{
			BusyIndicator.IsVisible = StopButton.IsVisible = busy;
			TestConnectionButton.IsVisible = RefreshModelsButton.IsEnabled = !busy;
			if (!busy) _testing = false;
		}

		private void SetStatus(string message)
		{
			StatusContainer.IsVisible = !string.IsNullOrWhiteSpace(message);
			StatusTextBlock.Text = message;
		}

		private void RetryCountTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_initialized)
			{
				return;
			}
			if (!int.TryParse(RetryCountTextBox.Text, out int value))
			{
				value = 3;
			}
			ForkPlusSettings.Default.AiReviewRetryCount = Math.Max(0, value);
		}

		private void TimeoutTextBox_TextChanged(object sender, TextChangedEventArgs e)
		{
			if (!_initialized)
			{
				return;
			}
			if (!int.TryParse(TimeoutTextBox.Text, out int value))
			{
				value = 300;
			}
			ForkPlusSettings.Default.AiReviewTimeoutSeconds = Math.Max(10, value);
		}
	}
}
