using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.WpfCompat;
using static ForkPlus.UI.UserControls.Preferences.PreferencesLocalization;

namespace ForkPlus.UI.Dialogs
{
	public partial class GitWorkflowWindow : ForkPlusDialogWindow
	{
		internal GitWorkflowWindow(string title, string hint, IEnumerable<KeyValuePair<string, string>> rows, string confirm = null, bool searchable = false)
		{
			ShowLogo = ShowHeader = false;
			InitializeComponent();
			CanResize = true;
			Title = Heading.Text = Current(title);
			Hint.Text = hint;
			var items = rows.ToArray();
			ItemsList.ItemsSource = items;
			if (searchable)
			{
				FilterBox.IsVisible = true;
				FilterBox.PlaceholderText = Current("Filter");
				FilterBox.TextChanged += (_, _) =>
				{
					string query = FilterBox.Text?.Trim() ?? "";
					ItemsList.ItemsSource = items.Where(item => item.Key.Contains(query, StringComparison.OrdinalIgnoreCase)
						|| item.Value.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
					Heading.Text = Current(title) + $"   ·   {ItemsList.ItemCount} / {items.Length}";
				};
			}
			SubmitButtonTitle = Current(confirm ?? "Close");
			ShowCancelButton = confirm != null;
		}

		internal static async Task ShowDirectories(RepositoryUserControl repository)
		{
			var module = repository.GitModule;
			if (module == null) return;
			var paths = await Task.Run(() => GitWorkflowCommands.WorktreeDirectories(module));
			if (repository.GitModule != module) return;
			var rows = new Dictionary<string, string>
			{
				[Current("Worktree")] = module.Path,
				[Current("Git directory")] = paths.Private,
				[Current("Shared Git directory")] = paths.Common
			};
			new GitWorkflowWindow("Worktree directories", Current("HEAD and the index belong to this worktree. Branches are shared."), rows).ShowDialog();
		}

		internal static async Task ShowMerged(RepositoryUserControl repository)
		{
			var module = repository.GitModule;
			if (module == null) return;
			var result = await Task.Run(() => GitWorkflowCommands.MergedCandidates(module));
			if (repository.GitModule != module || repository.RepositoryData == null) return;
			if (!result.Succeeded)
			{
				new ErrorWindow(repository, result.Error).ShowDialog();
				return;
			}
			var data = repository.RepositoryData;
			var candidates = result.Result;
			var rows = new List<KeyValuePair<string, string>>();
			foreach (var branch in data.References.LocalBranches.OrderByDescending(b => candidates.Contains(b.FullReference)))
			{
				bool occupied = data.Worktrees.WorktreesByFullReference.TryGetValue(branch.FullReference, out var worktree);
				string state = occupied ? Current("Worktree") + " · " + worktree.Path
					: candidates.Contains(branch.FullReference) ? Current("Eligible for cleanup") : Current("Keep");
				rows.Add(new(branch.Name, state + "    ·    " + (branch.UpstreamFullReference ?? Current("No upstream"))));
			}
			new GitWorkflowWindow("Preview merged branches",
				FormatCurrent("{0} local branches can be removed. Preview only. No branches will be deleted.", candidates.Count),
				rows).ShowDialog();
		}
	}
}
