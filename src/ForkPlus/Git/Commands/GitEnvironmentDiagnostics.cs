using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ForkPlus.Git.Commands
{
	internal static class GitEnvironmentDiagnostics
	{
		// Resolve paths off the UI thread too. Desktop launchers may require a shell lookup.
		internal static async Task<string> CollectAsync(Func<string, string> translate, CancellationToken token)
		{
			string git = App.GitPath;
			string path = App.PrependGitMmDirectoryToPath(Environment.GetEnvironmentVariable("PATH"));
			string source = git == null ? "" : git == App.EnvironmentGitInstancePath ? "ENV" :
				git == App.ForkGitInstancePath ? "ForkPlus" : git == App.SystemGitInstancePath ? translate("System") : translate("Custom");
			var rows = await Task.WhenAll(
				Describe("Git", git, source, GitVersionChecker.MinimumRequiredVersion),
				Describe("Git LFS", git, "git lfs", null),
				Describe("git-mm", App.GitMmPath, null, GitMmVersionChecker.MinimumRequiredVersion),
				Describe("git-ai", App.GitAiPath, null, GitAiVersionChecker.MinimumRequiredVersion));
			return string.Join(Environment.NewLine, rows);

			async Task<string> Describe(string name, string exe, string origin, Version minimum)
			{
				bool lfs = name == "Git LFS";
				string version = await ProbeAsync(exe, lfs, path, TimeSpan.FromSeconds(5), token, name == "git-ai");
				string status = version;
				if (version == null)
					status = translate("Unavailable");
				else if (version == "")
					status = translate("Timed out");
				else if (minimum != null && Version.TryParse(version.Split('.').Length == 2 ? version + ".0" : version, out var current) && current < minimum)
					status += "  (" + translate("Requires version") + " ≥ " + minimum + ")";
				string heading = string.IsNullOrEmpty(origin) ? name : $"{name} ({origin})";
				return $"{heading}    {status}" + (lfs || string.IsNullOrWhiteSpace(exe) ? "" : Environment.NewLine + "    " + exe);
			}
		}

		// Capture only the version number. Never include arbitrary command output in a copied report.
		internal static async Task<string> ProbeAsync(string exe, bool lfs, string path, TimeSpan timeout, CancellationToken token, bool gitAi = false)
		{
			token.ThrowIfCancellationRequested();
			if (string.IsNullOrWhiteSpace(exe))
				return null;
			var start = new ProcessStartInfo(exe)
			{
				WorkingDirectory = AppContext.BaseDirectory,
				UseShellExecute = false, CreateNoWindow = true,
				RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true
			};
			if (lfs)
				start.ArgumentList.Add("lfs");
			start.ArgumentList.Add(lfs ? "version" : "--version");
			BundledGit.Configure(exe, path, (key, value) => start.Environment[key] = value);
			using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
			deadline.CancelAfter(timeout);
			using var process = new Process { StartInfo = start };
			try
			{
				if (!process.Start())
					return null;
				process.StandardInput.Close();
				var stdout = ReadPrefixAsync(process.StandardOutput, deadline.Token);
				var stderr = ReadPrefixAsync(process.StandardError, deadline.Token);
				await Task.WhenAll(process.WaitForExitAsync(deadline.Token), stdout, stderr).WaitAsync(deadline.Token);
				if (process.ExitCode != 0)
					return null;
				string output = await stdout + "\n" + await stderr;
				if (gitAi && GitAiVersionChecker.LooksLikeGitProxyVersionOutput(output))
					return null;
				var match = Regex.Match(output, @"(?<!\d)\d{1,9}\.\d{1,9}(?:\.\d{1,9}){0,2}\b");
				return match.Success ? match.Value : null;
			}
			catch (OperationCanceledException)
			{
				try { process.Kill(entireProcessTree: true); }
				catch (InvalidOperationException) { }
				catch (System.ComponentModel.Win32Exception) { }
				token.ThrowIfCancellationRequested();
				return "";
			}
			catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
			{
				return null;
			}
		}

		private static async Task<string> ReadPrefixAsync(StreamReader reader, CancellationToken token)
		{
			var buffer = new char[1024];
			int count = await reader.ReadBlockAsync(buffer.AsMemory(), token);
			string prefix = new string(buffer, 0, count);
			// Drain both streams even when a wrapper prints a large banner.
			while (count == buffer.Length)
				count = await reader.ReadBlockAsync(buffer.AsMemory(), token);
			return prefix;
		}
	}
}
