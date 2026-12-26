using System.Collections.Generic;

namespace ForkPlus.Git
{
	internal class RevisionSidebarSearch
	{
		private readonly HashSet<Sha> _matches = new();
		// Only materialized rows need immediate notification. Unloaded rows
		// check _matches by SHA when their page becomes visible.
		private readonly Dictionary<Sha, int> _rows = new();
		private readonly Dictionary<int, int> _previousRows = new();

		public RevisionSearchQuery Query { get; }

		public RevisionSidebarSearch(RevisionSearchQuery query) => Query = query;

		public void ClearRows()
		{
			_rows.Clear();
			_previousRows.Clear();
		}

		public void TrackRow(Sha sha, int row)
		{
			// A reflog can contain the same commit more than once.
			if (_rows.TryGetValue(sha, out int previous)) _previousRows[row] = previous;
			_rows[sha] = row;
		}

		public void AddSearchMatch(Sha sha, System.Action<int> refresh)
		{
			if (!_matches.Add(sha) || !_rows.TryGetValue(sha, out int row)) return;
			do { refresh(row); } while (_previousRows.TryGetValue(row, out row));
		}

		public bool Match(Sha sha) => _matches.Contains(sha);
	}
}
