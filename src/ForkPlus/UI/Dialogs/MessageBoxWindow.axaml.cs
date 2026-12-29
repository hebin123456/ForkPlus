using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class MessageBoxWindow : ForkPlusDialogWindow
	{

		public MessageBoxWindow(string title, string description, string submitTitle, string cancelTitle = "Cancel", bool showCancelButton = true, double width = 600.0, bool showWarningIcon = false)
		{
			InitializeComponent();
			base.DialogTitle = Translate(title);
			base.DialogDescription = Translate(description);
			base.SubmitButtonTitle = Translate(submitTitle);
			base.CancelButtonTitle = Translate(cancelTitle);
			base.ShowCancelButton = showCancelButton;
			base.Width = width;
			base.ShowWarningIcon = showWarningIcon;
		}

		/// <summary>v4.0.12（2026-09-12）：headless 测试看门狗读取信息窗文本用。
		/// 基类 DialogDescription 是 protected，测试程序集（InternalsVisibleTo 只覆盖
		/// internal）够不着；此 internal 转发专供看门狗捕获 bisect 收敛弹窗等内容。</summary>
		internal string DialogDescriptionText => base.DialogDescription;

		// A warning can also be informational. Let the caller specify when confirming
		// actually discards data, independently of the language or button caption.
		internal MessageBoxWindow AsDestructive()
		{
			Classes.Add("destructive");
			return this;
		}

		private static string Translate(string text)
		{
			return PreferencesLocalization.Translate(text, ForkPlusSettings.Default.UiLanguage);
		}

	}
}
