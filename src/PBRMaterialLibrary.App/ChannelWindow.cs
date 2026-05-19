using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PBRMaterialLibrary.Core;

namespace PBRMaterialLibrary.App
{
    public sealed class ChannelWindow : Window
    {
        public ChannelWindow(MaterialRecord material)
        {
            Title = material.Name + " - 通道图";
            Icon = AppIcon.Load();
            var count = Math.Max(1, material.Entries.Count);
            var columns = Math.Min(4, count);
            var rows = (int)Math.Ceiling(count / (double)columns);
            Width = Math.Min(980, 40 + columns * 222);
            Height = Math.Min(760, 138 + rows * 248);
            MinWidth = 320;
            MinHeight = 320;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(30, 33, 39));
            Foreground = Brushes.White;
            Resources[typeof(ScrollBar)] = MainWindow.CreateScrollBarStyle();

            var root = new DockPanel
            {
                Margin = new Thickness(18),
                Background = new SolidColorBrush(Color.FromRgb(30, 33, 39))
            };
            Content = root;

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            MainWindow.AttachAcceleratedMouseWheel(scroll);
            var grid = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };
            scroll.Content = grid;
            root.Children.Add(scroll);

            foreach (var entry in material.Entries.OrderBy(e => e.Channel).ThenBy(e => e.Name))
            {
                grid.Children.Add(CreateChannelCard(entry));
            }

            AppWindowChrome.Apply(this, material.Name + " - 通道图");
        }

        private UIElement CreateChannelCard(TextureAsset entry)
        {
            var border = new Border
            {
                Width = 206,
                Margin = new Thickness(8),
                Background = new SolidColorBrush(Color.FromRgb(44, 49, 59)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(74, 83, 99)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(8),
                Cursor = Cursors.Hand,
                ToolTip = entry.AbsolutePath
            };

            var stack = new StackPanel();
            border.Child = stack;

            var preview = new Border
            {
                Height = 156,
                Background = new SolidColorBrush(Color.FromRgb(34, 37, 44)),
                CornerRadius = new CornerRadius(10)
            };
            stack.Children.Add(preview);

            var imagePath = !string.IsNullOrWhiteSpace(entry.PreviewPath) && File.Exists(entry.PreviewPath)
                ? entry.PreviewPath
                : entry.AbsolutePath;

            if (File.Exists(imagePath))
            {
                preview.Child = new Image
                {
                    Source = LoadBitmap(imagePath),
                    Stretch = Stretch.UniformToFill
                };
            }
            else
            {
                preview.Child = new TextBlock
                {
                    Text = "no preview",
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 158, 170)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            stack.Children.Add(new TextBlock
            {
                Text = entry.Label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(4, 8, 4, 2)
            });
            stack.Children.Add(new TextBlock
            {
                Text = entry.Name,
                Foreground = new SolidColorBrush(Color.FromRgb(179, 188, 202)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(4, 0, 4, 2)
            });

            border.PreviewMouseMove += delegate(object sender, MouseEventArgs args)
            {
                if (args.LeftButton == MouseButtonState.Pressed && File.Exists(entry.AbsolutePath))
                {
                    var data = new DataObject(DataFormats.FileDrop, new[] { entry.AbsolutePath });
                    DragDrop.DoDragDrop(border, data, DragDropEffects.Copy);
                }
            };

            border.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args)
            {
                if (args.ClickCount >= 2 && File.Exists(entry.AbsolutePath))
                {
                    Process.Start(new ProcessStartInfo(entry.AbsolutePath) { UseShellExecute = true });
                    args.Handled = true;
                }
            };

            return border;
        }

        private static BitmapImage LoadBitmap(string path)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
    }
}
