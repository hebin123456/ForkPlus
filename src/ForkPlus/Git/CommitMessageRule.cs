using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.Git
{
	internal sealed class CommitMessageRule
	{
		private int _revision;

		// One instance per editor. Coalesce typing and AI chunks and never publish stale results.
		internal async void Schedule(string pattern, string message, Action<string> showWarning)
		{
			int revision = ++_revision;
			if (string.IsNullOrWhiteSpace(pattern))
				return;

			await Task.Delay(250);
			if (revision != _revision)
				return;

			string warning = await Task.Run(() => Check(pattern, message));
			if (revision == _revision && warning != null)
				showWarning(warning);
		}

		internal static string Resolve(GitModule module)
		{
			if (module?.Settings?.SkipCommitMessage == true)
				return null;

			string local = module?.Settings?.CommitMessageRegex;
			return string.IsNullOrWhiteSpace(local) ? ForkPlusSettings.Default.CommitMessageRegex : local;
		}

		// The server checks title + one LF + body, without Git's blank separator.
		private static string Normalize(string message)
		{
			string text = message.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n');
			int split = text.IndexOf('\n');
			if (split < 0)
				return text;

			string title = text[..split].TrimEnd();
			string body = text[(split + 1)..].TrimStart('\n');
			return body.Length == 0 ? title : title + "\n" + body;
		}

		// Null requests a syntax check. An empty message is still matched.
		internal static string Check(string pattern, string message = null)
		{
			if (string.IsNullOrWhiteSpace(pattern))
				return null;

			string unavailable = PreferencesLocalization.Current("Could not run the Go regular expression checker.");
			using var process = new Process
			{
				StartInfo = new ProcessStartInfo
				{
					FileName = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "ForkPlus.GoRegex.exe" : "ForkPlus.GoRegex"),
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardInput = true,
					RedirectStandardOutput = true,
					StandardInputEncoding = new UTF8Encoding(false),
					StandardOutputEncoding = Encoding.UTF8
				}
			};
			try
			{
				process.Start();
				using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
				using var registration = timeout.Token.Register(() =>
				{
					try { if (!process.HasExited) process.Kill(); }
					catch (Exception) { /* Process exited concurrently. */ }
				});
				Task<string> output = process.StandardOutput.ReadToEndAsync();
				using (var input = process.StandardInput)
				{
					input.Write(JsonSerializer.Serialize(new { Pattern = pattern, Message = message == null ? null : Normalize(message) }));
				}
				process.WaitForExit();
				string detail = output.GetAwaiter().GetResult();
				if (timeout.IsCancellationRequested)
					return unavailable;

				return process.ExitCode switch
				{
					0 => null,
					1 => PreferencesLocalization.FormatCurrent("Commit message does not match configured regex: {0}", pattern),
					2 => PreferencesLocalization.FormatCurrent("Invalid Go regular expression: {0}", detail),
					_ => unavailable
				};
			}
			catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException or UnauthorizedAccessException)
			{
				return unavailable;
			}
		}
	}
}
