using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.Settings;
using ForkPlus.UI.Commands;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.QuickLaunch
{
	public partial class QuickLaunchWindow : CustomWindow
	{
		private bool _closing;
		private string _displayedQuery;
		private string Query => (CommandTextBox.Text ?? string.Empty).Trim().ToLowerInvariant();

		private ICommandProvider _currentCommandProvider = new DummyCommandProvider();

		private readonly DelayedAction<bool> _refreshCommandListAction;

		private bool _showCheckout;

		private RepositoryUserControl RepositoryUserControl => Application.Current.ActiveRepositoryUserControl();

		public QuickLaunchWindow(bool showCheckout = false)
		{
			InitializeComponent();
			if (global::ForkPlus.DesignTimeHelper.IsInDesignMode())
			{
				base.Title = PreferencesLocalization.Current("Quick Launch");
				return;
			}
			Title = PreferencesLocalization.Current("Quick Launch");
			MoveLabel.Text = PreferencesLocalization.Current("Move");
			ChooseLabel.Text = PreferencesLocalization.Current("Choose");
			EmptyHelp.Text = PreferencesLocalization.Current("Try a different command or repository name.");
			EmptyHint.Text = PreferencesLocalization.Current("No matching results");
			ToolTip.SetTip(Dismiss, PreferencesLocalization.Current("Close"));
			this.SetOwnerCompat(MainWindow.Instance); // Migration note：扩展方法不能 base. 调用
			_showCheckout = showCheckout;
			_refreshCommandListAction = new DelayedAction<bool>(RefreshCommandList, 0.1);
			Closed += (_, _) =>
			{
				_closing = true;
				_refreshCommandListAction.Dispose();
			};
			base.Loaded += delegate
			{
				_refreshCommandListAction.InvokeNow(parameter: false);
			};
			AddHandler(global::Avalonia.Input.InputElement.KeyDownEvent, QuickLaunchWindow_PreviewKeyDown, global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
			base.Deactivated += delegate
			{
				base.Dispatcher.Post(delegate
				{
					CloseWindow();
				});
			};
			CommandTextBox commandTextBox = CommandTextBox;
			commandTextBox.CommandArgumentsCompleted = (EventHandler<object[]>)Delegate.Combine(commandTextBox.CommandArgumentsCompleted, (EventHandler<object[]>)delegate(object s, object[] e)
			{
				CloseWindow();
				Application.Current.Dispatcher.Post((Action)delegate
				{
					CommandTextBox.CommandDescriptor.Converter(e, RepositoryUserControl);
				});
			});
			CommandTextBox.TextChanged += delegate
			{
				if (!_closing) _refreshCommandListAction.InvokeWithDelay(parameter: false);
			};
			CommandTextBox commandTextBox2 = CommandTextBox;
			commandTextBox2.CommandArgumentChanged = (EventHandler)Delegate.Combine(commandTextBox2.CommandArgumentChanged, (EventHandler)delegate
			{
				_refreshCommandListAction.InvokeNow(parameter: false);
			});
			Task.Run(delegate
			{
				new RescanUserRepositoriesCommand().Execute(reset: false);
				base.Dispatcher.Post(delegate
				{
					if (!_closing && CommandTextBox.CommandDescriptor == null)
						_refreshCommandListAction.InvokeNow(parameter: false);
				});
			});
		}

		private void QuickLaunchWindow_PreviewKeyDown(object sender, KeyEventArgs e)
		{
			HandleNavigationKey(e);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			HandleNavigationKey(e);
			if (!e.Handled)
			{
				base.OnKeyDown(e);
			}
		}

		private void HandleNavigationKey(KeyEventArgs e)
		{
			if (e.Handled || _closing) return;
			// A fast Enter must never execute the result of an earlier query.
			if ((e.Key is Key.Return or Key.Up or Key.Down) && _displayedQuery != Query)
				_refreshCommandListAction.InvokeNow(false);
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				CloseWindow();
				return;
			}
			if (e.Key == Key.Return)
			{
				e.Handled = true;
				SubmitSelectedItem();
			}
			else
			{
				if (e.Key == Key.Down)
				{
					e.Handled = true;
					RepositoriesListBox.SelectNextRow(RepositoriesListBox.SelectedIndex, loop: true, (object x) => !(x is HeaderCommandProviderItem));
					return;
				}
				if (e.Key == Key.Up)
				{
					e.Handled = true;
					RepositoriesListBox.SelectPreviousRow(RepositoriesListBox.SelectedIndex, loop: true, (object x) => !(x is HeaderCommandProviderItem));
					return;
				}
			}
		}

		private void RepositoriesListBox_PointerReleased(object sender, global::Avalonia.Input.PointerReleasedEventArgs e)
		{
			if (e.InitialPressMouseButton != MouseButton.Left)
			{
				return;
			}
			if ((sender as ListBox)?.ContainerFromElement(e.Source as global::Avalonia.Visual) is not ListBoxItem { DataContext: CommandProviderItem item })
			{
				return;
			}
			if (item is HeaderCommandProviderItem || _displayedQuery != Query) return;
			RepositoriesListBox.SelectedItem = item;
			SubmitSelectedItem();
		}

		private void SubmitSelectedItem()
		{
			if (CommandTextBox.Text == "ftrace")
			{
				EnableDebugMode();
				CloseWindow();
			}
			else if (CommandTextBox.Text == "crash")
			{
				MainWindow.Commands.SendCrashReport.Execute();
				CloseWindow();
			}
			else
			{
				if (RepositoriesListBox?.SelectedItem is not CommandProviderItem commandProviderItem ||
					commandProviderItem is HeaderCommandProviderItem)
				{
					return;
				}
				if (CommandTextBox.CommandDescriptor == null)
				{
					if (commandProviderItem is PaletteCommandItem paletteCommandItem)
					{
						if (paletteCommandItem.Command.Arguments.Length == 0)
						{
							CloseWindow();
							paletteCommandItem.Command.Converter(new object[0], RepositoryUserControl);
						}
						else
						{
							CommandTextBox.SetCommandDescriptor(paletteCommandItem.Command);
						}
					}
					else if (commandProviderItem is RepositoryInfoItem repositoryInfoItem)
					{
						CloseWindow();
						RepositoryManagerUserControl.Commands.OpenRepository.Execute(repositoryInfoItem.Repository);
					}
					else
					{
						CloseWindow();
						Log.Error("root item must be a command or a repo");
					}
				}
				else
				{
					CommandTextBox.MoveNextArgument(commandProviderItem);
				}
			}
		}

		private void Dismiss_Click(object sender, global::Avalonia.Interactivity.RoutedEventArgs e) => CloseWindow();

		private void RefreshCommandList(bool _)
		{
			if (_closing) return;
			var previous = _currentCommandProvider;
			_currentCommandProvider = RefreshCommandProvider(CommandTextBox.CurrentCommandArgument);
			var query = Query;
			// An asynchronous repository rescan should not move a selection that
			// the user has already made with the keyboard.
			var selected = _displayedQuery == query && previous == _currentCommandProvider
				? RepositoriesListBox.SelectedItem as CommandProviderItem : null;
			_displayedQuery = query;
			_currentCommandProvider.Refresh(query);
			var items = _currentCommandProvider.Items;
			RepositoriesListBox.ItemsSource = items;
			int count = items.Count(x => x is not HeaderCommandProviderItem);
			EmptyHint.IsVisible = count == 0;
			EmptyHelp.IsVisible = count == 0 && CommandTextBox.CommandDescriptor == null;
			ResultSummary.Text = PreferencesLocalization.FormatCurrent("{0} results", count);
			if (_showCheckout)
			{
				_showCheckout = false;
				if (IReadOnlyListExtensions.FirstItem(_currentCommandProvider.Items, (CommandProviderItem x) => x is PaletteCommandItem paletteCommandItem && paletteCommandItem.Command.Name == "Checkout Branch") is PaletteCommandItem item)
				{
					int row = RepositoriesListBox.Items.IndexOf(item);
					RepositoriesListBox.SelectAndScrollIntoView(row, focus: false);
					SubmitSelectedItem();
					return;
				}
			}
			int index = selected == null ? -1 : Array.FindIndex(items, item => item.GetType() == selected.GetType()
				&& item.Title == selected.Title && item.SecondaryTitle == selected.SecondaryTitle);
			if (index < 0) index = Array.FindIndex(items, item => item is not HeaderCommandProviderItem);
			if (index >= 0) RepositoriesListBox.SelectAndScrollIntoView(index, focus: false);
		}

		private ICommandProvider RefreshCommandProvider(Argument argument)
		{
			if (argument == null)
			{
				if (_currentCommandProvider is DefaultCommandProvider)
				{
					return _currentCommandProvider;
				}
				return new DefaultCommandProvider(RepositoryUserControl?.RepositoryData);
			}
			if (argument.Type == _currentCommandProvider.Type)
			{
				return _currentCommandProvider;
			}
			RepositoryData repositoryData = RepositoryUserControl?.RepositoryData;
			if (repositoryData != null)
			{
				GitModule gitModule = RepositoryUserControl?.GitModule;
				if (gitModule != null)
				{
					switch (argument.Type)
					{
					case ArgumentType.RepositoryFile:
						return new RepositoryFileCommandProvider(gitModule);
					case ArgumentType.Remote:
						return new RemoteCommandProvider(repositoryData);
					case ArgumentType.Reference:
					case ArgumentType.Tag:
					case ArgumentType.Branch:
					case ArgumentType.LocalBranch:
					case ArgumentType.RemoteBranch:
						return new ReferenceCommandProvider(repositoryData, argument);
					case ArgumentType.FeatureBranch:
					case ArgumentType.HotfixBranch:
					case ArgumentType.ReleaseBranch:
						return new GitFlowCommandProvider(repositoryData.References.LocalBranches, repositoryData.GitFlowSettings, argument.Type);
					case ArgumentType.Workspace:
						return new WorkspaceCommandProvider(ForkPlusSettings.Default.Workspaces.All);
					default:
						return new DefaultCommandProvider(RepositoryUserControl?.RepositoryData);
					}
				}
			}
			if (argument.Type == ArgumentType.Workspace)
			{
				return new WorkspaceCommandProvider(ForkPlusSettings.Default.Workspaces.All);
			}
			return _currentCommandProvider;
		}

		private void CloseWindow()
		{
			if (_closing)
			{
				return;
			}
			_closing = true;
			try
			{
				Close();
			}
			catch (Exception ex)
			{
				Log.Warn("Failed to close window", ex);
			}
		}

		private void EnableDebugMode()
		{
			MainWindow.Commands.ToggleTraceElapsedTime.Execute();
		}

	}
}
