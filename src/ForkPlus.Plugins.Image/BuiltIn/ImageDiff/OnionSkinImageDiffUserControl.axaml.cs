using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup;
using Avalonia.Media.Imaging;
using Avalonia.Layout;
using Avalonia.Styling;

namespace ForkPlus.Plugins.BuiltIn.ImageDiff
{
	public partial class OnionSkinImageDiffUserControl : UserControl
	{

		public OnionSkinImageDiffUserControl()
		{
			InitializeComponent();
			PluginEnvironment.ApplyLocalization(this);
			base.SizeChanged += delegate
			{
				RefreshOverlayImageSize();
			};
			AttachedToVisualTree += (_, _) =>
			{
				PluginEnvironment.ImageDiffHighlightPixelsChanged += HighlightChanged;
				RefreshHighlightImageDiff();
			};
			DetachedFromVisualTree += (_, _) => PluginEnvironment.ImageDiffHighlightPixelsChanged -= HighlightChanged;
			RefreshHighlightImageDiff();
		}

		private void HighlightChanged(bool enabled)
		{
			RefreshHighlightImageDiff();
		}

		/// <summary>v4.3.1：与并排视图共享的缩放/平移状态（由 BinaryDiffUserControl 注入同一实例）。</summary>
		[Null]
		public ImageZoomState ZoomState
		{
			get
			{
				return OverlayImage.ZoomState;
			}
			set
			{
				OverlayImage.ZoomState = value;
			}
		}

		public void Refresh(ImageData oldImageData, ImageData newImageData, global::Avalonia.Media.Imaging.Bitmap diffImageSource, bool showTitle)
		{
			if (oldImageData == null || newImageData == null)
			{
				return;
			}
			global::Avalonia.Media.Imaging.Bitmap imageSource = oldImageData.ImageSource;
			if (imageSource == null)
			{
				return;
			}
			global::Avalonia.Media.Imaging.Bitmap imageSource2 = newImageData.ImageSource;
			if (imageSource2 != null)
			{
				OverlayImage.SetContent(imageSource, imageSource2, diffImageSource);
				RefreshOverlayImageSize();
				RefreshLfsLabel(NewLfsLabel, NewNotLfsLabel, newImageData);
				RefreshLfsLabel(OldLfsLabel, OldNotLfsLabel, oldImageData);
				if (showTitle)
				{
					OldTextBlock.IsVisible = true;
					NewTextBlock.IsVisible = true;
				}
				else
				{
					OldTextBlock.IsVisible = false;
					NewTextBlock.IsVisible = false;
				}
			}
		}

		private void RefreshOverlayImageSize()
		{
			// The mode bar occupies its own grid row. Reserve the 35 DIP title,
			// both 8 DIP insets and 1 DIP borders, plus the onion slider when present.
			double height = Math.Max(0, Bounds.Height - 35 - 18 - 22);
			double width = Math.Max(0, Bounds.Width - 18);
			OverlayImage.ParentBounds = new Size(width, height);
			RefreshOverlayImageOpacity();
		}

		private void RefreshHighlightImageDiff()
		{
			OverlayImage.HighlightImageDiff = PluginEnvironment.HighlightImageDiff;
		}

		private void RefreshOverlayImageOpacity()
		{
			OverlayImage.NewOpacity = Slider.Value;
		}

		private void RefreshLfsLabel(global::Avalonia.Controls.Control lfsLabel, global::Avalonia.Controls.Control notLfsLabel, ImageData imageData) // Migration note：WPF Label → XAML 已改 TextBlock/ContentControl，签名放宽为 Control。
		{
			if (imageData.IsLfs)
			{
				lfsLabel.IsVisible = true;
				notLfsLabel.IsVisible = false;
				return;
			}
			lfsLabel.IsVisible = false;
			if (imageData.IsTracked && imageData.FileSize > 500000)
			{
				notLfsLabel.IsVisible = true;
				global::Avalonia.Controls.ToolTip.SetTip(notLfsLabel,string.Format(PluginEnvironment.Translate("File is {0} and is not managed by LFS"), PluginSizeFormat.ReadableFileSize(imageData.FileSize)));
			}
			else
			{
				notLfsLabel.IsVisible = false;
			}
		}

		// Migration note：WPF Slider.ValueChanged 是 RoutedPropertyChangedEventHandler<double>，
		// Avalonia RangeBase.ValueChanged 是 EventHandler<RangeBaseValueChangedEventArgs>。
		private void Slider_ValueChanged(object sender, global::Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e)
		{
			RefreshOverlayImageOpacity();
		}

	}
}
