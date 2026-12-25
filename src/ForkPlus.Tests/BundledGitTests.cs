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
