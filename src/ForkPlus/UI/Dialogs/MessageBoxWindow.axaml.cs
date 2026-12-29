using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using ForkPlus.Services;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class MessageBoxWindow : ForkPlusDialogWindow
	{
		private readonly double _preferredWidth;
		private string _targetText;

		public MessageBoxWindow(string title, string description, string submitTitle, string cancelTitle = "Cancel", bool showCancelButton = true, double width = 600.0, bool showWarningIcon = false)
		{
			InitializeComponent();
			_preferredWidth = width;
			base.DialogTitle = Translate(title);
			base.DialogDescription = Translate(description);
			base.SubmitButtonTitle = Translate(submitTitle);
			base.CancelButtonTitle = Translate(cancelTitle);
			base.ShowCancelButton = showCancelButton;
			base.ShowWarningIcon = showWarningIcon;

			var body = DialogDescription ?? string.Empty;
			// Keep short, one-line messages compact. Respect smaller caller bounds
			// and leave room for translated titles and explicit action names.
			int length = Math.Max((DialogTitle?.Length ?? 0) * 2, body.Length);
			bool longOutput = body.Length > 320 || body.AsSpan().Count('\n') >= 4;
			base.Width = longOutput || length > 130 ? width : Math.Min(width, length > 60 ? 530 : 460);
			DetailsPanel.IsVisible = CopyDetailsButton.IsVisible = longOutput;
			CopyDetailsButton.Content = Translate("Copy");
		}

		/// <summary>v4.0.12（2026-09-12）：headless 测试看门狗读取信息窗文本用。
		/// 基类 DialogDescription 是 protected，测试程序集（InternalsVisibleTo 只覆盖
		/// internal）够不着；此 internal 转发专供看门狗捕获 bisect 收敛弹窗等内容。</summary>
		internal string DialogDescriptionText => base.DialogDescription;

		// A warning can also be informational. Let the caller specify when confirming
		// actually discards data, independently of the language or button caption.
		internal MessageBoxWindow AsDestructive()
		{
			ShowWarningIcon = true;
			Classes.Set("destructive", true);
			return this;
		}

		protected override ContentControl MessageBodyHost => DetailsPanel.IsVisible && _targetText == null ? DetailsContent : null;

		// Keep the consequence next to the title. Only the affected names scroll.
		// Paths and user-entered labels are data and must never pass through Translate.
		internal MessageBoxWindow WithTargets(params string[] targets)
		{
			if (targets == null || targets.Length == 0) return this;
			var names = targets.Where(x => !string.IsNullOrEmpty(x)).ToArray();
			if (names.Length == 0) return this;

			_targetText = string.Join(Environment.NewLine, names);
			string display = names.Any(x => x.Contains('\r') || x.Contains('\n'))
				? string.Join(Environment.NewLine, names.Select(x => x.Replace("\r", "\\r").Replace("\n", "\\n")))
				: _targetText;
			var list = new SelectableTextBlock
			{
				Text = display,
				TextWrapping = TextWrapping.Wrap,
				FontSize = 13,
				LineHeight = 19,
				IsTabStop = false
			};
			PreferencesLocalization.PreserveText(list);
			Width = Math.Min(_preferredWidth, Math.Max(Width, display.Length > 64 ? 560 : 500));
			DetailsContent.Content = new ScrollViewer
			{
				Name = "MessageTargetsScrollViewer",
				HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				MaxHeight = 204,
				Background = Brushes.Transparent,
				Content = list
			};
			DetailsPanel.IsVisible = CopyDetailsButton.IsVisible = true;
			return this;
		}

		private string _defaultAction;
		private string _optionAction;

		internal bool OptionSelected => ExplicitOption.IsChecked == true;

		// Changing the remote requires an explicit choice. Escape and the title-bar
		// close button must always cancel, even after the option has been checked.
		internal static MessageBoxWindow ForPushedUndo(string operation)
		{
			var dialog = new MessageBoxWindow(operation,
				"These commits have already been pushed. Only the local branch will change unless you also update the remote.",
				"Local only", showWarningIcon: true);
			dialog._defaultAction = dialog.SubmitButtonTitle;
			dialog._optionAction = Translate("Force push");
			dialog.ExplicitOption.Content = Translate("Also update the remote with --force-with-lease");
			dialog.OptionPanel.IsVisible = true;
			return dialog;
		}

		private void ExplicitOption_Changed(object sender, RoutedEventArgs e)
		{
			if (_defaultAction == null) return;
			SubmitButtonTitle = OptionSelected ? _optionAction : _defaultAction;
			Classes.Set("operationRisk", OptionSelected);
		}

		private void CopyDetails_Click(object sender, RoutedEventArgs e)
		{
			ServiceLocator.Clipboard.SetText(_targetText ?? DialogDescriptionText);
			CopyDetailsButton.Content = Translate("Copied");
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			if (!ShowCancelButton && e.Key == Key.Escape)
			{
				OnCancel();
				e.Handled = true;
				return;
			}
			base.OnKeyDown(e);
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
