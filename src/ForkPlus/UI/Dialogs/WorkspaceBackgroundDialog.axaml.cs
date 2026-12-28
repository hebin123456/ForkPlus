using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;

namespace ForkPlus.UI.Dialogs
{
	public partial class WorkspaceBackgroundDialog : ForkPlusDialogWindow
	{
		private Bitmap _image;
		private byte[] _bytes;
		private bool _changed;
		private bool _closed;
		private bool _saving;
		protected override bool IsSubmitAllowed => base.IsSubmitAllowed && Editor?.IsEnabled == true;

		private void SetBusy(bool busy)
		{
			Editor.IsEnabled = !busy;
			UpdateSubmitButton();
		}
		private static string T(string key) => PreferencesLocalization.Current(key);

		public WorkspaceBackgroundDialog()
		{
			InitializeComponent();
			ShowLogo = false;
			DialogTitle = T("Background image");
			SubmitButtonTitle = T("Apply");
			Choose.Content = T("Choose image") + "…";
			RemoveImage.Content = T("Remove image");
			IntensityLabel.Text = T("Opacity");
			Hint.Text = T("A local copy is saved in ForkPlus. The original stays unchanged.") + "\nPNG · JPEG · WebP  ≤ 16 MiB / 32 MP";
			Intensity.Value = ForkPlusSettings.Default.WorkspaceImageOpacity;
			Intensity.ValueChanged += (_, _) => UpdatePreview();
			Choose.Click += ChooseImage;
			RemoveImage.Click += (_, _) => Replace(null, null, true);
			Closing += (_, e) => { if (_saving) e.Cancel = true; };
			Closed += (_, _) =>
			{
				_closed = true;
				Preview.Source = null;
				_image?.Dispose();
			};
			UpdatePreview();
			if (ForkPlusSettings.Default.WorkspaceImageEnabled)
				Opened += async (_, _) => await LoadAsync(WorkspaceBackground.Location, false);
		}

		private void UpdatePreview()
		{
			Percent.Text = $"{Intensity.Value:0}%";
			Preview.Opacity = Intensity.Value / 100;
			RemoveImage.IsEnabled = _image != null || (!_changed && ForkPlusSettings.Default.WorkspaceImageEnabled);
			Intensity.IsEnabled = _image != null;
		}

		private void Replace(Bitmap image, byte[] bytes, bool changed)
		{
			Preview.Source = image;
			_image?.Dispose();
			_image = image;
			_bytes = bytes;
			_changed = changed;
			Error.IsVisible = false;
			UpdatePreview();
		}

		private async void ChooseImage(object sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			try
			{
				var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
				{
					Title = T("Choose image"),
					FileTypeFilter = new[] { new FilePickerFileType("PNG, JPEG, WebP")
						{ Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp" } } }
				});
				if (_closed || files.Count == 0) return;
				using var file = files[0];
				await LoadAsync(file.TryGetLocalPath(), true);
			}
			catch (Exception ex) { ReportError(ex); }
		}

		internal async Task LoadAsync(string path, bool changed)
		{
			SetBusy(true);
			try
			{
				var result = await Task.Run(() => WorkspaceBackground.Read(path));
				if (_closed) result.Image.Dispose();
				else Replace(result.Image, changed ? result.Bytes : null, changed);
			}
			catch (Exception ex) { ReportError(ex); }
			finally
			{
				SetBusy(false);
			}
		}

		private void ReportError(Exception ex)
		{
			Log.Warn("Workspace background: " + ex.Message);
			Error.Text = T("Could not load or save the image. Check the file size, format and permissions.");
			Error.IsVisible = true;
		}

		protected override async void OnSubmit()
		{
			if (!IsSubmitAllowed) return;
			if (_changed)
			{
				_saving = true;
				SetBusy(true);
				try { await Task.Run(() => WorkspaceBackground.Store(WorkspaceBackground.Location, _bytes)); }
				catch (Exception ex) { ReportError(ex); return; }
				finally
				{
					_saving = false;
					SetBusy(false);
				}
			}
			var settings = ForkPlusSettings.Default;
			if (_changed) settings.WorkspaceImageEnabled = _image != null;
			settings.WorkspaceImageOpacity = (int)Math.Round(Intensity.Value);
			settings.Save();
			global::ForkPlus.UI.Theme.Refresh();
			if (MainWindow.Instance is { } main && (_changed || _image != null))
			{
				Preview.Source = null;
				main.SetWorkspaceImage(_image);
				_image = null; // The main window owns this bitmap now.
			}
			base.OnSubmit();
		}
	}
}
