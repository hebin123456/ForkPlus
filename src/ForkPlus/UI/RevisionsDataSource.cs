using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI
{
	public class RevisionsDataSource : IList, ICollection, IEnumerable, INotifyCollectionChanged
	{
		private struct Line
		{
			public Sha NextSha;

			public byte Id;

			public Line(Sha nextSha, byte id)
			{
				NextSha = nextSha;
				Id = id;
			}
		}

		internal readonly struct Page
		{
			public static readonly int PageSize = 100;

			public Range Rows => new Range(Index * PageSize, Math.Min((Index + 1) * PageSize, TotalRows));

			public Page? NextPage
			{
				get
				{
					if (Rows.End >= TotalRows)
					{
						return null;
					}
					return FromPage(Index + 1, TotalRows);
				}
			}

			public int Index { get; }

			public int TotalRows { get; }

			private Page(int index, int totalRows)
			{
				Index = index;
				TotalRows = totalRows;
			}

			public static Page FromRow(int row, int totalRows)
			{
				return new Page(row / PageSize, totalRows);
			}

			public static Page FromPage(int page, int totalRows)
			{
				return new Page(page, totalRows);
			}

			public Page? RevisionHeadersPreloadPossible(int row, List<DecoratedRevision> decoratedRevisions)
			{
				if (!UpperHalf(Rows).Contains(row))
				{
					return null;
				}
				Page? nextPage = NextPage;
				if (nextPage.HasValue)
				{
					Page valueOrDefault = nextPage.GetValueOrDefault();
					int firstRow = valueOrDefault.Rows.Start;
					if (firstRow >= decoratedRevisions.Count || decoratedRevisions[firstRow]?.IsRevisionHeaderLoaded != true)
					{
						return valueOrDefault;
					}
					return null;
				}
				return null;
			}

			private static Range UpperHalf(Range range)
			{
				return new Range(range.Start + range.Length / 2, range.End);
			}
		}

		public Action OnFetchRevisionsNeeded;

		private JobQueue _jobQueue;

		private RepositoryStashes _stashes = RepositoryStashes.Empty;

		private RepositoryReferences _references = RepositoryReferences.Empty;

		private RepositoryRemotes _remotes = RepositoryRemotes.Empty;

		private RepositoryWorktrees _worktrees = RepositoryWorktrees.Empty;

		private bool _showStashesInRevisionList = true;

		private bool _reflog;

		private UserColors _userColors = UserColors.Empty;

		private GitModule _gitModule;

		private RevisionVisualGraph _visualGraph = new();

		private RevisionContextSearch? _contextSearch;
		private readonly List<int> _contextMatchRows = new();
		private int _contextRowsScanned;

		[Null]
		private RevisionSidebarSearch _sidebarSearch;

		private List<DecoratedRevision> _decoratedRevisions = new List<DecoratedRevision>();

		private readonly List<LocalBranchViewModel> _localBranchLabels = new();

		private bool _filterBranchesContainsActiveBranch;

		private HashSet<Sha> _reachableChildren;

		private HashSet<Sha> _aheadChildren = new HashSet<Sha>();

		private HashSet<Sha> _behindChildren = new HashSet<Sha>();

		private LruCache<Sha, RevisionHeader> _headerCache = new LruCache<Sha, RevisionHeader>(Page.PageSize * 2);

		private volatile HashSet<int> _activePageRequests = new HashSet<int>();

		// Only store the incoming layout at page boundaries. Seeking over a page
		// advances lanes and reachability without creating its row view models.
		private sealed class PageState
		{
			internal Line[] Lines;
			internal Sha[] Reachable;
			internal Sha[] Ahead;
			internal Sha[] Behind;
		}

		private readonly List<PageState> _pageStates = new();
		private int _nextRow;
		internal Func<GitModule, Sha[], RevisionHeader[]> HeaderReader { get; set; }
		private readonly HashSet<int> _failedPages = new();
		internal event Action<int> HeaderFailuresChanged;

		private List<Line> _lines1 = new List<Line>(128);

		private List<Line> _lines2 = new List<Line>(128);

		private static readonly byte _maxLineCount = 200;

		public int Count => _visualGraph.Count;

		public DecoratedRevision HeadRevision
		{
			get
			{
				int? headRow = HeadRow;
				if (headRow.HasValue)
				{
					int valueOrDefault = headRow.GetValueOrDefault();
					return GetDecoratedRevisionAtRow(valueOrDefault);
				}
				return null;
			}
		}

		public int? HeadRow
		{
			get
			{
				Sha? headSha = _references.HeadSha;
				if (headSha.HasValue)
				{
					Sha valueOrDefault = headSha.GetValueOrDefault();
					return FindRowBySha(valueOrDefault);
				}
				return null;
			}
		}

		public CollapseState CollapseState => _visualGraph.CollapseState;

		public RevisionStorage RevisionStorage => _visualGraph.RevisionStorage;

		public GitModule GitModule => _gitModule;

		public RevisionContextSearch? ContextSearch => _contextSearch;

		public int? ContextSearchCount => _contextSearch?.MatchCount;

		bool IList.IsReadOnly
		{
			get
			{
				throw new NotImplementedException();
			}
		}

		bool IList.IsFixedSize
		{
			get
			{
				throw new NotImplementedException();
			}
		}

		int ICollection.Count => Count;

		object ICollection.SyncRoot
		{
			get
			{
				throw new NotImplementedException();
			}
		}

		bool ICollection.IsSynchronized
		{
			get
			{
				throw new NotImplementedException();
			}
		}

		object IList.this[int index]
		{
			get
			{
				return GetDecoratedRevisionAtRow(index);
			}
			set
			{
				throw new NotImplementedException();
			}
		}

		public event NotifyCollectionChangedEventHandler CollectionChanged;

		public void Reload(JobQueue jobQueue, RevisionStorage revisionStorage, RepositoryStashes stashes, RepositoryReferences references, RepositoryRemotes remotes, RepositoryWorktrees worktrees, bool showStashesInRevisionList, bool reflog, CollapseState collapseState, UserColors userColors, GitModule gitModule)
		{
			_jobQueue = jobQueue;
			_stashes = stashes;
			_references = references;
			_remotes = remotes;
			_worktrees = worktrees;
			_showStashesInRevisionList = showStashesInRevisionList;
			_reflog = reflog;
			_userColors = userColors;
			if (_gitModule != gitModule)
			{
				_contextSearch = null;
				_sidebarSearch = null;
			}
			_sidebarSearch?.ClearRows();
			ResetContextIndex();
			if (_gitModule != gitModule || worktrees.Items.Length == 0) _otherTrees.Clear();
			_gitModule = gitModule;
			_visualGraph = RevisionVisualGraph.Create(revisionStorage, references, stashes, showStashesInRevisionList, reflog, collapseState);
			_activePageRequests = new HashSet<int>();
			_pageStates.Clear();
			_nextRow = 0;
			_failedPages.Clear();
			HeaderFailuresChanged?.Invoke(0);
			_localBranchLabels.Clear();
			_decoratedRevisions = new List<DecoratedRevision>(Count);
			_reachableChildren = null;
			_aheadChildren = new HashSet<Sha>();
			_behindChildren = new HashSet<Sha>();
			_lines1.Clear();
			_lines2.Clear();
			LocalBranch activeBranch = references.ActiveBranch;
			if (activeBranch != null)
			{
				string upstreamFullReference = activeBranch.UpstreamFullReference;
				if (upstreamFullReference != null)
				{
					RemoteBranch remoteBranch = IReadOnlyListExtensions.FirstItem(references.RemoteBranches, (RemoteBranch x) => x.FullReference == upstreamFullReference);
					if (remoteBranch != null)
					{
						_aheadChildren.Add(activeBranch.Sha);
						_behindChildren.Add(remoteBranch.Sha);
					}
				}
				_filterBranchesContainsActiveBranch = references.FilterReferences.ContainsItem((string x) => x == activeBranch.FullReference);
			}
			else
			{
				_filterBranchesContainsActiveBranch = false;
			}
			this.CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
		}

		// 其他工作树切换分支时，只更新已创建的分支图标。后续滚入的行读取新快照。
		private Dictionary<Sha, WorkspaceStatus[]> _otherTrees = new();

		internal void ShowWorktrees(Dictionary<Sha, WorkspaceStatus[]> trees)
		{
			if (trees.Count == 0 && _otherTrees.Count == 0) return;
			_otherTrees = trees;
			// Never walk the revision graph or materialize an unloaded page to add a badge.
			foreach (var item in _decoratedRevisions)
				if (item != null) item.ShowWorktrees(trees.GetValueOrDefault(item.Sha));
		}

		internal void UpdateWorktrees(RepositoryWorktrees worktrees)
		{
			_worktrees = worktrees;
			foreach (var label in _localBranchLabels)
			{
				label.UpdateWorktree(worktrees);
			}
		}

		public void Extend(RevisionStorage newRevisionStorage, RevisionContextSearch? contextSearch = null)
		{
			if (_visualGraph.RevisionStorage != newRevisionStorage)
			{
				int count = _visualGraph.Count;
				_visualGraph.Extend(newRevisionStorage, _references, _showStashesInRevisionList, _reflog);
				if (_contextSearch.HasValue || contextSearch.HasValue) SetContextSearch(contextSearch);
				int newCount = _visualGraph.Count;
				if (newCount > count)
				{
					// Avalonia needs one range event. Do not allocate or decorate the
					// entire prefix just to supply NewItems.Count.
					var added = new AddedRows(this, count, newCount - count);
					this.CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, added, count));
				}
			}
		}

		private sealed class AddedRows(RevisionsDataSource owner, int start, int length) : IList
		{
			public int Count => length;
			public bool IsFixedSize => true;
			public bool IsReadOnly => true;
			public bool IsSynchronized => false;
			public object SyncRoot => this;
			public object this[int index]
			{
				get
				{
					if ((uint)index >= (uint)length) throw new ArgumentOutOfRangeException(nameof(index));
					owner.EnsureDecorated(Page.FromRow(start + index, owner.Count));
					return owner._decoratedRevisions[start + index];
				}
				set => throw new NotSupportedException();
			}
			public IEnumerator GetEnumerator()
			{
				for (int i = 0; i < length; i++) yield return this[i];
			}
			public int IndexOf(object value)
			{
				int i = ((IList)owner).IndexOf(value) - start;
				return (uint)i < (uint)length ? i : -1;
			}
			public bool Contains(object value) => IndexOf(value) >= 0;
			public void CopyTo(Array array, int index)
			{
				foreach (object row in this) array.SetValue(row, index++);
			}
			public int Add(object value) => throw new NotSupportedException();
			public void Clear() => throw new NotSupportedException();
			public void Insert(int index, object value) => throw new NotSupportedException();
			public void Remove(object value) => throw new NotSupportedException();
			public void RemoveAt(int index) => throw new NotSupportedException();
		}

		public (IReadOnlyList<int>, HashSet<Sha>) FindRowsBySha(IReadOnlyList<Sha> shas)
		{
			return _visualGraph.FindRowsBySha(shas);
		}

		public bool IsRowCollapsed(int row)
		{
			return _visualGraph.IsRowCollapsed(row);
		}

		public DecoratedRevision GetDecoratedRevisionAtRow(int row)
		{
			EnsureRevisionLoaded(row);
			return _decoratedRevisions[row];
		}

		public Sha ShaAtRow(int row)
		{
			return _visualGraph.GetShaAtRow(row);
		}

		public int? FindRowBySha(Sha sha)
		{
			return _visualGraph.FindRowsBySha(new Sha[1] { sha }).Item1.FirstItemStruct();
		}

		public void RefreshTheme()
		{
			foreach (DecoratedRevision decoratedRevision in _decoratedRevisions)
			{
				decoratedRevision?.RefreshTheme();
			}
		}

		private void ResetContextIndex()
		{
			_contextMatchRows.Clear();
			_contextRowsScanned = 0;
		}

		public void SetContextSearch(RevisionContextSearch? contextSearch)
		{
			_contextSearch = contextSearch;
			ResetContextIndex();
			foreach (var row in _decoratedRevisions)
				if (row != null) RefreshSearchHighlighting(row.Row);
		}

		public void SetSidebarSearch([Null] RevisionSearchQuery query)
		{
			_sidebarSearch = string.IsNullOrEmpty(query?.SearchString) ? null : new RevisionSidebarSearch(query);
			foreach (var row in _decoratedRevisions)
			{
				if (row == null) continue;
				_sidebarSearch?.TrackRow(row.Sha, row.Row);
				RefreshSearchHighlighting(row.Row);
			}
		}

		private (bool match, string subject, string text) SearchHighlighting(Sha sha)
		{
			if (_contextSearch is { } context)
				return context.IsMatch(sha) ? (true, context.SearchString, context.SearchString) : default;
			if (_sidebarSearch == null || !_sidebarSearch.Match(sha)) return default;
			var query = _sidebarSearch.Query;
			return (true, query.Type == RevisionSearchType.Message ? query.SearchString : null, null);
		}

		private void RefreshSearchHighlighting(int index)
		{
			var row = _decoratedRevisions[index];
			var highlight = SearchHighlighting(row.Sha);
			row.IsSearchMatch = highlight.match;
			row.SubjectSearchString = highlight.subject;
			row.SearchString = highlight.text;
		}

		public int? NextContextSearchMatch(int start, bool initialJump)
		{
			if (_contextSearch is not { MatchCount: > 0 } search) return null;
			int first = Math.Clamp(start, 0, Count);
			if (!initialJump && start >= 0 && first < Count) first++;
			for (int i = first; i < Count; i++)
				if (search.IsMatch(_visualGraph.GetShaAtRow(i))) return i;
			if (initialJump)
				for (int i = 0; i < first; i++)
					if (search.IsMatch(_visualGraph.GetShaAtRow(i))) return i;
			return null;
		}

		public int? PreviousContextSearchMatch(int start)
		{
			if (_contextSearch is not { MatchCount: > 0 } search) return null;
			for (int i = Math.Clamp(start, 0, Count) - 1; i >= 0; i--)
				if (search.IsMatch(_visualGraph.GetShaAtRow(i))) return i;
			return null;
		}

		// Index only the prefix the user has reached. Subsequent F3 jumps
		// inspect new rows once, and backward jumps use the sorted index.
		public int? GetContextSearchMatchOrdinal(int rowIndex)
		{
			if (_contextSearch is not { MatchCount: > 0 } search || rowIndex < 0 || rowIndex >= Count ||
				!search.IsMatch(_visualGraph.GetShaAtRow(rowIndex))) return null;
			for (; _contextRowsScanned <= rowIndex; _contextRowsScanned++)
				if (search.IsMatch(_visualGraph.GetShaAtRow(_contextRowsScanned)))
					_contextMatchRows.Add(_contextRowsScanned);
			return _contextMatchRows.BinarySearch(rowIndex) + 1;
		}

		public int ContextSearchMatchCount => _contextSearch?.MatchCount ?? 0;

		public void AddSidebarSearchMatch(string searchQuery, Sha sha)
		{
			if (_sidebarSearch == null || _sidebarSearch.Query.SearchString != searchQuery) return;
			_sidebarSearch.AddSearchMatch(sha, RefreshSearchHighlighting);
		}

		private void FetchRevisionsIfNeeded(int row)
		{
			if (_visualGraph.RevisionStorage.HasMore && _visualGraph.Count - row <= 5000)
			{
				OnFetchRevisionsNeeded?.Invoke();
			}
		}

		private void EnsureRevisionLoaded(int row)
		{
			FetchRevisionsIfNeeded(row);
			var page = Page.FromRow(row, Count);
			if (row < _decoratedRevisions.Count && _decoratedRevisions[row]?.IsRevisionHeaderLoaded == true)
			{
				var next = page.RevisionHeadersPreloadPossible(row, _decoratedRevisions);
				if (!next.HasValue) return;
				page = next.Value;
			}
			EnsureDecorated(page);
			LoadHeaders(page);
		}

		internal void RetryHeaders()
		{
			int[] pages = _failedPages.ToArray();
			_failedPages.Clear();
			HeaderFailuresChanged?.Invoke(0);
			foreach (int index in pages)
			{
				// An append can grow a failed partial page while it is off screen.
				// Its new rows may not have been requested by Avalonia yet.
				var page = Page.FromPage(index, Count);
				if (page.Rows.Start >= Count) continue;
				EnsureDecorated(page);
				LoadHeaders(page);
			}
		}

		private void LoadHeaders(Page page)
		{
			var module = _gitModule;
			var reader = HeaderReader;
			var requests = _activePageRequests;
			if ((module == null && reader == null) || _failedPages.Contains(page.Index) || !requests.Add(page.Index)) return;

			var rows = new List<DecoratedRevision>();
			for (int i = page.Rows.Start; i < page.Rows.End; i++)
			{
				var row = _decoratedRevisions[i];
				if (row == null || row.IsRevisionHeaderLoaded) continue;
				if (_headerCache.TryGet(row.Sha, out var header))
					row.SetRevisionHeader(header, _userColors.GetColorId(header.Author.Email));
				else
					rows.Add(row);
			}
			if (rows.Count == 0)
			{
				requests.Remove(page.Index);
				return;
			}

			var shas = rows.Select(x => x.Sha).ToArray();
			_jobQueue.Add(PreferencesLocalization.Current("Load revision headers"), monitor =>
			{
				RevisionHeader[] headers = null;
				try
				{
					// Retry a transient native failure once, never distribute a short
					// response by index. An old generation cannot release a new page.
					for (int attempt = 0; attempt < 2 && !monitor.IsCanceled; attempt++)
					{
						if (requests != _activePageRequests) return;
						try
						{
							if (reader != null) headers = reader(module, shas);
							else
							{
								var response = new GetRevisionHeadersGitCommand().Execute(module, shas);
								if (response.Succeeded) headers = response.Result;
								else Log.Warn(response.Error.FriendlyDescription);
							}
							if (headers?.Length == rows.Count && Array.TrueForAll(headers, h => h.Author != null))
								break;
							headers = null;
						}
						catch (Exception ex)
						{
							headers = null;
							Log.Warn("Revision headers: " + ex.Message);
						}
						if (attempt == 0 && !monitor.IsCanceled) System.Threading.Thread.Sleep(80);
					}
				}
				finally
				{
					Dispatcher.UIThread.Post(() =>
					{
						requests.Remove(page.Index);
						if (requests != _activePageRequests) return;
						if (headers == null || monitor.IsCanceled)
						{
							_failedPages.Add(page.Index);
							HeaderFailuresChanged?.Invoke(_failedPages.Count);
							return;
						}
						for (int j = 0; j < rows.Count; j++)
						{
							if (requests != _activePageRequests) return;
							var header = headers[j];
							_headerCache.Put(shas[j], header);
							rows[j].SetRevisionHeader(header, _userColors.GetColorId(header.Author.Email));
						}
						// Extend may have filled the tail of a previously partial page.
						if (requests != _activePageRequests) return;
						var current = Page.FromPage(page.Index, Count);
						if (current.Rows.End > page.Rows.End && _decoratedRevisions.Count >= current.Rows.End)
							LoadHeaders(current);
					});
				}
			}, JobFlags.Hidden);
		}

		private void EnsureDecorated(Page page)
		{
			var range = page.Rows;
			if (_decoratedRevisions.Count >= range.End && _decoratedRevisions[range.End - 1] != null) return;
			if (_decoratedRevisions.Count < range.End)
				System.Runtime.InteropServices.CollectionsMarshal.SetCount(_decoratedRevisions, range.End);

			// Rewind to the nearest previously visited boundary. PageSize is even:
			// the incoming lines at every boundary are in _lines1.
			if (_nextRow > range.Start || _nextRow / Page.PageSize < Math.Min(page.Index, _pageStates.Count - 1))
			{
				int index = Math.Min(page.Index, _pageStates.Count - 1);
				var saved = _pageStates[index];
				_lines1.Clear();
				_lines1.AddRange(saved.Lines);
				_reachableChildren = saved.Reachable == null ? null : new HashSet<Sha>(saved.Reachable);
				_aheadChildren = new HashSet<Sha>(saved.Ahead);
				_behindChildren = new HashSet<Sha>(saved.Behind);
				_nextRow = index * Page.PageSize;
			}
			while (_nextRow < range.End)
			{
				if (_nextRow == _pageStates.Count * Page.PageSize)
					_pageStates.Add(new PageState
					{
						Lines = _lines1.ToArray(),
						Reachable = _reachableChildren?.ToArray(),
						Ahead = _aheadChildren.ToArray(),
						Behind = _behindChildren.ToArray()
					});
				bool create = _nextRow >= range.Start && _decoratedRevisions[_nextRow] == null;
				var item = DecorateRevision(_nextRow, create);
				if (create) _decoratedRevisions[_nextRow] = item;
				_nextRow++;
			}
		}

		private DecoratedRevision DecorateRevision(int row, bool create)
		{
			Sha shaAtRow = _visualGraph.GetShaAtRow(row);
			Sha value = shaAtRow;
			Sha? headSha = _references.HeadSha;
			bool flag = value == headSha;
			bool isReachable = false;
			if (_references.FilterReferences.Length == 0 || _filterBranchesContainsActiveBranch)
			{
				if (flag)
				{
					isReachable = true;
					_reachableChildren = new HashSet<Sha>();
					ShaBufferIterator visualParentsAtRow = _visualGraph.GetVisualParentsAtRow(row);
					Sha[] items = visualParentsAtRow.Items;
					for (int i = visualParentsAtRow.Start; i < visualParentsAtRow.End; i++)
					{
						_reachableChildren.Add(items[i]);
					}
				}
				else if (_reachableChildren != null && _reachableChildren.Remove(shaAtRow))
				{
					isReachable = true;
					ShaBufferIterator visualParentsAtRow2 = _visualGraph.GetVisualParentsAtRow(row);
					Sha[] items2 = visualParentsAtRow2.Items;
					for (int j = visualParentsAtRow2.Start; j < visualParentsAtRow2.End; j++)
					{
						_reachableChildren.Add(items2[j]);
					}
				}
			}
			else
			{
				isReachable = true;
			}
			ShaBufferIterator visualParentsAtRow3 = _visualGraph.GetVisualParentsAtRow(row);
			GraphInfo graphInfo = ((row % 2 == 0) ? CreateGraph(_lines1, _lines2, visualParentsAtRow3, shaAtRow, create) : CreateGraph(_lines2, _lines1, visualParentsAtRow3, shaAtRow, create));
			ActiveBranchCommitStatus upstreamStatus = ActiveBranchCommitStatus.None;
			if (_aheadChildren.Count > 0 && _behindChildren.Count > 0)
			{
				bool flag2 = _aheadChildren.Remove(shaAtRow);
				bool flag3 = _behindChildren.Remove(shaAtRow);
				if (!(flag2 && flag3))
				{
					if (flag2)
					{
						upstreamStatus = ActiveBranchCommitStatus.Ahead;
						ShaBufferIterator.Enumerator enumerator = visualParentsAtRow3.GetEnumerator();
						while (enumerator.MoveNext())
						{
							Sha current = enumerator.Current;
							_aheadChildren.Add(current);
						}
					}
					else if (flag3)
					{
						upstreamStatus = ActiveBranchCommitStatus.Behind;
						ShaBufferIterator.Enumerator enumerator = visualParentsAtRow3.GetEnumerator();
						while (enumerator.MoveNext())
						{
							Sha current2 = enumerator.Current;
							_behindChildren.Add(current2);
						}
					}
				}
			}
			if (!create) return null;
			_sidebarSearch?.TrackRow(shaAtRow, row);
			var (searchMatch, subjectSearchString, searchString) = SearchHighlighting(shaAtRow);
			ReferenceViewModel[] references;
			if (_visualGraph.IsStash(row))
			{
				ReferenceViewModel[] array = new StashReferenceViewModel[1]
				{
					new StashReferenceViewModel(graphInfo.CurrentCommitColumn, _visualGraph.GetStashRevisionAtRow(row))
				};
				references = array;
			}
			else
			{
				references = CreateReferenceViewModels(shaAtRow, graphInfo.CurrentCommitColumn, _references, _remotes, _worktrees);
			}
			var decorated = new DecoratedRevision(row, _visualGraph, flag, references, isReachable, upstreamStatus, graphInfo, searchMatch, subjectSearchString, searchString);
			if (_otherTrees.Count != 0) decorated.ShowWorktrees(_otherTrees.GetValueOrDefault(shaAtRow));
			return decorated;
		}

		[Null]
		private ReferenceViewModel[] CreateReferenceViewModels(Sha sha, int graphColumn, RepositoryReferences repositoryReferences, RepositoryRemotes remotes, RepositoryWorktrees worktrees)
		{
			if (!repositoryReferences.ReferencesBySha.TryGetValue(sha, out var value))
			{
				return null;
			}
			Reference[] items = repositoryReferences.Items;
			List<ReferenceViewModel> list = new List<ReferenceViewModel>(value.Length);
			for (int i = 0; i < value.Length; i++)
			{
				Reference reference = items[value[i]];
				if (repositoryReferences.IsHidden(reference))
				{
					continue;
				}
				if (!(reference is LocalBranch localBranch))
				{
					RemoteBranch remoteBranch = reference as RemoteBranch;
					if (remoteBranch == null)
					{
						if (!(reference is Tag tag))
						{
							if (reference is BisectMark bisectMark)
							{
								list.Add(new BisectMarkViewModel(graphColumn, bisectMark));
							}
						}
						else
						{
							list.Add(new TagViewModel(graphColumn, tag));
						}
					}
					else
					{
						global::Avalonia.Media.IImage remoteIcon = IReadOnlyListExtensions.FirstItem(remotes.Items, (Remote x) => x.Name == remoteBranch.Remote)?.Icon;
						list.Add(new RemoteBranchViewModel(graphColumn, remoteBranch, remoteIcon));
					}
				}
				else
				{
					bool isWorktree = worktrees.WorktreesByFullReference.ContainsKey(localBranch.FullReference);
					var label = new LocalBranchViewModel(graphColumn, localBranch, isWorktree);
					_localBranchLabels.Add(label);
					list.Add(label);
				}
			}
			ReferenceViewModel[] array = list.ToArray();
			SortReferenceViewModels(array);
			return array;
		}

		private static void SortReferenceViewModels(ReferenceViewModel[] items)
		{
			Array.Sort(items, (ReferenceViewModel x, ReferenceViewModel y) => NaturalStringComparer.Instance.Compare(x.Reference.FullReference, y.Reference.FullReference));
			if (!ForkPlusSettings.Default.CompactBranchLabels)
			{
				return;
			}
			for (int i = 0; i < items.Length && items[i].Reference is LocalBranch { UpstreamFullReference: var upstreamFullReference }; i++)
			{
				if (upstreamFullReference == null)
				{
					continue;
				}
				ReferenceViewModel referenceViewModel = items[i];
				for (int j = i + 1; j < items.Length; j++)
				{
					if (items[j] is RemoteBranchViewModel remoteBranchViewModel && remoteBranchViewModel.RemoteBranch.FullReference == upstreamFullReference)
					{
						remoteBranchViewModel.HasDownstream = true;
						for (int k = i; k < j; k++)
						{
							items[k] = items[k + 1];
						}
						items[j] = referenceViewModel;
						i--;
						break;
					}
				}
			}
		}

		private static GraphInfo CreateGraph(List<Line> previousLines, List<Line> currentLines, ShaBufferIterator parents, Sha sha, bool create)
		{
			byte b = byte.MaxValue;
			byte laneIndex = byte.MaxValue;
			bool flag = false;
			List<GraphLine> list = create ? new List<GraphLine>(previousLines.Count + 1) : null;
			currentLines.Clear();
			ShaBufferIterator.Enumerator enumerator = parents.GetEnumerator();
			Sha? sha2 = ((!enumerator.MoveNext()) ? null : new Sha?(enumerator.Current));
			for (int i = 0; i < previousLines.Count; i++)
			{
				Line item = previousLines[i];
				if (item.NextSha != sha)
				{
					list?.Add(new GraphLine(item.Id, (byte)i, (byte)currentLines.Count, (byte)currentLines.Count));
					currentLines.Add(item);
				}
				else if (!flag)
				{
					flag = true;
					b = (byte)currentLines.Count;
					laneIndex = item.Id;
					if (!sha2.HasValue)
					{
						list?.Add(new GraphLine(item.Id, (byte)i, b, byte.MaxValue));
						continue;
					}
					currentLines.Add(new Line(sha2.Value, item.Id));
					list?.Add(new GraphLine(item.Id, (byte)i, b, b));
				}
				else
				{
					list?.Add(new GraphLine(item.Id, (byte)i, b, byte.MaxValue));
				}
			}
			if (currentLines.Count < _maxLineCount)
			{
				if (!flag && sha2.HasValue)
				{
					b = (byte)currentLines.Count;
					Line item2 = new Line(sha2.Value, b);
					currentLines.Add(item2);
					laneIndex = item2.Id;
					list?.Add(new GraphLine(item2.Id, byte.MaxValue, b, b));
				}
				Sha[] items = parents.Items;
				for (int j = parents.Start + 1; j < parents.End; j++)
				{
					Sha sha3 = items[j];
					byte b2 = 0;
					bool flag2 = false;
					foreach (Line currentLine in currentLines)
					{
						if (currentLine.NextSha == sha3)
						{
							list?.Add(new GraphLine(currentLine.Id, byte.MaxValue, b, b2));
							flag2 = true;
							break;
						}
						b2++;
					}
					if (!flag2)
					{
						Line item3 = new Line(sha3, (byte)currentLines.Count);
						list?.Add(new GraphLine(item3.Id, byte.MaxValue, b, (byte)currentLines.Count));
						currentLines.Add(item3);
					}
				}
			}
			return create ? new GraphInfo(list.ToArray(), b, laneIndex) : null;
		}

		int IList.Add(object value)
		{
			throw new NotImplementedException();
		}

		bool IList.Contains(object value)
		{
			// 与 IndexOf 语义对齐（引用匹配当前已物化行）。WPF 版遍历 _decoratedRevisions
			// 引用比较，行为等价；改为复用 IndexOf 的 O(1) 快路径。
			return ((IList)this).IndexOf(value) >= 0;
		}

		void IList.Clear()
		{
			throw new NotImplementedException();
		}

		int IList.IndexOf(object value)
		{
			// v3.12 修复（启动后底部 tab/右键菜单状态错乱）：原先恒返回 -1，违反 IList 契约。
			// Avalonia SelectionModel 的 item→index 解析（SelectedItems.Add / SelectedItem /
			// ScrollIntoView 等）全部依赖 IndexOf：返回 -1 时 SelectedItems.Add(item) 会产生
			// 无法解析索引的"孤儿选中项"，后续按索引的选中（如 ApplyContainerSelection 的
			// container.IsSelected=true）再叠加一次 → 同一项在 SelectedItems 里出现两次 →
			// 被误判为双选（Range）→ 底部"提交/文件树"tab 变灰、右键菜单变成多选菜单，
			// 直到用户手动点击其他行再点回才恢复。
			// DecoratedRevision.Row 与本数据源索引 1:1（未访问的页保留空位），
			// 用 Row + 引用校验做 O(1) 精确解析；非当前实例（如 Reload 后的旧实例）返回 -1。
			if (value is DecoratedRevision decoratedRevision)
			{
				int row = decoratedRevision.Row;
				if (row >= 0 && row < _decoratedRevisions.Count && ReferenceEquals(_decoratedRevisions[row], decoratedRevision))
				{
					return row;
				}
			}
			return -1;
		}

		void IList.Insert(int index, object value)
		{
			throw new NotImplementedException();
		}

		void IList.Remove(object value)
		{
			throw new NotImplementedException();
		}

		void IList.RemoveAt(int index)
		{
			throw new NotImplementedException();
		}

		void ICollection.CopyTo(Array array, int index)
		{
			throw new NotImplementedException();
		}

		// Migration note：WPF 版返回 _decoratedRevisions.GetEnumerator()（仅"已物化"行，Reload 后为空）。
		// WPF ItemContainerGenerator 生成容器走 Count + IList 索引器（GetDecoratedRevisionAtRow 惰性物化），
		// 枚举器从不参与容器生成 → 空枚举器在 WPF 下无影响（潜伏契约违背：Count=1 但枚举 0 项）。
		// Avalonia 12 PanelContainerGenerator.OnItemsChanged 的 Reset 分支改用 foreach 枚举 ItemsView
		// （ItemCollection.GetEnumerator → Source.GetEnumerator）生成容器 → 枚举空列表 = 0 容器 = 列表空白。
		// 修正：按行枚举（与索引器/Count 语义一致，逐行惰性物化），[probe] 迁移期实证。
		// 注：当前 ItemsPanel 是非虚拟化 StackPanel，大仓库全量物化有性能代价，后续切 VirtualizingStackPanel 优化。
		IEnumerator IEnumerable.GetEnumerator()
		{
			int count = Count;
			for (int i = 0; i < count; i++)
			{
				yield return GetDecoratedRevisionAtRow(i);
			}
		}
	}
}
