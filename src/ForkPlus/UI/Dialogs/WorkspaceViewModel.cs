using System.ComponentModel;
using System.Runtime.CompilerServices;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public class WorkspaceViewModel : INotifyPropertyChanged
	{
		[Null]
		private readonly Workspace _workspace;

		private string _name;

		private bool _isInEditMode;

		public string Name
		{
			get
			{
				return _name;
			}
			set
			{
				if (string.IsNullOrWhiteSpace(value))
				{
					_name = _workspace?.Name ?? "New Workspace";
				}
				else
				{
					_name = value;
				}
				NotifyPropertyChanged("Name");
				NotifyPropertyChanged("DisplayName");
			}
		}

		public bool IsActive => _workspace != null && _workspace.Id == ForkPlusSettings.Default.Workspaces.ActiveWorkspace?.Id;
		public string CurrentLabel => PreferencesLocalization.Current("Current");
		public string MembersLabel => PreferencesLocalization.FormatCurrent("{0} repositories", _workspace?.Members.Length ?? 0);
		internal string[] MemberPaths => _workspace?.Members ?? System.Array.Empty<string>();

		public string DisplayName
		{
			get
			{
				return _name;
			}
			set
			{
				Name = value;
			}
		}

		public bool IsInEditMode
		{
			get
			{
				return _isInEditMode;
			}
			set
			{
				if (_isInEditMode != value)
				{
					_isInEditMode = value;
					NotifyPropertyChanged("IsInEditMode");
				}
			}
		}

		public event PropertyChangedEventHandler PropertyChanged;

		public WorkspaceViewModel(string name = "New Workspace")
		{
			Name = name;
		}

		public WorkspaceViewModel(Workspace workspace)
		{
			_workspace = workspace;
			Name = workspace.Name;
		}

		public Workspace CreateWorkspace()
		{
			if (_workspace == null) return new Workspace(Name, System.Array.Empty<string>(), null);
			// An open overview keeps this workspace and its session-only fetch state.
			_workspace.Name = Name;
			return _workspace;
		}

		private void NotifyPropertyChanged([CallerMemberName] string propertyName = "")
		{
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}

	}
}
