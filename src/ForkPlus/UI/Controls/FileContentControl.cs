using System;
using Avalonia;
using Avalonia.Controls;
using ForkPlus.Git;
using ForkPlus.Git.Commands;
using ForkPlus.UI.Controls.Editor;
using ForkPlus.Plugins.BuiltIn.HexDiff;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.UI.Controls
{
	public class FileContentControl : Grid
	{
		public interface IFileContentControlSubControl
		{
			void ControlWillBeRemovedFromFileContentControl();
		}

		private global::Avalonia.Controls.Control _subView;

		internal Sha? ContentRevision { get; set; }

		private readonly CodeEditorScrollPositionCache _positionCache = new CodeEditorScrollPositionCache();

		public static readonly TextContentControlCommands Commands = new TextContentControlCommands();

		public static readonly global::Avalonia.StyledProperty<GitCommandResult<Content>> ContentProperty =
    global::Avalonia.AvaloniaProperty.Register<FileContentControl, GitCommandResult<Content>>("Content", null);

		private int MaxContentSize => 1048576;

		public FileControlHeaderUserControl Header { get; }

		public RepositoryUserControl RepositoryUserControl { get; set; }

		public GitCommandResult<Content> Content
		{
			get
			{
				return (GitCommandResult<Content>)GetValue(ContentProperty);
			}
			set
			{
				SetValue(ContentProperty, value);
			}
		}

		public FileContentControl()
		{
			base.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			base.RowDefinitions.Add(new RowDefinition
			{
				Height = new GridLength(1.0, GridUnitType.Star)
			});
			Header = new FileControlHeaderUserControl();
			Header.SetValue(Grid.RowProperty, 0);
			Header.Collapse();
			base.Children.Add(Header);
		}

		public void ShowSubView<TChild>(Func<TChild> factory, Action<TChild, FileControlHeaderUserControl> initialize = null) where TChild : global::Avalonia.Controls.Control
		{
			if (_subView == null)
			{
				_subView = factory();
				if (!AttachSubView(_subView))
				{
					_subView = null;
					return;
				}
			}
			else if (!(_subView is TChild))
			{
				if (_subView is IFileContentControlSubControl fileContentControlSubControl)
				{
					fileContentControlSubControl.ControlWillBeRemovedFromFileContentControl();
				}
				base.Children.Remove(_subView);
				_subView = factory();
				if (!AttachSubView(_subView))
				{
					_subView = null;
					return;
				}
			}
			initialize?.Invoke(_subView as TChild, Header);
		}

		private bool AttachSubView(global::Avalonia.Controls.Control subView)
		{
			if (subView == null)
			{
				return false;
			}
			subView.SetValue(Grid.RowProperty, 1);
			return VisualTreeAttachmentHelper.TryAddChild(this, subView, GetType().Name + ".SubView");
		}

		protected override void OnPropertyChanged(global::Avalonia.AvaloniaPropertyChangedEventArgs e)
		{
			base.OnPropertyChanged(e);
			if (e.Property == ContentProperty)
			{
				Content = e.NewValue as GitCommandResult<Content>;
				UpdateView();
			}
		}

		protected virtual void UpdateView(bool loadLargeDiff = false)
		{
			GitModule gitModule = RepositoryUserControl.GitModule;
			if (gitModule == null)
			{
				return;
			}
			if (Content == null || !Content.Succeeded)
			{
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					h.Collapse();
				});
				return;
			}
			Content result = Content.Result;
			// v3.1.0：优先判断 HexContent（携带字节，走 Hex 视图），再回退到普通 BinaryContent（只有大小）
			HexContent hexContent = result as HexContent;
			if (hexContent != null)
			{
				ShowSubView(() => new HexContentControl(), delegate(HexContentControl c, FileControlHeaderUserControl h)
			{
				c.SetContent(hexContent.Path, hexContent.Data);
					ShowHeader(h, hexContent.Path, FileControlHeaderMode.Hex);
				});
				return;
			}
			BinaryContent binaryContent = result as BinaryContent;
			if (binaryContent != null)
			{
				ShowSubView(() => new BinaryFileContentControl(), delegate(BinaryFileContentControl c, FileControlHeaderUserControl h)
				{
					c.SetContent(gitModule, binaryContent);
					ShowHeader(h, binaryContent.Path);
				});
				return;
			}
			result = Content.Result;
			TextContent textContent = result as TextContent;
			if (textContent == null)
			{
				return;
			}
			if (!loadLargeDiff && textContent.Text.Length > MaxContentSize)
			{
				Log.Info("Changes for '" + textContent.Path + "' are too large to display");
				ShowSubView(() => new FallbackUserControl(), delegate(FallbackUserControl c, FileControlHeaderUserControl h)
				{
					c.ResetEvents();
					c.FallbackMessage = PreferencesLocalization.Current("Changes are too large to display");
					c.Button1Title = PreferencesLocalization.Current("Load Diff");
					c.Button1Click += delegate
					{
						UpdateView(loadLargeDiff: true);
					};
					h.Collapse();
				});
				return;
			}
			ShowSubView(delegate
			{
				TextContentControl textContentControl2 = new TextContentControl();
				textContentControl2.PositionCache = _positionCache;
				textContentControl2.ContextMenu = new ContextMenu();
				global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AddContextMenuClosingHandler(textContentControl2,delegate
				{
					textContentControl2.ContextMenu.Items.Clear();
				});
				return textContentControl2;
			}, delegate(TextContentControl c, FileControlHeaderUserControl h)
			{
				global::ForkPlus.UI.WpfCompat.ContextMenuCompat.AddContextMenuOpeningHandler(c,delegate(object s, global::ForkPlus.UI.WpfCompat.ContextMenuEventArgs e)
				{
					if (e.Source is TextContentControl { ContextMenu: var contextMenu } textContentControl)
					{
						contextMenu.Items.Clear();
						Commands.OpenFileInExternalEditor.AddMenuItems(RepositoryUserControl, textContentControl, contextMenu, textContent.Path);
						contextMenu.AddSeparatorIfNeeded();
						Commands.HunkHistory.AddMenuItems(RepositoryUserControl, c, textContent.Path, contextMenu, ContentRevision);
						contextMenu.Items.Add(new Separator());
						Commands.Copy.AddMenuItems(textContentControl, contextMenu);
					}
				});
				c.SetContent(textContent);
				ShowHeader(h, textContent.Path);
			});
		}

		public void ShowHeader(FileControlHeaderUserControl header, string filepath, FileControlHeaderMode mode = FileControlHeaderMode.None)
		{
			header.Show(filepath, null, mode);
		}
	}
}
