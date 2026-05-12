using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
            var count = Math.Max(1, material.Entries.Count);
            var columns = Math.Min(4, count);
            var rows = (int)Math.Ceiling(count / (double)columns);
            Width = Math.Min(980, 40 + columns * 222);
            Height = Math.Min(760, 138 + rows * 248);
            MinWidth = 320;
            MinHeight = 320;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(22, 24, 28));
            Foreground = Brushes.White;

            var root = new DockPanel { Margin = new Thickness(18) };
            Content = root;

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            header.Children.Add(new TextBlock
            {
                Text = material.Name,
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            header.Children.Add(new TextBlock
            {
                Text = "拖拽任意通道图到其他软件使用",
                Foreground = new SolidColorBrush(Color.FromRgb(169, 178, 192)),
                Margin = new Thickness(0, 4, 0, 0)
            });

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var grid = new WrapPanel();
            scroll.Content = grid;
            root.Children.Add(scroll);

            foreach (var entry in material.Entries.OrderBy(e => e.Channel).ThenBy(e => e.Name))
            {
                grid.Children.Add(CreateChannelCard(entry));
            }
        }

        private UIElement CreateChannelCard(TextureAsset entry)
        {
            var border = new Border
            {
                Width = 206,
                Margin = new Thickness(0, 0, 16, 16),
                Background = new SolidColorBrush(Color.FromRgb(36, 40, 49)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(61, 68, 80)),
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
                Background = new SolidColorBrush(Color.FromRgb(24, 26, 31)),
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
                Margin = new Thickness(4, 10, 4, 2)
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

            border.MouseLeftButtonUp += delegate
            {
                if (File.Exists(entry.AbsolutePath))
                {
                    Process.Start(new ProcessStartInfo(entry.AbsolutePath) { UseShellExecute = true });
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
