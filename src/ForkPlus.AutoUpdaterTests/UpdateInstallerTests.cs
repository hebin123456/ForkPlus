using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using ForkPlus.AutoUpdater;
using Xunit;

namespace ForkPlus.AutoUpdaterTests
{
	/// <summary>
	/// 更新安装器测试：zip 解压（单根目录/平铺两形态）、安装目录备份替换、
	/// 失败回滚（安装目录不留半新半旧态）、等待进程退出、历史残留清理。
	/// 全部在临时目录内操作，进程等待用当前测试进程 pid（恒存活）验证超时语义。
	/// </summary>
	public class UpdateInstallerTests : IDisposable
	{
		private readonly string _root;

		public UpdateInstallerTests()
		{
			_root = Path.Combine(Path.GetTempPath(), "fpau-tests-" + Guid.NewGuid().ToString("N").Substring(0, 10));
			Directory.CreateDirectory(_root);
		}

		public void Dispose()
		{
			try
			{
				Directory.Delete(_root, recursive: true);
			}
			catch (Exception)
			{
			}
		}

		private string CreateZip(string relativePath, params string[] entries)
		{
			string zipPath = Path.Combine(_root, relativePath);
			using (FileStream stream = File.Create(zipPath))
			using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create))
			{
				foreach (string entry in entries)
				{
					ZipArchiveEntry archiveEntry = archive.CreateEntry(entry);
					using (StreamWriter writer = new StreamWriter(archiveEntry.Open()))
					{
						writer.Write("content-of-" + entry);
					}
				}
			}
			return zipPath;
		}

		[Theory]
		[InlineData("")]
		[InlineData("ForkPlus-macos-arm64/")]
		public void Extract_RestoresOnlyKnownUnixExecutables(string prefix)
		{
			if (OperatingSystem.IsWindows()) return;
			string[] names = { "ForkPlus", "ForkPlus.AskPass", "ForkPlus.RI", "ForkPlus.AutoUpdater", "tokei" };
			string zip = CreateZip("app.zip", prefix + names[0], prefix + names[1], prefix + names[2],
				prefix + names[3], prefix + names[4], prefix + "settings.json");
			var installer = new UpdateInstaller(Path.Combine(_root, "app"), "unused");
			string root = installer.Extract(zip, Path.Combine(_root, "stage"));
			foreach (string name in names)
				Assert.True(File.GetUnixFileMode(Path.Combine(root, name)).HasFlag(UnixFileMode.UserExecute));
			Assert.False(File.GetUnixFileMode(Path.Combine(root, "settings.json")).HasFlag(UnixFileMode.UserExecute));
		}

		[Fact]
		public void Extract_SingleRootZip_ReturnsRootDirectory()
		{
			string zipPath = CreateZip("single.zip", "ForkPlus-4.1.0-windows-x64/ForkPlus.exe", "ForkPlus-4.1.0-windows-x64/ForkPlus.dll");
			UpdateInstaller installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			string extracted = installer.Extract(zipPath, Path.Combine(_root, "staging"));
			Assert.Equal(Path.Combine(_root, "staging", "ForkPlus-4.1.0-windows-x64"), extracted);
			Assert.True(File.Exists(Path.Combine(extracted, "ForkPlus.exe")));
			Assert.True(File.Exists(Path.Combine(extracted, "ForkPlus.dll")));
		}

		[Fact]
		public void Extract_FlatZip_ReturnsExtractDirectory()
		{
			string zipPath = CreateZip("flat.zip", "ForkPlus.exe", "README.md");
			UpdateInstaller installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			string extracted = installer.Extract(zipPath, Path.Combine(_root, "staging"));
			Assert.Equal(Path.Combine(_root, "staging"), extracted);
			Assert.True(File.Exists(Path.Combine(extracted, "ForkPlus.exe")));
			Assert.True(File.Exists(Path.Combine(extracted, "README.md")));
		}

		[Fact]
		public void Extract_ReplacesExistingStagingDirectory()
		{
			string staging = Path.Combine(_root, "staging");
			Directory.CreateDirectory(staging);
			File.WriteAllText(Path.Combine(staging, "stale-file.txt"), "old");
			string zipPath = CreateZip("flat.zip", "new.txt");
			UpdateInstaller installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			string extracted = installer.Extract(zipPath, staging);
			Assert.False(File.Exists(Path.Combine(staging, "stale-file.txt")), "旧解压目录应被清空重建");
			Assert.True(File.Exists(Path.Combine(extracted, "new.txt")));
		}

		[Fact]
		public void Replace_MovesOldToBackupAndNewToInstall()
		{
			string installDir = Path.Combine(_root, "install");
			string newDir = Path.Combine(_root, "new");
			string backupDir = Path.Combine(_root, "backup");
			Directory.CreateDirectory(installDir);
			Directory.CreateDirectory(newDir);
			File.WriteAllText(Path.Combine(installDir, "old-app.txt"), "old");
			File.WriteAllText(Path.Combine(newDir, "new-app.txt"), "new");
			Directory.CreateDirectory(Path.Combine(newDir, "sub"));
			File.WriteAllText(Path.Combine(newDir, "sub", "nested.txt"), "nested");

			UpdateInstaller installer = new UpdateInstaller(installDir, "unused");
			installer.Replace(newDir, backupDir);

			Assert.True(File.Exists(Path.Combine(installDir, "new-app.txt")), "新文件应就位");
			Assert.True(File.Exists(Path.Combine(installDir, "sub", "nested.txt")), "新子目录应就位");
			Assert.False(File.Exists(Path.Combine(installDir, "old-app.txt")), "旧文件不应残留");
			Assert.True(File.Exists(Path.Combine(backupDir, "old-app.txt")), "旧文件应在备份里");
		}

		[Fact]
		public void Replace_NewFilesDirMissing_ThrowsAndRollsBackInstall()
		{
			string installDir = Path.Combine(_root, "install");
			string backupDir = Path.Combine(_root, "backup");
			string missingNewDir = Path.Combine(_root, "does-not-exist");
			Directory.CreateDirectory(installDir);
			File.WriteAllText(Path.Combine(installDir, "app.txt"), "original");

			UpdateInstaller installer = new UpdateInstaller(installDir, "unused");
			Assert.ThrowsAny<Exception>(delegate
			{
				installer.Replace(missingNewDir, backupDir);
			});

			// 回滚后安装目录必须完整恢复（不留半新半旧态）
			Assert.True(File.Exists(Path.Combine(installDir, "app.txt")));
			Assert.Equal("original", File.ReadAllText(Path.Combine(installDir, "app.txt")));
		}

		[Fact]
		public void Replace_EmptyInstallDir_IsHandled()
		{
			string installDir = Path.Combine(_root, "install-empty");
			string newDir = Path.Combine(_root, "new");
			string backupDir = Path.Combine(_root, "backup");
			Directory.CreateDirectory(installDir);
			Directory.CreateDirectory(newDir);
			File.WriteAllText(Path.Combine(newDir, "app.txt"), "new");
			UpdateInstaller installer = new UpdateInstaller(installDir, "unused");
			installer.Replace(newDir, backupDir);
			Assert.True(File.Exists(Path.Combine(installDir, "app.txt")));
		}

		[Fact]
		public void WaitForMainProcessExit_NonExistentPid_ReturnsTrue()
		{
			UpdateInstaller installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			Assert.True(installer.WaitForMainProcessExit(99999999, 1000));
		}

		[Fact]
		public void WaitForMainProcessExit_InvalidPid_ReturnsTrue()
		{
			UpdateInstaller installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			Assert.True(installer.WaitForMainProcessExit(0, 1000));
			Assert.True(installer.WaitForMainProcessExit(-5, 1000));
		}

		[Fact]
		public void WaitForMainProcessExit_AliveProcess_TimesOut()
		{
			UpdateInstaller installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			// 当前测试进程恒存活 → 短超时必返回 false
			Assert.False(installer.WaitForMainProcessExit(Environment.ProcessId, 600));
		}

		[Theory]
		[InlineData("current", "scoop-")]
		[InlineData("6.4.4", "scoop-")]
		[InlineData("current", "")]
		[InlineData("6.4.4", "")]
		public void ScoopInstallCannotBeReplaced(string version, string prefix)
		{
			string dir = Directory.CreateDirectory(Path.Combine(_root, "apps", "ForkPlus", version)).FullName;
			File.WriteAllText(Path.Combine(dir, prefix + "manifest.json"), "{}");
			Assert.False(ScoopInstallation.IsManaged(dir));
			File.WriteAllText(Path.Combine(dir, prefix + "install.json"), "{}");
			Assert.True(ScoopInstallation.IsManaged(dir + Path.DirectorySeparatorChar));
			string stage = Directory.CreateDirectory(Path.Combine(_root, "stage")).FullName;
			string backup = Path.Combine(_root, "backup");
			Assert.Throws<InvalidOperationException>(() => new UpdateInstaller(dir, "unused").Replace(stage, backup));
			Assert.False(Directory.Exists(backup));
			Assert.Equal(2, Directory.GetFiles(dir).Length);
		}

		[Fact]
		public void ValidatePackageRequiresNonEmptyHostAndRuntimeMetadata()
		{
			string host = Path.Combine(_root, OperatingSystem.IsWindows() ? "ForkPlus.exe" : "ForkPlus");
			foreach (string file in new[] { "ForkPlus.dll", "ForkPlus.runtimeconfig.json", "ForkPlus.deps.json" })
				File.WriteAllText(Path.Combine(_root, file), "data");
			Assert.Throws<InvalidDataException>(() => UpdateInstaller.ValidatePackage(_root));
			File.WriteAllText(host, "");
			Assert.Throws<InvalidDataException>(() => UpdateInstaller.ValidatePackage(_root));
			File.WriteAllText(host, "app");
			UpdateInstaller.ValidatePackage(_root);
			File.Delete(Path.Combine(_root, "ForkPlus.dll"));
			Assert.Throws<InvalidDataException>(() => UpdateInstaller.ValidatePackage(_root));
		}

		[Fact]
		public void CleanupAndRetryPreserveUnrestoredBackup()
		{
			string session = Path.Combine(_root, "u-failed");
			string backup = Directory.CreateDirectory(Path.Combine(session, "backup")).FullName;
			string old = Path.Combine(backup, "old");
			File.WriteAllText(old, "recover me");
			Directory.SetLastWriteTimeUtc(session, DateTime.UtcNow.AddDays(-3));
			UpdateInstaller.CleanupStaleWorkDirs(_root, TimeSpan.FromDays(1));
			Assert.Equal("recover me", File.ReadAllText(old));
			var installer = new UpdateInstaller(Path.Combine(_root, "install"), "unused");
			Assert.Throws<IOException>(() => installer.Replace(Path.Combine(session, "stage"), backup));
			Assert.Equal("recover me", File.ReadAllText(old));
		}

		[Fact]
		public void CleanupStaleWorkDirs_RemovesOnlyOldDirectories()
		{
			string workRoot = Path.Combine(_root, "workroot");
			string oldDir = Path.Combine(workRoot, "u-old");
			string freshDir = Path.Combine(workRoot, "u-fresh");
			Directory.CreateDirectory(oldDir);
			Directory.CreateDirectory(freshDir);
			// 先写文件再回拨目录时间戳：向目录写入条目会把目录 LastWriteTime 拉回当前
			File.WriteAllText(Path.Combine(oldDir, "leftover.zip"), "x");
			Directory.SetLastWriteTimeUtc(oldDir, DateTime.UtcNow.AddDays(-3));
			Directory.SetLastWriteTimeUtc(freshDir, DateTime.UtcNow.AddMinutes(-1));

			UpdateInstaller.CleanupStaleWorkDirs(workRoot, TimeSpan.FromDays(1));

			Assert.False(Directory.Exists(oldDir), "超过阈值的残留应被清理");
			Assert.True(Directory.Exists(freshDir), "新目录不应被清理");
		}

		[Fact]
		public void CleanupStaleWorkDirs_MissingRoot_DoesNotThrow()
		{
			UpdateInstaller.CleanupStaleWorkDirs(Path.Combine(_root, "no-such-root"), TimeSpan.FromDays(1));
		}

		// ===== "重置此版本"设置删除（v4.1.1） =====

		[Fact]
		public void DeleteSettingsFile_ExistingFile_DeletesIt()
		{
			string settings = Path.Combine(_root, "settings.json");
			File.WriteAllText(settings, "{\"UiLanguage\":\"zh-Hans\"}");
			UpdateInstaller.DeleteSettingsFile(settings);
			Assert.False(File.Exists(settings), "设置文件应被删除");
		}

		[Fact]
		public void DeleteSettingsFile_MissingFile_IsIdempotent()
		{
			UpdateInstaller.DeleteSettingsFile(Path.Combine(_root, "no-such-settings.json"));
		}

		[Fact]
		public void DeleteSettingsFile_OnlyDeletesExactFile_NotSiblings()
		{
			string settings = Path.Combine(_root, "settings.json");
			string sibling = Path.Combine(_root, "other.json");
			File.WriteAllText(settings, "{}");
			File.WriteAllText(sibling, "{}");
			UpdateInstaller.DeleteSettingsFile(settings);
			Assert.False(File.Exists(settings));
			Assert.True(File.Exists(sibling), "同目录其他文件不应被波及");
		}

		/// <summary>约定位置推导：与主程序 App.ForkDirectoryPath 同构
		///（LocalApplicationData/ForkPlus/settings.json）。纯路径拼接断言，不做任何真实
		/// profile 下的文件操作（删除真实用户设置文件是破坏性的）。</summary>
		[Fact]
		public void GetDefaultSettingsFilePath_FollowsMainAppConvention()
		{
			string path = UpdateInstaller.GetDefaultSettingsFilePath();
			string expected = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
				"ForkPlus", "settings.json");
			Assert.Equal(expected, path);
			Assert.EndsWith(Path.Combine("ForkPlus", "settings.json"), path);
		}
	}
}
