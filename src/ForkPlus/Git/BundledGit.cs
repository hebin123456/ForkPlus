using System;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Xml.Linq;

namespace ForkPlus.Git
{
	internal static class BundledGit
	{
		private static readonly Lazy<string> Instance = new(() =>
		{
			try
			{
				if (!Path.IsPathFullyQualified(App.ForkDirectoryPath))
					return null;
				return Install(Path.Combine(AppContext.BaseDirectory, "git.tar.gz"),
					Path.Combine(App.ForkDirectoryPath, "gitInstance"), RuntimeInformation.RuntimeIdentifier);
			}
			catch (Exception ex)
			{
				Log.Warn("Bundled Git unavailable, falling back to an installed Git", ex);
				return null;
			}
		});

		internal static string PathToGit => Instance.Value;

		internal static string ExpectedHash(string rid)
		{
			using var manifest = typeof(BundledGit).Assembly.GetManifestResourceStream("ForkPlus.BundledGit.props");
			var entry = XDocument.Load(manifest).Descendants("GitBundle")
				.SingleOrDefault(item => (string)item.Attribute("Include") == rid);
			return (string)entry?.Attribute("Sha256");
		}

		internal static string Install(string archive, string parent, string rid)
		{
			if (!File.Exists(archive))
				return null;
			string hash = ExpectedHash(rid);
			if (hash == null)
				return null;
			string root = Path.Combine(parent, rid + "-" + hash[..16]);
			string relative = OperatingSystem.IsWindows() ? Path.Combine("cmd", "git.exe") : Path.Combine("bin", "git");
			string executable = Path.Combine(root, relative);
			if (File.Exists(executable))
				return executable;

			// Verify and extract from the same handle. A concurrent launch can only
			// see a complete installation after the same-volume directory move.
			using var input = File.OpenRead(archive);
			if (!SHA256.HashData(input).AsSpan().SequenceEqual(Convert.FromHexString(hash)))
				throw new InvalidDataException("Bundled Git checksum mismatch");
			input.Position = 0;
			Directory.CreateDirectory(parent);
			string temp = Path.Combine(parent, ".install-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(temp);
			try
			{
				using (var gzip = new GZipStream(input, CompressionMode.Decompress))
					TarFile.ExtractToDirectory(gzip, temp, overwriteFiles: false);

				using var check = Process.Start(new ProcessStartInfo(Path.Combine(temp, relative), "--version")
				{
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					WorkingDirectory = temp
				});
				if (!check.WaitForExit(5000))
				{
					check.Kill(entireProcessTree: true);
					throw new TimeoutException("Bundled Git did not start");
				}
				if (check.ExitCode != 0)
					throw new InvalidDataException("Bundled Git version check failed");

				try
				{
					Directory.Move(temp, root);
				}
				catch (IOException) when (File.Exists(executable))
				{
					// Another ForkPlus process published this exact archive first.
				}
				return executable;
			}
			finally
			{
				if (Directory.Exists(temp))
					Directory.Delete(temp, recursive: true);
			}
		}

		// Only affect children of this particular Git instance. The Unix builds
		// have a compile-time /libexec/git-core prefix and need relocation.
		internal static void Configure(string executable, string path, Action<string, string> set)
		{
			if (!Instance.IsValueCreated || executable == null || executable != Instance.Value)
			{
				if (path != null)
					set("PATH", path);
				return;
			}
			ConfigureBundle(executable, path ?? Environment.GetEnvironmentVariable("PATH"), set);
		}

		internal static void ConfigureBundle(string executable, string path, Action<string, string> set)
		{
			string bin = Path.GetDirectoryName(executable);
			string root = Path.GetDirectoryName(bin);
			string prefix = OperatingSystem.IsWindows()
				? bin + Path.PathSeparator + Path.Combine(root, "usr", "bin")
				: bin;
			set("PATH", string.IsNullOrEmpty(path) ? prefix : prefix + Path.PathSeparator + path);
			if (OperatingSystem.IsWindows())
				return; // cmd/git.exe sets up its own Git for Windows environment.
			set("GIT_EXEC_PATH", Path.Combine(root, "libexec", "git-core"));
			if (Environment.GetEnvironmentVariable("GIT_TEMPLATE_DIR") == null)
				set("GIT_TEMPLATE_DIR", Path.Combine(root, "share", "git-core", "templates"));
			if (Environment.GetEnvironmentVariable("GIT_CONFIG_SYSTEM") == null)
				set("GIT_CONFIG_SYSTEM", Path.Combine(root, "etc", "gitconfig"));
		}
	}
}
