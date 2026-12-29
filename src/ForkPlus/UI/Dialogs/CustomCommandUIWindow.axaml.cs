using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Input;
using Avalonia.Media;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.UI.Controls;
using ForkPlus.UI.CustomCommands;
using ForkPlus.UI.UserControls;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.UI.Dialogs
{
	public partial class CustomCommandUIWindow : ForkPlusDialogWindow
	{
		private readonly RepositoryUserControl _repositoryUserControl;

		private readonly string _customCommandName;

		private readonly CustomCommandEnvironment _env;

		private readonly CustomCommandUI.Button button1;

		private readonly CustomCommandUI.Button button2;

		public CustomCommandUIWindow(RepositoryUserControl repositoryUserControl, string customCommandName, CustomCommandUI customCommandUI, CustomCommandEnvironment env)
		{
			_repositoryUserControl = repositoryUserControl;
			_customCommandName = customCommandName;
			_env = env;
			InitializeComponent();
			base.DialogTitle = _env.ReplaceVariablesWithValues(string.IsNullOrWhiteSpace(customCommandUI.Title) ? customCommandName : customCommandUI.Title);
			base.DialogDescription = _env.ReplaceVariablesWithValues(customCommandUI.Description ?? string.Empty);
			base.ShowSubmitButton = false;
			base.ShowCancelButton = true;
			base.CancelButtonTitle = PreferencesLocalization.Current("Close");
			FieldsPanel.IsVisible = customCommandUI.Controls.Length > 0;
			if (customCommandUI.Controls.Length != 0)
			{
				CreateControls(customCommandUI.Controls);
			}
			if (customCommandUI.Buttons.Length != 0)
			{
				button1 = customCommandUI.Buttons.FirstItem();
				base.SubmitButtonTitle = _env.ReplaceVariablesWithValues(button1.Title);
				base.ShowSubmitButton = true;
			}
			if (customCommandUI.Buttons.Length > 1)
			{
				button2 = customCommandUI.Buttons.LastItem();
				base.CancelButtonTitle = _env.ReplaceVariablesWithValues(button2.Title);
			}
		}

		protected override void OnKeyDown(KeyEventArgs e)
		{
			// The second button can run another user-defined action. Escape is
			// always dismissal and must never invoke that action.
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				base.OnCancel();
				return;
			}
			base.OnKeyDown(e);
		}

		protected override void OnSubmit() => ExecuteButton(button1, true);

		protected override void OnCancel() => ExecuteButton(button2, false);

		private void ExecuteButton(CustomCommandUI.Button button, bool primary)
		{
			if (button?.Action == null || button.Action is CancelCustomCommandAction)
			{
				base.OnCancel();
				return;
			}

			// Fields are added in command order. Labels have no argument of their own.
			var args = new List<CustomCommandEnvironment.Parameter>(_env.Parameters);
			foreach (var field in ControlsContainer.Children)
			{
				switch (field)
				{
					case PlaceholderTextBox text:
						args.Add(new CustomCommandEnvironment.TextParameter(text.Text));
						break;
					case PathTextBoxUserControl path:
						args.Add(new CustomCommandEnvironment.PathParameter(path.StringValue));
						break;
					case ReferenceDropdownUserControl reference:
						args.Add(new CustomCommandEnvironment.ReferenceParameter(reference.SelectedReference));
						break;
					case CustomCommandCheckBox check:
						args.Add(new CustomCommandEnvironment.OptionalTextParameter(
							check.IsChecked == true ? check.CheckedValue : check.UncheckedValue));
						break;
				}
			}
			button.Action.Execute(_repositoryUserControl, _customCommandName, new CustomCommandEnvironment(_env.GitModule, args.ToArray()));
			if (primary) base.OnSubmit();
			else base.OnCancel();
		}

		private void CreateControls(CustomCommandUI.Control[] controls)
		{
			int num = 0;
			foreach (CustomCommandUI.Control control in controls)
			{
				if (control is CustomCommandUI.Control.GenericTextBox genericTextBox)
				{
					TextBlock element = CreateTitleTextBlock(genericTextBox.Title, num);
					PlaceholderTextBox element2 = CreateGenericTextBox(genericTextBox, num);
					ControlsContainer.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
					ControlsContainer.Children.Add(element);
					ControlsContainer.Children.Add(element2);
				}
				else if (control is CustomCommandUI.Control.PathTextBox pathTextBox)
				{
					TextBlock element3 = CreateTitleTextBlock(pathTextBox.Title, num);
					PathTextBoxUserControl element4 = CreatePathTextBox(pathTextBox, num);
					ControlsContainer.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
					ControlsContainer.Children.Add(element3);
					ControlsContainer.Children.Add(element4);
				}
				else if (control is CustomCommandUI.Control.Dropdown dropdown)
				{
					TextBlock element5 = CreateTitleTextBlock(dropdown.Title, num);
					ReferenceDropdownUserControl element6 = CreateReferenceDropdown(dropdown, num);
					ControlsContainer.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
					ControlsContainer.Children.Add(element5);
					ControlsContainer.Children.Add(element6);
				}
				else if (control is CustomCommandUI.Control.CheckBox checkBox)
				{
					CustomCommandCheckBox element7 = CreateCheckBox(checkBox, num);
					ControlsContainer.RowDefinitions.Add(new RowDefinition
					{
						Height = GridLength.Auto
					});
					ControlsContainer.Children.Add(element7);
				}
				num++;
			}
		}

		private TextBlock CreateTitleTextBlock(string title, int rowIndex)
		{
			TextBlock obj = new TextBlock
			{
				Text = title + ":",
				TextAlignment = TextAlignment.Left,
				TextWrapping = TextWrapping.Wrap,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0),
				FontSize = 13.0
			};
			Grid.SetColumn(obj, 0);
			Grid.SetRow(obj, rowIndex);
			return obj;
		}

		private PlaceholderTextBox CreateGenericTextBox(CustomCommandUI.Control.GenericTextBox genericTextBox, int rowIndex)
		{
			PlaceholderTextBox obj = new PlaceholderTextBox
			{
				Text = genericTextBox.Text,
				Placeholder = genericTextBox.Placeholder,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(8.0, 4.0, 0.0, 4.0),
				Padding = new Thickness(8, 4)
			};
			obj.Classes.Add("operationInput");
			Grid.SetColumn(obj, 1);
			Grid.SetRow(obj, rowIndex);
			return obj;
		}

		private PathTextBoxUserControl CreatePathTextBox(CustomCommandUI.Control.PathTextBox pathTextBox, int rowIndex)
		{
			PathTextBoxUserControl obj = new PathTextBoxUserControl(this, pathTextBox.PathDialogType)
			{
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(8.0, 4.0, 0.0, 4.0)
			};
			string text = "";
			string text2 = pathTextBox.DefaultDirectory;
			if (text2 != null)
			{
				if (!Path.IsPathRooted(text2))
				{
					text2 = Path.Combine(_env.GitModule.Path, text2);
				}
				text = ((pathTextBox.PathDialogType == CustomCommandUI.Control.PathTextBox.DialogType.OpenDirectory) ? text2 : Path.Combine(text2, pathTextBox.FileName));
			}
			else
			{
				string fileName = pathTextBox.FileName;
				text = ((fileName == null || pathTextBox.PathDialogType == CustomCommandUI.Control.PathTextBox.DialogType.OpenDirectory) ? "" : Path.Combine(_env.GitModule.Path, fileName));
			}
			obj.StringValue = text;
			Grid.SetColumn(obj, 1);
			Grid.SetRow(obj, rowIndex);
			return obj;
		}

		private ReferenceDropdownUserControl CreateReferenceDropdown(CustomCommandUI.Control.Dropdown dropdown, int rowIndex)
		{
			ReferenceDropdownUserControl obj = new ReferenceDropdownUserControl(_repositoryUserControl.RepositoryData, dropdown)
			{
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(8.0, 4.0, 0.0, 4.0)
			};
			Grid.SetColumn(obj, 1);
			Grid.SetRow(obj, rowIndex);
			return obj;
		}

		private CustomCommandCheckBox CreateCheckBox(CustomCommandUI.Control.CheckBox checkBox, int rowIndex)
		{
			CustomCommandCheckBox obj = new CustomCommandCheckBox(checkBox)
			{
				Classes = { "messageOption" },
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(8.0, 4.0, 0.0, 4.0),
				FontSize = 13.0
			};
			Grid.SetColumn(obj, 1);
			Grid.SetRow(obj, rowIndex);
			return obj;
		}

	}
}
