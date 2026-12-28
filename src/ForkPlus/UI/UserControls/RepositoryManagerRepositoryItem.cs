using Avalonia.Media;

namespace ForkPlus.UI.UserControls
{
	public class RepositoryManagerRepositoryItem : RepositoryManagerTreeViewItem
	{
		private const string GitMmPrefix = "git mm: ";

		private string _name;

		private bool _isGitMmWorkspace;

		internal bool IsGitMmWorkspace => _isGitMmWorkspace;
		public string FolderHint { get; }
		private readonly bool _recent;

		private global::Avalonia.Media.IImage _repositoryIcon;

		public string Name
		{
			get
			{
				return FormatName(_name);
			}
			set
			{
				string newName = NormalizeName(value);
				if (!(_name == newName))
				{
					_name = newName;
					base.Title = FormatName(newName);
					RaisePropertyChanged(nameof(Name));
					RaisePropertyChanged(nameof(Title));
					base.IsInEditMode = false;
					RepositoryManager.Instance.RenameRepository(Repository.Path, newName);
					RepositoryManager.Instance.Save();
					NotificationCenter.Current.RaiseRepositoryNameChanged(this, Repository.Path);
				}
			}
		}

		public string Path => Repository.Path;

		public RepositoryManager.Repository Repository { get; }

		[Null]
		public SolidColorBrush RepositoryColor => RepositoryColorsUserControl.GetBrush(Repository.Color);

		public global::Avalonia.Media.IImage RepositoryIcon
		{
			get
			{
				return _repositoryIcon;
			}
			set
			{
				if (_repositoryIcon != value)
				{
					_repositoryIcon = value;
					RaisePropertyChanged("RepositoryIcon");
				}
			}
		}

		public RepositoryManagerRepositoryItem(RepositoryManager.Repository repository, RepositoryManagerTreeViewItem parent)
			: this(repository, parent, GitMmUserControl.IsGitMmWorkspace(repository.Path), false, null) { }

		internal RepositoryManagerRepositoryItem(RepositoryManager.Repository repository, RepositoryManagerTreeViewItem parent,
			bool isMm, bool recent, string folderHint) : base(parent)
		{
			_isGitMmWorkspace = isMm;
			_recent = recent;
			FolderHint = folderHint;
			_name = repository.Name();
			Repository = repository;
			base.Title = Name;
			RepositoryIcon = global::ForkPlus.UI.Theme.RepositoryIcon;
		}

		protected override bool MatchFilter(string filter)
		{
			// The Recent section repeats rows from the tree. Keep one match per path.
			return string.IsNullOrEmpty(filter) || (!_recent && (base.MatchFilter(filter)
				|| Path.Contains(filter, System.StringComparison.OrdinalIgnoreCase)));
		}

		internal void SetValidation(bool isMm, bool valid)
		{
			RepositoryIcon = valid ? Theme.RepositoryIcon : Theme.RepositoryWarningIcon;
			if (_isGitMmWorkspace == isMm) return;
			_isGitMmWorkspace = isMm;
			Title = Name;
			RaisePropertyChanged(nameof(Name));
			RaisePropertyChanged(nameof(Title));
		}

		private string FormatName(string name)
		{
			return _isGitMmWorkspace ? GitMmPrefix + name : name;
		}

		private string NormalizeName(string name)
		{
			if (_isGitMmWorkspace && name != null && name.StartsWith(GitMmPrefix))
			{
				return name.Substring(GitMmPrefix.Length);
			}
			return name;
		}
	}
}
