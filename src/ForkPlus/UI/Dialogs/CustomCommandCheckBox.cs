using Avalonia;
using Avalonia.Controls;
using ForkPlus.UI.CustomCommands;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.UI.Dialogs
{
	public class CustomCommandCheckBox : CheckBox
	{
		protected override System.Type StyleKeyOverride => typeof(CheckBox);

		private readonly CustomCommandUI.Control.CheckBox _checkBox;

		public string CheckedValue => _checkBox.CheckedValue;

		public string UncheckedValue => _checkBox.UncheckedValue;

		public CustomCommandCheckBox(CustomCommandUI.Control.CheckBox checkBox)
		{
			_checkBox = checkBox;
			base.Content = checkBox.Title;
			base.IsChecked = checkBox.DefaultValue;
		}
	}
}
