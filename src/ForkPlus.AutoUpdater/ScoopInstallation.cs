using System;
using System.IO;

namespace ForkPlus.AutoUpdater
{
	// Shared by the app and updater. Scoop can use custom roots, a "current"
	// junction or a physical version directory, including global installs.
	internal static class ScoopInstallation
	{
		internal static bool IsManaged(string directory)
		{
			var app = new DirectoryInfo(directory).Parent;
			return string.Equals(app?.Name, "forkplus", StringComparison.OrdinalIgnoreCase)
				&& string.Equals(app.Parent?.Name, "apps", StringComparison.OrdinalIgnoreCase)
				&& (HasMetadata(directory, "scoop-") || HasMetadata(directory, ""));
		}

		private static bool HasMetadata(string directory, string prefix)
		{
			return File.Exists(Path.Combine(directory, prefix + "install.json"))
				&& File.Exists(Path.Combine(directory, prefix + "manifest.json"));
		}

		internal static bool IsCurrent => OperatingSystem.IsWindows() && IsManaged(AppContext.BaseDirectory);
	}
}
