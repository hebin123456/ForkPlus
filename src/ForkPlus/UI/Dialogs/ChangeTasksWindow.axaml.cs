using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class ChangeTasksWindow : ForkPlusDialogWindow
	{
		private static string T(string text) => PreferencesLocalization.Current(text);
		private readonly Dictionary<string, (ChangedFile First, bool Both)> _changes;
		private JobMonitor _request;
		private string[] _allPaths;
		private string[] _visiblePaths;
		private string _query;
		private bool _onlyUnassigned;
		private ChangeTask Selected => TaskList.SelectedItem as ChangeTask;
		internal ChangeTasks Tasks { get; }
		internal ChangeTask InitialTask { get; }

		internal ChangeTasksWindow(ChangeTasks tasks, ChangedFile[] changes, ChangeTask active, IEnumerable<string> selected)
		{
			InitializeComponent();
			ShowLogo = false;
			DialogTitle = T("Change tasks");
			DialogDescription = T("Tasks and drafts are local to this worktree. Saving does not stage or commit files.");
			SubmitButtonTitle = T("Save");
			Tasks = tasks.CopyForEditing();
			InitialTask = Tasks.Items.FirstOrDefault(x => x.Name == active?.Name);
			// Keep Git's first eligible change for AI and one display row per path.
			_changes = new(changes.Length, StringComparer.Ordinal);
			foreach (var file in changes)
			{
				if (!ChangeTasks.Eligible(file) || _changes.TryAdd(file.Path, (file, false))) continue;
				var existing = _changes[file.Path];
				if (!existing.Both && existing.First.Staged != file.Staged)
					_changes[file.Path] = (existing.First, true);
			}
			TaskNameLabel.Text = T("Task name");
			CreateTask.Content = T("New task");
			RenameTask.Content = T("Rename");
			DeleteTask.Content = T("Delete");
			DraftLabel.Text = T("Commit draft");
			SearchLabel.Text = T("Search");
			UnassignedOnly.Content = T("Unassigned");
			Assign.Content = T("Move to task");
			Unassign.Content = T("Unassign");
			Suggest.Content = T("Group with AI");
			Privacy.Text = T("AI receives only paths and change types for up to 100 unassigned files. Review suggestions before saving.");

			EmptyTasks.Text = T("Enter a task name, then select files to move into it.");
			TaskList.ItemTemplate = new FuncDataTemplate<ChangeTask>((task, _) =>
			{
				if (task == null) return new TextBlock();
				var name = new TextBlock { Text = task.Name, TextTrimming = TextTrimming.CharacterEllipsis };
				var count = new TextBlock { Text = task.Files.Count.ToString(), FontSize = 12 };
				Grid.SetColumn(count, 1);
				var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { name, count } };
				ToolTip.SetTip(row, task.Name);
				return row;
			});
			AddHandler(KeyDownEvent, HandleShortcuts, RoutingStrategies.Tunnel);
			TaskList.SelectionChanged += (_, _) =>
			{
				Draft.Text = Selected?.Draft ?? "";
				TaskName.Text = Selected?.Name ?? "";
				RefreshButtons();
			};
			Draft.PropertyChanged += (_, args) =>
			{
				if (args.Property == TextBox.TextProperty && Selected is { } task) task.Draft = Draft.Text ?? "";
			};
			CreateTask.Click += (_, _) => EditName(false);
			RenameTask.Click += (_, _) => EditName(true);
			DeleteTask.Click += (_, _) =>
			{
				if (Selected is not { } task) return;
				Tasks.Remove(task);
				RefreshTasks(null);
				RebuildFiles();
				Notice.Text = T("Task and draft removed. Cancel to discard edits. Files are unchanged.");
			};
			Search.TextChanged += (_, _) => RefreshFiles();
			UnassignedOnly.IsCheckedChanged += (_, _) => RefreshFiles();
			Files.SelectionChanged += (_, _) => RefreshButtons();
			Files.ItemTemplate = new FuncDataTemplate<string>((path, _) =>
			{
				if (path == null) return new TextBlock();
				string state = !_changes.TryGetValue(path, out var change) ? T("Not in current changes")
					: change.Both ? T("Staged") + " + " + T("Unstaged")
					: change.First.Staged ? T("Staged") : T("Unstaged");
				var row = new StackPanel { Spacing = 2 };
				row.Children.Add(new TextBlock { Text = path, TextTrimming = TextTrimming.CharacterEllipsis });
				row.Children.Add(new TextBlock { Text = state + "   ·   " + (Tasks.Owner(path)?.Name ?? T("Unassigned")),
					FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
				ToolTip.SetTip(row, path);
				return row;
			});
			Assign.Click += (_, _) => MoveFiles(Selected);
			Unassign.Click += (_, _) => MoveFiles(null);
			Suggest.Click += (_, _) => SuggestTasks();
			StopSuggestion.Content = T("Stop");
			StopSuggestion.Click += (_, _) =>
			{
				_request?.Cancel();
				SetSuggestionRequest(null);
				Notice.Text = T("Stopped");
				Suggest.Focus();
			};
			Closed += (_, _) => _request?.Cancel();
			RefreshTasks(InitialTask);
			RebuildFiles();
			SelectFiles(selected.Where(_changes.ContainsKey).ToHashSet(StringComparer.Ordinal));
			if (Files.SelectedIndex >= 0) Files.ScrollIntoView(Files.SelectedIndex);
			Loaded += (_, _) => { if (Selected == null) TaskName.Focus(); };
		}

		private void HandleShortcuts(object sender, KeyEventArgs e)
		{
			if (_request != null || e.Handled) return;
			if (e.Key == Key.F && e.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control))
			{
				e.Handled = true;
				Search.Focus();
				Search.SelectAll();
			}
			else if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None &&
				Search.IsKeyboardFocusWithin && !string.IsNullOrEmpty(Search.Text))
			{
				e.Handled = true;
				Search.Clear();
			}
		}

		private void SelectFiles(HashSet<string> paths)
		{
			// Adding a path to SelectedItems performs a linear lookup per item.
			// Map the selection to runs in display order and notify the UI once.
			if (paths.Count == 0) return;
			var selection = Files.Selection;
			selection.BeginBatchUpdate();
			try
			{
				int start = -1;
				for (int i = 0; i < _visiblePaths.Length; i++)
				{
					if (paths.Contains(_visiblePaths[i]))
					{
						if (start < 0) start = i;
					}
					else if (start >= 0)
					{
						selection.SelectRange(start, i - 1);
						start = -1;
					}
				}
				if (start >= 0) selection.SelectRange(start, _visiblePaths.Length - 1);
			}
			finally { selection.EndBatchUpdate(); }
		}

		private void RefreshButtons()
		{
			EmptyTasks.IsVisible = TaskList.ItemCount == 0;
			EmptyFiles.IsVisible = Files.ItemCount == 0;
			if (EmptyFiles.IsVisible) EmptyFiles.Text = T(_allPaths is { Length: 0 } ? "No files" : "No matches");
			SelectionCount.Text = PreferencesLocalization.FormatCurrent("Selected {0} of {1}", Files.SelectedItems.Count, Files.ItemCount);
			Draft.IsEnabled = RenameTask.IsEnabled = DeleteTask.IsEnabled = Selected != null;
			Assign.IsEnabled = Selected != null && Files.SelectedItems.Count > 0;
			Unassign.IsEnabled = Files.SelectedItems.Count > 0;
		}

		private void RefreshTasks(ChangeTask target)
		{
			TaskList.ItemsSource = Tasks.Items.ToArray();
			TaskList.SelectedItem = target ?? Tasks.Items.FirstOrDefault();
			RefreshButtons();
		}

		private void RebuildFiles()
		{
			// Each saved path has a single owner. Only append paths absent from the change list.
			_allPaths = _changes.Keys.Concat(Tasks.Items.SelectMany(x => x.Files)
				.Where(path => !_changes.ContainsKey(path))).ToArray();
			Suggest.IsEnabled = _changes.Keys.Any(p => Tasks.Owner(p) == null);
			_query = null;
			RefreshFiles();
		}

		private void RefreshFiles()
		{
			string query = Search.Text ?? "";
			bool unassigned = UnassignedOnly.IsChecked == true;
			if (_query == query && unassigned == _onlyUnassigned) return;

			// Extending a query or enabling the filter can only narrow the result.
			var source = _query != null && (!_onlyUnassigned || unassigned)
				&& query.StartsWith(_query, StringComparison.Ordinal) ? _visiblePaths : _allPaths;
			_query = query;
			_onlyUnassigned = unassigned;
			if (query.Length == 0 && !unassigned)
				_visiblePaths = _allPaths;
			else
			{
				var matchingTasks = unassigned ? null : Tasks.Items
					.Where(t => t.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToHashSet();
				_visiblePaths = source.Where(path =>
				{
					if (unassigned && Tasks.Owner(path) != null) return false;
					return path.Contains(query, StringComparison.OrdinalIgnoreCase)
						|| matchingTasks is { Count: > 0 } && matchingTasks.Contains(Tasks.Owner(path));
				}).ToArray();
			}
			// Avalonia normally restores each selected item with IndexOf on the new
			// source. Keep the same intersection in one pass for multi-selection.
			if (Files.SelectedItems.Count > 0)
			{
				var keep = Files.SelectedItems.Cast<string>().ToHashSet(StringComparer.Ordinal);
				Files.SelectedItems.Clear();
				Files.ItemsSource = _visiblePaths;
				SelectFiles(keep);
			}
			else Files.ItemsSource = _visiblePaths;
			RefreshButtons();
		}

		private void EditName(bool rename)
		{
			string name = TaskName.Text?.Trim();
			var target = rename ? Selected : null;
			if (!Tasks.ValidName(name, target))
			{
				Notice.Text = T("Enter a unique task name.");
				return;
			}
			if (target != null) target.Name = name;
			else target = Tasks.Create(name);
			RefreshTasks(target);
			if (rename) RebuildFiles();
			Notice.Text = "";
		}

		private void MoveFiles(ChangeTask target)
		{
			foreach (string path in Files.SelectedItems.Cast<string>()) Tasks.Move(path, target);
			RefreshTasks(Selected);
			RebuildFiles();
			Notice.Text = "";
		}

		protected override bool IsSubmitAllowed => _request == null;
		protected override void OnSubmit()
		{
			if (_request == null) base.OnSubmit();
		}

		private void SetSuggestionRequest(JobMonitor monitor)
		{
			_request = monitor;
			bool busy = monitor != null;
			Editor.IsEnabled = !busy;
			StopSuggestion.IsVisible = Activity.IsVisible = Activity.IsIndeterminate = busy;
			UpdateSubmitButton();
			if (busy) StopSuggestion.Focus();
		}

		private async void SuggestTasks()
		{
			if (_request != null || !AiWindowService.EnsureAiConfigured()) return;
			var input = new TaskSuggestions(Tasks, _changes.Values.Select(change => change.First));
			if (input.Count == 0) return;
			var monitor = new JobMonitor();
			SetSuggestionRequest(monitor);
			Notice.Text = PreferencesLocalization.FormatCurrent("Grouping with {0}...", ForkPlusSettings.Default.AiReviewSelectedModel);
			try
			{
				var ai = OpenAiService.CreateFromAiReviewSettings();
				string prompt = input.Prompt(ForkPlusSettings.Default.UiLanguage);
				var result = await Task.Run(() => ai.OpenAiRequestStreamingWithRetry(prompt, monitor));
				if (_request != monitor || monitor.IsCanceled || !IsVisible) return;
				if (!result.Succeeded) { Notice.Text = result.Error.FriendlyMessage; return; }
				int first = Tasks.Items.Count;
				int count = input.Apply(result.Result?.Message, Tasks);
				if (count > 0)
				{
					// The AI command groups unassigned files across the worktree. Show the resulting tasks.
					UnassignedOnly.IsChecked = false;
					Search.Text = "";
					RefreshTasks(Tasks.Items[first]);
					RebuildFiles();
				}
				Notice.Text = count == 0 ? T("No usable suggestions") :
					PreferencesLocalization.FormatCurrent("Review {0} suggested file assignments before saving.", count);
			}
			catch (Exception ex) { if (_request == monitor && !monitor.IsCanceled && IsVisible) Notice.Text = ex.Message; }
			finally
			{
				if (_request == monitor)
				{
					SetSuggestionRequest(null);
					if (IsVisible) (Suggest.IsEnabled ? (Avalonia.Controls.Control)Suggest : Files).Focus();
				}
			}
		}
	}
}
