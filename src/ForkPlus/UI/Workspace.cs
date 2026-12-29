using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ForkPlus.Git.Commands;

namespace ForkPlus.UI
{
	public class Workspace
	{
		public string Name { get; internal set; }
		internal Guid Id { get; }
		// Per-session outcomes only. No remote names, URLs or command output in settings.
		internal Dictionary<string, WorkspaceFetchState> LastFetch { get; } = new(WorkspaceScanner.PathComparer);
		internal bool OverviewOpen { get; set; }
		internal bool OverviewSelected { get; set; }
		internal string[] Members { get; private set; }

		// Repositories remains the 5.x editor session, independent of membership.
		public string[] Repositories { get; set; }

		[Null]
		public string ActiveRepository { get; set; }

		public Workspace(string name, string[] repositories, [Null] string activeRepository)
			: this(name, repositories, activeRepository, Guid.NewGuid(), repositories) { }

		internal Workspace(string name, string[] repositories, string activeRepository, Guid id, IEnumerable<string> members)
		{
			Name = name;
			Repositories = repositories;
			ActiveRepository = activeRepository;
			Id = id == Guid.Empty ? Guid.NewGuid() : id;
			Members = NormalizeMembers(members ?? repositories).Distinct(WorkspaceScanner.PathComparer).ToArray();
		}

		private static IEnumerable<string> NormalizeMembers(IEnumerable<string> paths)
		{
			foreach (string path in paths ?? Array.Empty<string>())
			{
				if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) continue;
				string fullPath;
				try { fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); }
				catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { continue; }
				yield return fullPath;
			}
		}

		internal bool ContainsMember(string path) => Members.Contains(path, WorkspaceScanner.PathComparer);

		internal void RemoveRepositories(Func<string, bool> match)
		{
			Members = Array.FindAll(Members, path => !match(path));
			Repositories = Array.FindAll(Repositories ?? Array.Empty<string>(), path => !match(path));
			if (ActiveRepository != null && match(ActiveRepository)) ActiveRepository = null;
			foreach (string key in LastFetch.Keys.Where(match).ToArray()) LastFetch.Remove(key);
		}

		internal void SetMembership(string path, bool include)
		{
			string normalized = NormalizeMembers(new[] { path }).FirstOrDefault();
			if (normalized == null || ContainsMember(normalized) == include) return;
			Members = include ? Members.Append(normalized).ToArray()
				: Members.Where(p => !WorkspaceScanner.PathComparer.Equals(p, normalized)).ToArray();
		}
	}
}
