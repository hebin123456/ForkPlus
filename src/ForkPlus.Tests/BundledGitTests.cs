using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using ForkPlus.Git;
using ForkPlus.Git.Interaction;
using Xunit;

namespace ForkPlus.Tests
{
	public class BundledGitTests
	{
		[Fact]
		public void ReleaseTargetsHaveSeparatePinnedArchives()
		{
			var hashes = new HashSet<string>();
			foreach (var rid in new[] { "osx-arm64", "osx-x64", "linux-arm64", "linux-x64", "win-arm64", "win-x64" })
			{
				var hash = BundledGit.ExpectedHash(rid);
				Assert.Equal(32, Convert.FromHexString(hash).Length);
				Assert.True(hashes.Add(hash));
			}
			Assert.Null(BundledGit.ExpectedHash("linux-x86"));
		}

		[Fact]
		public void MissingOrDamagedArchiveIsNeverExtracted()
		{
			var dir = Directory.CreateTempSubdirectory();
			try
			{
				string archive = Path.Combine(dir.FullName, "git.tar.gz");
				string parent = Path.Combine(dir.FullName, "instances");
				Assert.Null(BundledGit.Install(archive, parent, "linux-x64"));
				File.WriteAllText(archive, "corrupt");
				Assert.Throws<InvalidDataException>(() => BundledGit.Install(archive, parent, "linux-x64"));
				Assert.False(Directory.Exists(parent));
			}
			finally { dir.Delete(true); }
		}

		[Fact]
		public void CustomGitDoesNotInheritBundlePaths()
		{
			var env = new Dictionary<string, string>();
			BundledGit.Configure("/custom/bin/git", "custom-path", env.Add);
			Assert.Equal("custom-path", Assert.Single(env).Value);
		}

