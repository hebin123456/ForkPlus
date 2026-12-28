using System;
using System.IO;
using System.Collections.Generic;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.Jobs;
using ForkPlus.Undo;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class UndoSnapshotRegressionTests : IDisposable
	{
		private readonly string _root;
		private readonly GitModule _module;
		private string FileAt(string name) => Path.Combine(_root, name);
		private string Git(string args) => TestRepoFactory.GitOutput(_root, args).TrimEnd();

		public UndoSnapshotRegressionTests()
		{
			HeadlessAppBootstrap.EnsureStarted();
			_root = TestRepoFactory.CreateBasic();
			_module = new GitModule(_root, FileAt(".git"), null, null);
			Git("restore a.txt");
		}

		public void Dispose() => TestRepoFactory.Cleanup(_root);

		[Fact]
		public void ReflogRecoveryNeverChecksOutOrOverwritesExistingBranches()
		{
			var current = Capture();
			var target = Git("rev-parse HEAD~2");
			File.WriteAllText(FileAt("draft.txt"), "unsaved");
			File.AppendAllText(FileAt("a.txt"), "staged");
			Git("add a.txt");
			File.AppendAllText(FileAt("a.txt"), "unstaged");
			var status = Git("status --porcelain");
			var index = Git("write-tree");
			bool Create(string name, string sha) =>
				RestoreSnapshotGitCommand.CreateRecoveryBranch(_module, sha, name, new JobMonitor()).Succeeded;
			Assert.True(Create("recovery/saved", target));
			Assert.False(Create("recovery/saved", current.HeadSha));
			foreach (string name in new[] { "-f", "bad name", "a..b", "@{-1}", "HEAD", "", "bad\\name" })
				Assert.False(Create(name, target));
			Assert.Equal(target, Git("rev-parse refs/heads/recovery/saved"));
			Assert.Equal(current.HeadSha, Git("rev-parse HEAD"));
			Assert.Equal(current.CurrentBranchName, Git("branch --show-current"));
			Assert.Equal(status, Git("status --porcelain"));
			Assert.Equal(index, Git("write-tree"));
			Assert.Equal("unsaved", File.ReadAllText(FileAt("draft.txt")));
			Assert.EndsWith("stagedunstaged", File.ReadAllText(FileAt("a.txt")));
		}

		[Fact]
		public void PreviewComparesBothSidesAndDoesNotIncludeDirtyFiles()
		{
			Git("checkout -b saved HEAD~1");
			File.WriteAllText(FileAt("new file.txt"), "file");
			Git("add .");
			Git("commit -m alternate");
			string target = Git("rev-parse HEAD");
			Git("checkout main");
			File.WriteAllText(FileAt("local.txt"), "draft");
			var diff = ReflogComparison.Read(_module, Git("rev-parse HEAD"), target, new JobMonitor());
			Assert.Equal(1, diff.Removed);
			Assert.Equal(1, diff.Added);
			Assert.Contains(diff.Commits, line => line.StartsWith("+") && line.EndsWith("alternate"));
			Assert.Contains(diff.Commits, line => line.StartsWith("−") && line.EndsWith("add b.txt"));
			Assert.Equal(new[] { "D   b.txt", "A   new file.txt" }, diff.Files);
			Assert.Equal("draft", File.ReadAllText(FileAt("local.txt")));
		}

		[Fact]
		public void EventTimeUsesHeadMovementInsteadOfCommitDate()
		{
			var position = Capture();
			Git("update-ref -m move HEAD HEAD~1");
			// Date the last move independently of both commits in this disposable files-backend fixture.
			string path = FileAt(".git/logs/HEAD");
			var lines = File.ReadAllLines(path);
			lines[^1] = System.Text.RegularExpressions.Regex.Replace(lines[^1], @"(?<=> )\d+(?= [+-]\d{4}\t)", "1600000000");
			File.WriteAllLines(path, lines);
			var log = new ReflogHistoryProvider().ReadHeadReflog(_module);
			Assert.Equal("move", log[0].ReflogSubject);
			Assert.NotEqual(position.HeadSha, log[0].Sha);
			Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1600000000).UtcDateTime, log[0].TimestampUtc);
		}

		[Fact]
		public void JumpRejectsUntrackedFilesInProgressOperationsAndShiftedSelectors()
		{
			var before = Capture();
			var target = new ReflogHistoryProvider().ReadHeadReflog(_module)[1];
			bool Jump() => RestoreSnapshotGitCommand.Jump(_module, before, target, new JobMonitor()).Succeeded;
			Git("config status.showUntrackedFiles no");
			File.WriteAllText(FileAt("unsaved"), "local");
			Assert.False(Jump());
			Assert.Equal("local", File.ReadAllText(FileAt("unsaved")));
			File.Delete(FileAt("unsaved"));
			File.WriteAllText(FileAt(".git/MERGE_HEAD"), target.Sha);
			Assert.False(Jump());
			File.Delete(FileAt(".git/MERGE_HEAD"));
			Git("reset --keep HEAD");
			Assert.False(Jump());
			Assert.Equal(before.HeadSha, Git("rev-parse HEAD"));
		}

		[Fact]
		public void UndoDoesNotRewindExternalCommitEvenWithFreshConfirmation()
		{
			var stack = new UndoRedoStack();
			var before = Capture();
			Git("commit --allow-empty -m internal");
			stack.RecordBeforeOperation(before, Capture());
			Git("commit --allow-empty -m external");
			var external = Capture();
			var restore = new RestoreSnapshotGitCommand();
			Assert.False(restore.RestoreHistory(_module, stack, before, external, false, new JobMonitor()).Succeeded);
			Assert.Equal(external.HeadSha, Git("rev-parse HEAD"));
			Assert.Same(before, Assert.Single(stack.UndoHistory));
			stack.RecordBeforeOperation(external, Capture());
			Assert.Same(external, Assert.Single(stack.UndoHistory));
		}

		[Fact]
		public void SwitchingBranchesAtTheSameShaInvalidatesUndoAndJump()
		{
			var stack = new UndoRedoStack();
			var before = Capture();
			Git("commit --allow-empty -m internal");
			var after = Capture();
			stack.RecordBeforeOperation(before, after);
			Git("checkout -b another");
			var now = Capture();
			Assert.Equal(after.HeadSha, now.HeadSha);
			Assert.False(stack.Matches(now));
			var target = new ReflogHistoryProvider().ReadHeadReflog(_module)[2];
			Assert.False(RestoreSnapshotGitCommand.Jump(_module, after, target, new JobMonitor()).Succeeded);
			Assert.False(new RestoreSnapshotGitCommand().RestoreHistory(_module, stack, before, now, false, new JobMonitor()).Succeeded);
			Assert.Equal("another", Git("branch --show-current"));
			Assert.Equal(after.HeadSha, Git("rev-parse HEAD"));
		}

		[Fact]
		public void MultiStepRestorePreservesTransitionNamesAndActualStates()
		{
			var stack = new UndoRedoStack();
			foreach (string name in new[] { "A", "B", "C" })
			{
				var before = Capture().WithOperationName(name);
				Git("commit --allow-empty -m " + name);
				stack.RecordBeforeOperation(before, Capture());
			}
			var restore = new RestoreSnapshotGitCommand();
			Assert.True(restore.RestoreHistory(_module, stack, stack.AvailableUndos[2], Capture(), false, new JobMonitor()).Succeeded);
			foreach (string name in new[] { "A", "B", "C" })
			{
				var next = stack.RedoHistory[0];
				Assert.Equal(name, next.OperationName);
				Assert.True(restore.RestoreHistory(_module, stack, next, Capture(), false, new JobMonitor()).Succeeded);
				Assert.Equal(name, Git("log -1 --format=%s"));
			}
		}

		private UndoEntry Capture()
		{
			var result = new SnapshotGitCommand().Execute(_module, "operation");
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			return result.Result;
		}

		private GitCommandResult Restore(UndoEntry entry) =>
			new RestoreSnapshotGitCommand().Execute(_module, entry, new JobMonitor());

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void SnapshotRoundTrip_PreservesNewFilesWithoutChangingUserIndexOrStashes(bool mixed)
		{
			File.AppendAllText(FileAt(".git/info/exclude"), "\nignored.txt\n");
			File.WriteAllText(FileAt("ignored.txt"), "untouched");
			var file = FileAt("[中文] new.txt");
			byte[] bytes = [0, 1, 255, 0, 13, 10];
			File.WriteAllBytes(file, bytes);
			if (mixed)
			{
				File.AppendAllText(FileAt("a.txt"), "staged\n");
				Git("add a.txt");
				File.AppendAllText(FileAt("a.txt"), "unstaged\n");
			}
			string before = Git("status --porcelain=v1 -z");
			string index = Git("write-tree");
			var entry = Capture();
			Assert.NotNull(entry.PreOperationStashSha);
			Assert.Equal(before, Git("status --porcelain=v1 -z"));
			Assert.Equal(index, Git("write-tree"));
			Assert.Empty(Git("stash list"));
			Assert.DoesNotContain("ignored.txt", Git("ls-tree -r --name-only " + entry.PreOperationStashSha + "^3"));
			File.Delete(file);
			if (mixed) Git("restore --source=HEAD --staged --worktree a.txt");
			var result = Restore(entry);
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.Equal(bytes, File.ReadAllBytes(file));
			Assert.Equal(before, Git("status --porcelain=v1 -z"));
			Assert.Equal(index, Git("write-tree"));
			Assert.Equal("untouched", File.ReadAllText(FileAt("ignored.txt")));
			Assert.Empty(Git("stash list"));
		}

		[Fact]
		public void RestoreDetached_DoesNotRewriteTheCurrentBranch()
		{
			string main = Git("rev-parse main");
			Git("checkout --detach -q HEAD~1");
			var detached = Capture();
			Git("checkout -q main");
			var result = Restore(detached);
			Assert.True(result.Succeeded, result.Error?.FriendlyDescription);
			Assert.Equal(main, Git("rev-parse main"));
			Assert.Empty(Git("branch --show-current"));
			Assert.Equal(detached.HeadSha, Git("rev-parse HEAD"));
		}

		[Fact]
		public void RestoreMissingBranch_DoesNotCheckOutAFileOrMoveAnotherBranch()
		{
			string main = Git("rev-parse main");
			Git("checkout -q -b a.txt HEAD~1");
			var entry = Capture();
			Git("checkout -q main");
			Git("branch -D a.txt");
			Assert.False(Restore(entry).Succeeded);
			Assert.Equal(main, Git("rev-parse main"));
			Assert.Equal("main", Git("branch --show-current"));
		}

		[Fact]
		public void ChangedTargetBranch_RejectsBeforeCheckoutOrAutoStash()
		{
			var entry = Capture();
			var stack = new UndoRedoStack();
			stack.RecordBeforeOperation(entry);
			Git("commit -qm newer --allow-empty");
			var tip = Git("rev-parse HEAD");
			Git("checkout -qb other");
			var current = Capture();
			File.WriteAllText(FileAt("draft.txt"), "keep");
			var result = new RestoreSnapshotGitCommand().RestoreHistory(_module, stack, entry, current, true, new JobMonitor());
			Assert.False(result.Succeeded);
			Assert.Equal("other", Git("branch --show-current"));
			Assert.Equal(tip, Git("rev-parse main"));
			Assert.Equal("keep", File.ReadAllText(FileAt("draft.txt")));
			Assert.Empty(Git("stash list"));
			Assert.Same(entry, Assert.Single(stack.UndoHistory));
		}

		[Fact]
		public void ApplyConflict_IsReportedAndLeavesNewerContentsIntact()
		{
			File.WriteAllText(FileAt("a.txt"), "earlier");
			var entry = Capture();
			File.WriteAllText(FileAt("a.txt"), "newer");
			Assert.False(Restore(entry).Succeeded);
			Assert.Equal("newer", File.ReadAllText(FileAt("a.txt")));
		}

		[Fact]
		public void FailedOrCancelledHistoryRestore_DoesNotConsumeEntries()
		{
			var stack = new UndoRedoStack();
			var before = Capture();
			stack.RecordBeforeOperation(before);
			Git("commit --allow-empty -qm later");
			var after = Capture();
			var restore = new RestoreSnapshotGitCommand();
			var cancelled = new JobMonitor();
			cancelled.Cancel();
			Assert.False(restore.RestoreHistory(_module, stack, before, after, false, cancelled).Succeeded);
			Assert.Same(before, Assert.Single(stack.UndoHistory));
			Git("config status.showUntrackedFiles no");
			File.WriteAllText(FileAt("new.txt"), "do not lose");
			Assert.False(restore.RestoreHistory(_module, stack, before, after, false, new JobMonitor()).Succeeded);
			Assert.Same(before, Assert.Single(stack.UndoHistory));
			Assert.Empty(stack.RedoHistory);
			Assert.Equal(after.HeadSha, Git("rev-parse HEAD"));
			Assert.Equal("do not lose", File.ReadAllText(FileAt("new.txt")));
			Assert.Empty(Git("stash list"));
		}

		[Fact]
		public void DiscardUndoRedo_RestoresActualUntrackedContentAndKeepsEarlierStashes()
		{
			var stack = new UndoRedoStack();
			var restore = new RestoreSnapshotGitCommand();
			File.AppendAllText(FileAt("a.txt"), "earlier");
			Git("stash push -qm earlier");
			string earlier = Git("rev-parse refs/stash");
			File.WriteAllText(FileAt("draft.txt"), "draft");
			var before = Capture();
			var file = new ChangedFile("draft.txt", StatusType.Untracked, StatusType.Untracked);
			Assert.True(new DiscardFileChangesGitCommand().Execute(_module, [file], new JobMonitor()).Succeeded);
			Assert.False(File.Exists(FileAt("draft.txt")));
			stack.RecordBeforeOperation(before);
			Assert.True(restore.RestoreHistory(_module, stack, before, Capture(), false, new JobMonitor()).Succeeded);
			Assert.Equal("draft", File.ReadAllText(FileAt("draft.txt")));
			Assert.Equal(earlier, Git("rev-parse refs/stash"));
			var redo = Assert.Single(stack.RedoHistory);
			Assert.True(restore.RestoreHistory(_module, stack, redo, Capture(), true, new JobMonitor()).Succeeded);
			Assert.False(File.Exists(FileAt("draft.txt")));
			Assert.Equal(earlier, Git("rev-parse stash@{1}"));
			var undo = Assert.Single(stack.UndoHistory);
			Assert.True(restore.RestoreHistory(_module, stack, undo, Capture(), false, new JobMonitor()).Succeeded);
			Assert.Equal("draft", File.ReadAllText(FileAt("draft.txt")));
		}

		[Fact]
		public void HistoryWithMissingSnapshot_RejectsBeforeTouchingDirtyFiles()
		{
			var current = Capture();
			var expired = new UndoEntry(current.HeadSha, current.CurrentBranchName, "expired", DateTime.UtcNow, new string('9', 40));
			var stack = new UndoRedoStack();
			stack.RecordBeforeOperation(expired);
			File.AppendAllText(FileAt("a.txt"), "keep");
			var result = new RestoreSnapshotGitCommand().RestoreHistory(_module, stack, expired, current, true, new JobMonitor());
			Assert.False(result.Succeeded);
			Assert.EndsWith("keep", File.ReadAllText(FileAt("a.txt")));
			Assert.Empty(Git("stash list"));
			Assert.Same(expired, Assert.Single(stack.UndoHistory));
		}

		[Fact]
		public void BranchDeletion_RejectsChangedTipsBeforeDeletingAnyBranchEvenWithoutUndo()
		{
			Git("branch stale HEAD~1");
			Git("branch keep HEAD~1");
			var expected = new Dictionary<string, string> {
				["refs/heads/stale"] = Git("rev-parse stale"), ["refs/heads/keep"] = Git("rev-parse keep")
			};
			Git("branch -f stale HEAD");
			Assert.False(new RemoveLocalBranchGitCommand().Execute(_module, ["stale", "keep"], new JobMonitor(), expected: expected).Succeeded);
			Assert.Equal(Git("rev-parse HEAD"), Git("rev-parse stale"));
			Assert.Equal(expected["refs/heads/keep"], Git("rev-parse keep"));
		}

		[Fact]
		public void WorktreeDeletion_RemovesCleanTreeWithSpacesAndReleasesBranch()
		{
			string path = FileAt("clean tree");
			Git("worktree add -qb linked \"clean tree\" HEAD");
			var expected = new Dictionary<string, string> { ["refs/heads/linked"] = Git("rev-parse linked") };
			Assert.True(new RemoveWorktreeGitCommand().Execute(_module, path, new JobMonitor()).Succeeded);
			Assert.False(Directory.Exists(path));
			Assert.True(new RemoveLocalBranchGitCommand().Execute(_module, ["linked"], new JobMonitor(), expected: expected).Succeeded);
		}

		[Theory]
		[InlineData("modified")]
		[InlineData("staged")]
		[InlineData("untracked")]
		[InlineData("locked")]
		public void WorktreeDeletion_ProtectsLocalFilesAndChecksBranchOccupancy(string state)
		{
			string path = FileAt("linked tree");
			Git("worktree add -qb linked \"linked tree\" HEAD");
			string file = Path.Combine(path, state == "untracked" ? "new.txt" : "a.txt");
			if (state == "locked") Git("worktree lock \"linked tree\"");
			else File.WriteAllText(file, "pending change");
			if (state == "staged") TestRepoFactory.GitOutput(path, "add a.txt");
			string expectedContent = File.ReadAllText(file);
			var expected = new Dictionary<string, string> { ["refs/heads/linked"] = Git("rev-parse linked") };
			Assert.True(RemoveLocalBranchGitCommand.ValidateWorktree(_module, expected, path).Succeeded);
			Assert.False(RemoveLocalBranchGitCommand.ValidateWorktree(_module, expected, _root).Succeeded);
			Assert.False(new RemoveWorktreeGitCommand().Execute(_module, path, new JobMonitor()).Succeeded);
			Assert.Equal(expectedContent, File.ReadAllText(file));
			Git("branch other");
			expected["refs/heads/other"] = Git("rev-parse other");
			Assert.False(new RemoveLocalBranchGitCommand().Execute(_module, ["other", "linked"], new JobMonitor(), expected: expected).Succeeded);
			Assert.Equal(expected["refs/heads/other"], Git("rev-parse other"));
		}

		[Fact]
		public void BranchRecovery_IsAtomicAndNeverOverwritesRecreatedNames()
		{
			string original = Git("rev-parse HEAD~1");
			Git("branch saved/one HEAD~1");
			Git("branch saved/two HEAD~1");
			File.AppendAllText(FileAt("a.txt"), "unsaved");
			IReadOnlyDictionary<string, string> tips = null;
			var command = new RemoveLocalBranchGitCommand();
			Assert.True(command.Execute(_module, ["saved/one", "saved/two"], new JobMonitor(), data => tips = data).Succeeded);
			Assert.Equal(2, tips.Count);
			Git("branch saved/two HEAD");
			Assert.False(RemoveLocalBranchGitCommand.Restore(_module, tips, new JobMonitor()).Succeeded);
			Assert.Empty(Git("branch --list saved/one"));
			Assert.Equal(Git("rev-parse HEAD"), Git("rev-parse saved/two"));
			Git("branch -D saved/two");
			Assert.True(RemoveLocalBranchGitCommand.Restore(_module, tips, new JobMonitor()).Succeeded);
			Assert.Equal(original, Git("rev-parse saved/one"));
			Assert.Equal(original, Git("rev-parse saved/two"));
			Assert.EndsWith("unsaved", File.ReadAllText(FileAt("a.txt")));
			Assert.Empty(Git("stash list"));
		}

		[Fact]
		public void PartialBranchDeletion_OnlyRecordsRemovedNames()
		{
			Git("branch saved HEAD~1");
			IReadOnlyDictionary<string, string> tips = null;
			var result = new RemoveLocalBranchGitCommand().Execute(_module, ["saved", "main"], new JobMonitor(), data => tips = data);
			Assert.False(result.Succeeded);
			Assert.Equal("refs/heads/saved", Assert.Single(tips).Key);
			Assert.Equal("main", Git("branch --show-current"));
		}

		[Fact]
		public void CancelledRestore_DoesNotMoveHead()
		{
			var target = Capture();
			Git("commit --allow-empty -qm next");
			var before = Git("rev-parse HEAD");
			var monitor = new JobMonitor();
			monitor.Cancel();
			Assert.False(new RestoreSnapshotGitCommand().Execute(_module, target, monitor).Succeeded);
			Assert.Equal(before, Git("rev-parse HEAD"));
		}
	}
}
