using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Markup;
using ForkPlus.Git;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls;
using ForkPlus.UI.UserControls.Preferences;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Interactivity;
using Avalonia.Input;
using ForkPlus.Settings;

namespace ForkPlus.UI.Dialogs
{
	public partial class RepositoryStatisticsWindow : ForkPlusDialogWindow
	{
		private readonly GitModule _gitModule;
		[Null]
		private readonly string _initialRef;
		private readonly bool _scrollToCodeLines;

		public RepositoryStatisticsWindow(GitModule gitModule)
			: this(gitModule, null, false)
		{
		}

		/// <param name="initialRef">初始统计的 refSpec（分支/tag/sha）。null/空 = Workspace snapshot。</param>
		/// <param name="scrollToCodeLines">打开时是否选择代码行数页。</param>
		public RepositoryStatisticsWindow(GitModule gitModule, [Null] string initialRef, bool scrollToCodeLines)
		{
			_gitModule = gitModule;
			_initialRef = initialRef;
			_scrollToCodeLines = scrollToCodeLines;
			base.ShowLogo = false;
			base.ShowHeader = false;
			InitializeComponent();
			base.ShowCancelButton = false;
			base.SubmitButtonTitle = PreferencesLocalization.Current("Close");
			ResizeMode = ResizeMode.CanResizeWithGrip;
			RepositoryNameTextBlock.Text = gitModule.Path;
			base.Loaded += RepositoryStatisticsWindow_Loaded;
			base.Closed += (_, _) => StatisticsUserControl.StopLoading();
		}

		private void RepositoryStatisticsWindow_Loaded(object sender, RoutedEventArgs e)
		{
			StatisticsUserControl.ShowStatistics(_gitModule, _initialRef, _scrollToCodeLines);
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (!e.Handled && e.KeyModifiers == KeyModifiers.None && e.Key == Key.F5)
			{
				e.Handled = true;
				StatisticsUserControl.RefreshCurrentPage();
				return;
			}
			base.OnKeyDown(e);
		}

	}
}
