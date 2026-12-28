using System;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Media;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Controls;

namespace ForkPlus.UI.Dialogs
{
	public class HistoryEntryViewModel : MultiselectionTreeViewItem
	{
		public ChangedFile ChangedFile { get; }

		public RevisionWithFiles Revision { get; }

		public UserIdentity Author => Revision.Author;

		public string AuthorName => Author.Name;

		public DateTime AuthorDate => Revision.AuthorDate;

		public Sha Sha => Revision.Sha;

		public string AbbreviatedSha => Revision.Sha.ToAbbreviatedString();

		public string RevisionSubject => Revision.Message;

		public string Path => ChangedFile.Path;

		public string OldPath => ChangedFile.OldPath;

		public StatusType Status => ChangedFile.Status;

		public global::Avalonia.Media.IImage StatusImage { get; }

		public string OpenInSeparateWindowButtonToolTip => PreferencesLocalization.FormatCurrent("Open '{0}' in separate window", Revision.Sha.ToAbbreviatedString());

		public bool ShowBorder { get; set; }

		public HistoryEntryViewModel(RevisionWithFiles revision, ChangedFile changedFile)
		{
			Revision = revision;
			ChangedFile = changedFile;
			StatusImage = changedFile.Status.GetImageSource();
			ShowBorder = true;
		}
	}
}
