using System.ComponentModel;
using ForkPlus.Git;

namespace ForkPlus.UI
{
	public class LocalBranchViewModel : BranchViewModel
	{
		private readonly LocalBranch _localBranch;

		private static readonly PropertyChangedEventArgs IsWorktreeChanged = new(nameof(IsWorktree));

		public override Reference Reference => _localBranch;

		public string Name => _localBranch.Name;

		public bool IsActive => _localBranch.IsActive;

		public bool IsWorktree { get; private set; }

		internal void UpdateWorktree(RepositoryWorktrees worktrees)
		{
			bool isWorktree = worktrees.WorktreesByFullReference.ContainsKey(_localBranch.FullReference);
			if (IsWorktree != isWorktree)
			{
				IsWorktree = isWorktree;
				RaisePropertyChanged(IsWorktreeChanged);
			}
		}

		public LocalBranchViewModel(int graphColumn, LocalBranch localBranch, bool isWorktree)
			: base(graphColumn)
		{
			_localBranch = localBranch;
			IsWorktree = isWorktree;
		}
	}
}
