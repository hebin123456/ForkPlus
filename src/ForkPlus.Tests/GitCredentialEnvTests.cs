using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using ForkPlus.UI.Dialogs;
using System.Threading;
using System.Threading.Tasks;
using ForkPlus.Git.Interaction;
using ForkPlus.IO.Ipc;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// 凭据收编（Layer B）回归测试：环境级注入。
	/// 见 docs/credential-popup-unification.md。
	///
	/// 契约：
	/// - 注入 GIT_ASKPASS / GIT_TERMINAL_PROMPT / GCM 交互策略 / GIT_CONFIG_COUNT（新值）
	///   + GIT_CONFIG_KEY_n/VALUE_n 两条 credential.helper 配置（n 从 startIndex 编号）；
	/// - 两条配置 = 空值重置 + 挂 ForkPlus.AskPass helper，与 Layer A 的 -c 覆盖链同语义；
	/// - 已有 GIT_CONFIG_COUNT 时顺延编号，不覆盖既有注入（父环境/调用方 additionalEnv 共存）；
	/// - ApplyToProcessStartInfo 把上述键值写入 ProcessStartInfo 环境字典。
	/// </summary>
	public class GitCredentialEnvTests
	{
		[Fact]
		public void GitMm_PreviewAndProcessPreserveRawArguments()
		{
			string[][] samples =
			{
				new[] { "init", "-u", "ssh://example.org/team.git", "-m", "sample manifest.xml", "-b", "develop", "-g", "team-a,team-b" },
				new[] { "upload", "-T", "修复 \"tab\" + --draft", "--topic", @"C:\my project\", "-R", "dev@example.net, qa@example.net" },
				new[] { "start", "feature/one", "-j", "4", "a\"b", "track\tteam", "  ", "empty:", "", @"a\path", @"\\server\one two\three" },
				new[] { "sync", "-n", "--", "two teams/中文" }
			};
			foreach (string[] args in samples)
			{
				string history = GitMmCommandPreviewHelper.Format(args);
				Assert.Equal(args, GitMmCommandPreviewHelper.ParseHistory(history));
				var command = GitCommand.ForGitMm(false, args);
				var start = default(GitRequest).Command(command).CreateGitProcessStartInfo(Path.GetTempPath());
				Assert.Empty(start.Arguments);
				Assert.Equal(GitCommand.ForGitMm(true, args).ToArray(), start.ArgumentList.ToArray());
				Assert.Equal("mm", start.ArgumentList[^(args.Length + 1)]);
				Assert.Equal(args, start.ArgumentList.TakeLast(args.Length).ToArray());
			}
			Assert.Equal(new[] { "sync", "-J", "4" }, GitMmCommandPreviewHelper.ParseHistory("git mm sync -J 4"));
			Assert.Empty(GitMmCommandPreviewHelper.ParseHistory("git mm upload -T \"unfinished"));
		}

		[Fact]
		public async Task GitMm_ProcessReceivesOneArgumentPerField()
		{
			string[] fields = { "upload", "-T", "同步 \"desktop client\" --draft", "--topic", "C:\\work tree\\project\\",
				"-R", "amy@example.org, lee@example.org", "--", "mobile apps/desktop", "-alpha", "" };
			if (OperatingSystem.IsWindows()) return;
			var dir = Directory.CreateTempSubdirectory("forkplus mm args ");
			try
			{
				string mm = Path.Combine(dir.FullName, "git-mm");
				File.WriteAllText(mm, "#!/bin/sh\nprintf '%s\\0' \"$@\"\n");
				File.SetUnixFileMode(mm, UnixFileMode.UserRead | UnixFileMode.UserExecute);
				var command = GitCommand.ForGitMm(false, fields);
				var start = default(GitRequest).Command(command).CreateGitProcessStartInfo(dir.FullName);
				start.FileName = "git";
				start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
				start.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(dir.FullName, "gitconfig");
				start.Environment["GIT_EXEC_PATH"] = dir.FullName;
				using var git = Process.Start(start);
				git.StandardInput.Close();
				await git.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
				Assert.Equal(0, git.ExitCode);
				Assert.Equal(string.Join('\0', fields) + "\0", await git.StandardOutput.ReadToEndAsync());
			}
			finally { dir.Delete(recursive: true); }
		}

		// Run actual Git and ForkPlus.AskPass with a private pipe. The git-mm stand-in
		// drops GIT_CONFIG_COUNT like a child that only forwards git's -c parameters.
		[Theory]
		[InlineData(false, false)]
		[InlineData(true, false)]
		[InlineData(true, true)]
		public async Task GitDelegatesCredentialGetToForkPlus(bool nested, bool cancel)
		{
			var temp = Directory.CreateTempSubdirectory("forkplus-mm-");
			string dir = temp.FullName;
			string id = Guid.NewGuid().ToString("N");
			using var pipe = new NamedPipeServerStream(NamedPipeHelper.CreatePipeName(NamedPipeHelper.AskPassPipeName, id),
				PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
			using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
			var ct = timeout.Token;
			string config = Path.Combine(dir, "gitconfig");
			File.WriteAllText(config, "[credential]\n\thelper = !echo system >> invoked\n\tuseHttpPath = true\n");
			var command = nested ? GitCommand.ForGitMm(false, "sync") : new GitCommand("credential", "fill");
			var start = default(GitRequest).Command(command).CreateGitProcessStartInfo(dir);
			start.FileName = "git";
			start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
			start.Environment["GIT_CONFIG_GLOBAL"] = config;
			start.Environment["FORK_PLUS_PROCESS_ID"] = id;
			start.Environment["NO_PROMPT"] = cancel ? "0" : "1";
			start.Environment.Remove("GIT_CONFIG_PARAMETERS");
			if (nested)
			{
				string mm = Path.Combine(dir, "git-mm");
				File.WriteAllText(mm, "#!/bin/sh\nunset GIT_CONFIG_COUNT\nexec git credential fill\n");
				if (!OperatingSystem.IsWindows())
					File.SetUnixFileMode(mm, UnixFileMode.UserRead | UnixFileMode.UserExecute);
				start.Environment["GIT_EXEC_PATH"] = dir;
				start.Environment["GIT_CONFIG_PARAMETERS"] = "'credential.helper=!echo inherited >> invoked'";
			}
			using var git = Process.Start(start);
			try
			{
				await git.StandardInput.WriteAsync("protocol=https\nhost=example.invalid:8443\npath=repo.git\n\n");
				git.StandardInput.Close();
				var output = git.StandardOutput.ReadToEndAsync(ct);
				var errors = git.StandardError.ReadToEndAsync(ct);
				var connect = pipe.WaitForConnectionAsync(ct);
				var exit = git.WaitForExitAsync(ct);
				if (await Task.WhenAny(connect, exit) == exit)
					Assert.Fail("Git exited before contacting the helper. " + await errors);
				await connect;
				var message = pipe.ReadString().Split('\0', 3);
				pipe.WriteString(cancel ? "" : "username=local\npassword=fixture\n\n");
				Assert.Equal(cancel ? "2" : "3", message[0]); // helper get
				Assert.Equal(dir, message[1]);
				Assert.Contains("host=example.invalid:8443", message[2]);
				Assert.Contains("path=repo.git", message[2]);
				if (cancel)
				{
					// Missing helper entry prompts for a username. Cancelling must
					// stop Git before a second prompt or a blank credential pair.
					if (OperatingSystem.IsWindows())
						pipe.WaitForPipeDrain();
					pipe.Disconnect();
					await pipe.WaitForConnectionAsync(ct);
					var prompt = pipe.ReadString().Split('\0', 3);
					pipe.WriteString("");
					Assert.Equal("0", prompt[0]);
					Assert.Contains("example.invalid:8443", prompt[2]);
				}
				await exit;
				Assert.False(File.Exists(Path.Combine(dir, "invoked")));
				if (cancel)
				{
					Assert.NotEqual(0, git.ExitCode);
					Assert.Empty(await output);
					return;
				}
				Assert.True(git.ExitCode == 0, await errors);
				Assert.Contains("username=local", await output);
				Assert.Contains("password=fixture", await output);
			}
			finally
			{
				if (!git.HasExited)
				{
					git.Kill(entireProcessTree: true);
					await git.WaitForExitAsync();
				}
				temp.Delete(recursive: true);
			}
		}

		[Theory]
		[InlineData(null)]
		[InlineData("")]
		[InlineData("garbage")]
		[InlineData("-1")]
		[InlineData("0")]
		public void ParseConfigCount_InvalidOrNonPositive_ReturnsZero(string raw)
		{
			Assert.Equal(0, GitCredentialEnv.ParseConfigCount(raw));
		}

		[Theory]
		[InlineData("1", 1)]
		[InlineData("3", 3)]
		[InlineData("42", 42)]
		public void ParseConfigCount_ValidPositive_ReturnsValue(string raw, int expected)
		{
			Assert.Equal(expected, GitCredentialEnv.ParseConfigCount(raw));
		}

		[Fact]
		public void BuildAllPairs_ZeroStart_DisablesExternalGcmDialogs()
		{
			(string, string)[] pairs = GitCredentialEnv.BuildAllPairs(0);
			Assert.Equal("never", ToDictionary(pairs)["GCM_INTERACTIVE"]);
			Assert.Equal("false", ToDictionary(pairs)["GCM_GUI_PROMPT"]);
		}

		[Fact]
		public void BuildAllPairs_ZeroStart_ContainsAskPassAndTerminalPromptAndCount()
		{
			(string, string)[] pairs = GitCredentialEnv.BuildAllPairs(0);
			var env = ToDictionary(pairs);
			// GIT_ASKPASS 封住 askpass 回落链第一环，值原样（git 直接 exec，无需 shell 转义）
			Assert.Equal(App.ForkCredentialHelperPath, env[GitCredentialEnv.GitAskPassKey]);
			// 终端询问快速失败
			Assert.Equal("0", env[GitCredentialEnv.TerminalPromptKey]);
			// 0 起点：新增两条配置，COUNT = 2
			Assert.Equal("2", env[GitCredentialEnv.ConfigCountKey]);
		}

		[Fact]
		public void BuildAllPairs_ZeroStart_ResetThenMountAskPass()
		{
			(string, string)[] pairs = GitCredentialEnv.BuildAllPairs(0);
			var env = ToDictionary(pairs);
			// 第一条：空值重置（清空系统/全局配置累积的 helper 链）
			Assert.Equal("credential.helper", env["GIT_CONFIG_KEY_0"]);
			Assert.Equal("", env["GIT_CONFIG_VALUE_0"]);
			// 第二条：挂 ForkPlus.AskPass，使用 Git 的 ! 命令形式
			Assert.Equal("credential.helper", env["GIT_CONFIG_KEY_1"]);
			string mounted = env["GIT_CONFIG_VALUE_1"];
			Assert.StartsWith("!'", mounted);
			Assert.EndsWith("'", mounted);
			Assert.Contains(Consts.ForkPlus.AskPassFilename, mounted, StringComparison.OrdinalIgnoreCase);
		}

		[Fact]
		public void BuildAllPairs_NonZeroStart_IndicesShift()
		{
			// 父环境/调用方已占用 5 条配置时，我们的条目从 KEY_5/VALUE_5 起，COUNT = 7
			(string, string)[] pairs = GitCredentialEnv.BuildAllPairs(5);
			var env = ToDictionary(pairs);
			Assert.Equal("credential.helper", env["GIT_CONFIG_KEY_5"]);
			Assert.Equal("", env["GIT_CONFIG_VALUE_5"]);
			Assert.Equal("credential.helper", env["GIT_CONFIG_KEY_6"]);
			Assert.Contains(Consts.ForkPlus.AskPassFilename, env["GIT_CONFIG_VALUE_6"], StringComparison.OrdinalIgnoreCase);
			Assert.Equal("7", env[GitCredentialEnv.ConfigCountKey]);
		}

		[Fact]
		public void FindConfigCount_EmptyFlatEnv_FallsBackToProcessEnvironment()
		{
			// 数组（增量覆盖集）里没有 COUNT：回退到当前进程环境。
			// 断言口径：结果 ≥ 0 且与直接解析进程环境值一致（环境值本身不可控，只验等价性）。
			var flatEnv = new List<string> { "SSH_ASKPASS_REQUIRE", "force" };
			Assert.Equal(
				GitCredentialEnv.ParseConfigCount(System.Environment.GetEnvironmentVariable(GitCredentialEnv.ConfigCountKey)),
				GitCredentialEnv.FindConfigCount(flatEnv));
		}

		[Fact]
		public void FindConfigCount_TailEntryWins()
		{
			// 平铺数组按序覆盖（后者胜），尾部（调用方 additionalEnv）的 COUNT 优先生效
			var flatEnv = new List<string>
			{
				"GIT_CONFIG_COUNT", "2",   // 前部（父环境语义）
				"OTHER", "x",
				"GIT_CONFIG_COUNT", "5"    // 尾部（additionalEnv 语义，应胜出）
			};
			Assert.Equal(5, GitCredentialEnv.FindConfigCount(flatEnv));
		}

		[Fact]
		public void ApplyToProcessStartInfo_AppendsWithoutOverwritingExistingConfig()
		{
			// 模拟：调用方 additionalEnv 已设 COUNT=1 + KEY_0/VALUE_0
			var psi = new ProcessStartInfo
			{
				FileName = "git",
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			};
			psi.EnvironmentVariables[GitCredentialEnv.ConfigCountKey] = "1";
			psi.EnvironmentVariables["GIT_CONFIG_KEY_0"] = "user.name";
			psi.EnvironmentVariables["GIT_CONFIG_VALUE_0"] = "caller-value";

			GitCredentialEnv.ApplyToProcessStartInfo(psi);

			// 调用方的 KEY_0 原样保留，我们的条目从 KEY_1 顺延
			Assert.Equal("user.name", psi.EnvironmentVariables["GIT_CONFIG_KEY_0"]);
			Assert.Equal("caller-value", psi.EnvironmentVariables["GIT_CONFIG_VALUE_0"]);
			Assert.Equal("credential.helper", psi.EnvironmentVariables["GIT_CONFIG_KEY_1"]);
			Assert.Equal("", psi.EnvironmentVariables["GIT_CONFIG_VALUE_1"]);
			Assert.Equal("credential.helper", psi.EnvironmentVariables["GIT_CONFIG_KEY_2"]);
			Assert.Contains(Consts.ForkPlus.AskPassFilename,
				psi.EnvironmentVariables["GIT_CONFIG_VALUE_2"], StringComparison.OrdinalIgnoreCase);
			Assert.Equal("3", psi.EnvironmentVariables[GitCredentialEnv.ConfigCountKey]);
			// 与凭据相关的其余两项也一并注入
			Assert.Equal(App.ForkCredentialHelperPath, psi.EnvironmentVariables[GitCredentialEnv.GitAskPassKey]);
			Assert.Equal("0", psi.EnvironmentVariables[GitCredentialEnv.TerminalPromptKey]);
		}

		[Fact]
		public void ApplyToProcessStartInfo_CleanEnvironment_StartsAtZero()
		{
			// 干净环境（无 COUNT）：从 KEY_0 起，COUNT = 2
			// 注意：沙盒进程环境若恰好带 GIT_CONFIG_COUNT，此用例退化为顺延场景仍成立——
			// 先移除字典里的值再断言起点（字典是 psi 私有的，移除无副作用）。
			var psi = new ProcessStartInfo { FileName = "git", UseShellExecute = false };
			psi.EnvironmentVariables.Remove(GitCredentialEnv.ConfigCountKey);

			GitCredentialEnv.ApplyToProcessStartInfo(psi);

			Assert.Equal("credential.helper", psi.EnvironmentVariables["GIT_CONFIG_KEY_0"]);
			Assert.Equal("", psi.EnvironmentVariables["GIT_CONFIG_VALUE_0"]);
			Assert.Equal("credential.helper", psi.EnvironmentVariables["GIT_CONFIG_KEY_1"]);
			Assert.Equal("2", psi.EnvironmentVariables[GitCredentialEnv.ConfigCountKey]);
		}

		private static Dictionary<string, string> ToDictionary((string, string)[] pairs)
		{
			var dict = new Dictionary<string, string>();
			foreach ((string, string) pair in pairs)
			{
				dict[pair.Item1] = pair.Item2;
			}
			return dict;
		}
	}
}
