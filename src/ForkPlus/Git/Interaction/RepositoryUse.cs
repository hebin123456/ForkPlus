using System;
using System.Collections.Generic;
using System.IO;
using ForkPlus.Git.Commands;

namespace ForkPlus.Git.Interaction
{
	// Serialize the idle check with process startup. Never signal an unrelated
	// process, or interrupt an in-flight write just to move a directory.
	internal sealed class RepositoryUse : IDisposable
	{
		private static readonly HashSet<RepositoryUse> Active = new();
		private readonly string _path;
		private readonly bool _exclusive;

		private RepositoryUse(string path, bool exclusive)
		{
			_path = path;
			_exclusive = exclusive;
		}

		internal static bool Contains(string root, string path)
		{
			if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) return false;
			path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
			return WorkspaceScanner.PathComparer.Equals(root, path) ||
				path.StartsWith((Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar),
					OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
		}

		internal static RepositoryUse TryEnter(string path, bool exclusive = false)
		{
			lock (Active)
			{
				foreach (var other in Active)
					if ((other._exclusive && Contains(other._path, path)) || (exclusive && Contains(path, other._path)))
						return null;

				var use = new RepositoryUse(path, exclusive);
				Active.Add(use);
				return use;
			}
		}

		public void Dispose()
		{
			lock (Active) Active.Remove(this);
		}
	}
}
