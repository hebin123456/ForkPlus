using System;
using System.IO;
using Avalonia.Controls;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.WpfCompat;

namespace ForkPlus.UI.Dialogs
{
	public partial class RepositoryTrashWindow : ForkPlusDialogWindow
	{
		private readonly string _root;
		private readonly bool _workspace;
		private readonly TabManager _manager;
		private readonly Action<string> _move;

		internal static void AddMenu(ContextMenu menu, string path, bool workspace)
		{
			var separator = new Separator();
			var item = new MenuItem
			{
				Header = PreferencesLocalization.MenuHeader(workspace ? "Delete Repository (entire Git MM workspace)" : "Delete Repository")
			};
			void Update() => separator.IsVisible = item.IsVisible = ForkPlusSettings.Default.AllowRepositoryTrash;
			Update();
			menu.Opening += (_, _) => Update();
			// Programmatic Open(control) bypasses Opening on Avalonia.
			menu.Opened += (_, _) => Update();
			item.Click += (_, _) =>
			{
				if (!ForkPlusSettings.Default.AllowRepositoryTrash || MainWindow.Instance?.TabManager is not { } manager) return;
				new RepositoryTrashWindow(path, workspace, manager, RepositoryTrash.MoveToTrash).ShowDialog();
			};
			menu.Items.Add(separator);
			menu.Items.Add(item);
		}

		internal RepositoryTrashWindow(string path, bool workspace, TabManager manager, Action<string> move)
		{
			InitializeComponent();
			_manager = manager;
			_move = move;
			_workspace = workspace;
			_root = Path.TrimEndingDirectorySeparator(path);
			ShowWarningIcon = true;
			DialogTitle = PreferencesLocalization.Current(workspace ? "Delete Repository (entire Git MM workspace)" : "Delete Repository");
			SubmitButtonTitle = PreferencesLocalization.Current("Move to Trash");
			Target.Text = _root;
			Warning.Text = PreferencesLocalization.Current(workspace
				? "The entire Git MM folder, including all nested repositories and uncommitted files, will move to Trash. Remotes are unaffected."
				: "The entire local folder, including uncommitted files, will move to Trash. Linked worktrees may stop working. Remotes are unaffected.");
			Prompt.Text = PreferencesLocalization.FormatCurrent("Type the folder name “{0}” to confirm.", Path.GetFileName(_root));
			Confirmation.TextChanged += (_, _) => UpdateSubmitButton();
			Closing += (_, args) => { if (IsOperationInProgress) args.Cancel = true; };
		}

		protected override bool ApplyAutomaticLocalization => false;

		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && ForkPlusSettings.Default.AllowRepositoryTrash
			&& !string.IsNullOrEmpty(Confirmation?.Text) && Confirmation.Text == Path.GetFileName(_root);

		protected override async void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			Confirmation.IsEnabled = false;
			Failure.IsVisible = false;
			SetStatus(ForkPlusDialogStatus.InProgress, PreferencesLocalization.Current("Moving to Trash…"));
			try
			{
				var idle = _manager.PrepareForTrash(_root);
				await RepositoryTrash.MoveAsync(_root, _workspace, idle, _move);
			}
			catch (Exception ex)
			{
				Log.Warn("Move to Trash failed: " + ex.Message);
				SetStatus(ForkPlusDialogStatus.None, "");
				Confirmation.IsEnabled = true;
				Failure.Text = PreferencesLocalization.Current("Delete failed. Check the folder, permissions and Trash availability. Close any programs using the folder and try again.");
				Failure.IsVisible = true;
				return;
			}
			SetStatus(ForkPlusDialogStatus.None, "");
			CloseWithOk();
			try { _manager.ForgetTrashedFolder(_root); }
			catch (Exception ex)
			{
				Log.Error("Could not update the repository list after moving to Trash", ex);
				new MessageBoxWindow("Move to Trash", "Folder moved to Trash. Could not update the repository list.", "OK", showCancelButton: false, showWarningIcon: true).ShowDialog();
			}
		}
	}
}