		[Fact]
		public void BundledGitUsesItsOwnHelpersInBothProcessRunners()
		{
			if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "git.tar.gz")))
				return;
			Assert.NotNull(BundledGit.PathToGit);
			Assert.Equal(BundledGit.PathToGit, App.GitPath);
			var request = new GitRequest().CurrentDir(AppContext.BaseDirectory).Command("--exec-path");
			foreach (var result in new[] { request.Execute(), request.ExecuteBt() })
			{
				Assert.True(result.Success, result.Stderr);
				Assert.StartsWith(Path.GetDirectoryName(Path.GetDirectoryName(App.GitPath)).Replace('\\', '/'),
					result.Stdout.Trim().Replace('\\', '/'));
			}
		}

		[Fact]
		public void IncompleteCacheCanBeRepairedOfflineWithoutReplacingHealthyInstances()
		{
			string archive = Environment.GetEnvironmentVariable("FORKPLUS_TEST_GIT_ARCHIVE");
			if (string.IsNullOrEmpty(archive))
				return;
			var dir = Directory.CreateTempSubdirectory();
			try
			{
				string rid = RuntimeInformation.RuntimeIdentifier;
				string root = Path.Combine(dir.FullName, rid + "-" + BundledGit.ExpectedHash(rid)[..16]);
				Directory.CreateDirectory(root);
				File.WriteAllText(Path.Combine(root, "keep.txt"), "preserve");
				string git = BundledGit.Install(archive, dir.FullName, rid);
				Assert.True(File.Exists(git));
				Assert.Single(Directory.GetFiles(dir.FullName, "keep.txt", SearchOption.AllDirectories));
				string marker = Path.Combine(root, "marker");
				File.WriteAllText(marker, "healthy");
				Assert.Equal(git, BundledGit.Install(archive, dir.FullName, rid));
				Assert.True(File.Exists(marker));

				File.WriteAllBytes(git, Array.Empty<byte>());
				Assert.Equal(git, BundledGit.Install(archive, dir.FullName, rid));
				Assert.True(new FileInfo(git).Length > 0);
			}
			finally { dir.Delete(true); }
		}

		// The Windows preview jobs pass the very archive included in the distributable.
		// No selected path is interpolated into a command, including this shell probe.
		[Fact]
		public void WindowsConsolesStartInRepositoryWithPublishedGit()
		{
			string archive = Environment.GetEnvironmentVariable("FORKPLUS_TEST_GIT_ARCHIVE");
			if (!OperatingSystem.IsWindows() || string.IsNullOrEmpty(archive)) return;
			var dir = Directory.CreateTempSubdirectory();
			try
			{
				var repo = dir.CreateSubdirectory("工作区 & review");
				string git = BundledGit.Install(archive, dir.FullName, RuntimeInformation.RuntimeIdentifier);
				Assert.True(File.Exists(git));
				string Execute(ProcessStartInfo info)
				{
					info.RedirectStandardOutput = info.RedirectStandardError = info.CreateNoWindow = true;
					info.RedirectStandardInput = true;
					using var process = Process.Start(info);
					process.StandardInput.Close();
					var output = process.StandardOutput.ReadToEndAsync();
					var errors = process.StandardError.ReadToEndAsync();
					if (!process.WaitForExit(30000))
					{
						process.Kill(entireProcessTree: true);
						throw new TimeoutException(Path.GetFileName(info.FileName));
					}
					Assert.True(process.ExitCode == 0, errors.GetAwaiter().GetResult());
					return output.GetAwaiter().GetResult();
				}

				Execute(new ProcessStartInfo(git, "init --quiet") { WorkingDirectory = repo.FullName });
				var ps = UI.ShellTool.Default.ResolveWindowsConsole(repo.FullName, git, [], Environment.SystemDirectory);
				Assert.Equal("powershell.exe", Path.GetFileName(ps.FileName), ignoreCase: true);
				ps.Arguments += " -NoProfile -NonInteractive -Command \"git rev-parse --is-inside-work-tree; git --version\"";
				var output = Execute(ps);
				Assert.Contains("true", output);
				Assert.Contains(Execute(new ProcessStartInfo(git, "--version") { WorkingDirectory = repo.FullName }).Trim(), output);

				var system = new List<string>();
				foreach (string path in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
					if (Path.IsPathFullyQualified(path)) system.Add(Path.Combine(path, "git.exe"));
				var bash = UI.ShellTool.Default.ResolveWindowsConsole(repo.FullName, git, system, Environment.SystemDirectory);
				Assert.Equal("bash.exe", Path.GetFileName(bash.FileName), ignoreCase: true);
				Assert.Equal("--login -i", bash.Arguments);
				bash.Arguments += " -c \"git rev-parse --is-inside-work-tree && git --version\"";
				output = Execute(bash);
				Assert.Contains("true", output);
				Assert.Contains("git version", output);
			}
			finally { dir.Delete(true); }
		}

		// Run against an actual published archive when provided. Ordinary builds stay offline.
		[Fact]
		public void PublishedArchiveCanCommitAndRunHelpers()
		{
			string archive = Environment.GetEnvironmentVariable("FORKPLUS_TEST_GIT_ARCHIVE");
			if (string.IsNullOrEmpty(archive))
				return;
			var dir = Directory.CreateTempSubdirectory();
			try
			{
				string rid = RuntimeInformation.RuntimeIdentifier;
				string parent = Path.Combine(dir.FullName, "Git 实例");
				string git = BundledGit.Install(archive, parent, rid);
				Assert.True(File.Exists(git));
				Assert.Equal(git, BundledGit.Install(archive, parent, rid));
				var repo = Directory.CreateDirectory(Path.Combine(dir.FullName, "repo"));
				string Run(string args)
				{
					var info = new ProcessStartInfo(git, args)
					{
						WorkingDirectory = repo.FullName,
						RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false
					};
					BundledGit.ConfigureBundle(git, info.Environment["PATH"], (key, value) => info.Environment[key] = value);
					info.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(dir.FullName, "empty");
					using var process = Process.Start(info);
					Assert.True(process.WaitForExit(15000));
					Assert.True(process.ExitCode == 0, args + " " + process.StandardError.ReadToEnd());
					return process.StandardOutput.ReadToEnd().Trim();
				}

				Assert.StartsWith("git version 2.56.1", Run("--version"));
				Assert.StartsWith("git-lfs/", Run("lfs version"));
				Assert.True(Directory.Exists(Run("--exec-path")));
				Run("init");
				File.WriteAllText(Path.Combine(repo.FullName, "test.txt"), "ok");
				Run("add test.txt");
				Run("-c user.name=Test -c user.email=test@example.org commit -m test");
				Assert.Empty(Run("status --porcelain"));
			}
			finally { dir.Delete(true); }
		}
	}
}
