using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus.UI.UserControls;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class RevisionSummaryAlignmentProbeTests
	{
		[Theory]
		[InlineData(420)]
		[InlineData(780)]
		[InlineData(900)]
		[InlineData(1280)]
		public void SummaryAlignsMessagePeopleAndMetadataAtEveryWidth(int width)
		{
			HeadlessAppBootstrap.Run(() =>
			{
				var control = new RevisionSummaryUserControl();
				using var avatar = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(34, 34));
				control.AuthorAvatarImage.Source = avatar;
				control.CommitterAvatarImage.Source = avatar;
				var window = new Window { Width = width, Height = 740, Content = control };
				control.AuthorTextBlock.Text = "Author Name";
				control.AuthorEmailTextBlock.Text = "author@example.com";
				control.AuthorDateTextBlock.Text = "2026-09-04 12:00:00 +0800";
				control.CommitterTextBlock.Text = "Committer Name";
				control.CommitterDateTextBlock.Text = "2026-09-04 14:00:00 +0800";
				control.ShaTextBlock.Text = "0123456789abcdef0123456789abcdef01234567";
				control.SubjectTextBlock.Text = "Keep the viewport visible when switching between repositories";
				control.DescriptionTextBlock.Text = "Commit description body";
				var firstParent = new Button { Content = "abc1234", Margin = new Thickness(0, 0, 3, 0), Padding = new Thickness(0) };
				control.ParentsContainer.Children.Add(firstParent);
				control.ParentsContainer.Children.Add(new Button { Content = "def5678", Margin = new Thickness(0, 0, 3, 0), Padding = new Thickness(0) });

				Rect BoundsOf(Control element)
				{
					var p = element.TranslatePoint(default, control);
					Assert.True(p.HasValue);
					return new Rect(p.Value, element.Bounds.Size);
				}

				try
				{
					window.Show();
					foreach (var separateCommitter in new[] { false, true, false })
					{
						foreach (var hasReferences in new[] { false, true })
						{
							control.CommitterDetailsContainer.IsVisible = separateCommitter;
							control.ReferencesTextBlock.IsVisible = hasReferences;
							control.ReferencePanel.IsVisible = hasReferences;
							control.UpdateSummaryLayout();
							Dispatcher.UIThread.RunJobs();
							window.UpdateLayout();
							var metadata = BoundsOf(control.CommitMetadata);
							var message = BoundsOf(control.MessageAndAuthor);
							var subject = BoundsOf(control.SubjectTextBlock);
							var sha = BoundsOf(control.ShaTextBlock);
							var author = BoundsOf(control.AuthorDetailsContainer);
							Assert.Equal(subject.X, BoundsOf(control.DescriptionTextBlock).X, 1);
							Assert.Equal(subject.X, BoundsOf(control.AuthorAvatarImage).X, 1);
							Assert.Equal(BoundsOf(control.AuthorTextBlock).X, BoundsOf(control.AuthorDateTextBlock).X, 1);
							Assert.Equal(sha.X, BoundsOf(control.ParentsContainer).X, 1);
							Assert.Equal(sha.X, BoundsOf(firstParent).X, 1);
							if (hasReferences) Assert.Equal(sha.X, BoundsOf(control.ReferencePanel).X, 1);
							Assert.True(width >= 900 ? message.Right <= metadata.X : message.Bottom <= metadata.Y);
							Assert.True(sha.Width > 80 && sha.Right <= BoundsOf(control.CopySha).X);
							Assert.InRange(metadata.Right, 0, width);
							if (separateCommitter)
							{
								var committer = BoundsOf(control.CommitterDetailsContainer);
								Assert.True(author.Bottom <= committer.Y || author.Right <= committer.X);
								Assert.Equal(BoundsOf(control.CommitterTextBlock).X, BoundsOf(control.CommitterDateTextBlock).X, 1);
							}
							else Assert.Equal(4, Grid.GetColumnSpan(control.AuthorDetailsContainer));
						}
					}
				}
				finally { window.Close(); }
			});
		}
	}
}
