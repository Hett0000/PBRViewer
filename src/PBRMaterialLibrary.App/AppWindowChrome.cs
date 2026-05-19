using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;

namespace PBRMaterialLibrary.App
{
    internal static class AppWindowChrome
    {
        public static void Apply(Window window, string title)
        {
            var content = window.Content as UIElement;
            if (content == null)
            {
                return;
            }

            window.Content = null;
            window.WindowStyle = WindowStyle.None;
            WindowChrome.SetWindowChrome(window, new WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            });

            var frame = new DockPanel
            {
                Background = new SolidColorBrush(Color.FromRgb(22, 24, 28))
            };

            var titleBar = BuildTitleBar(window, title);
            DockPanel.SetDock(titleBar, Dock.Top);
            frame.Children.Add(titleBar);
            frame.Children.Add(content);
            window.Content = frame;
        }

        private static UIElement BuildTitleBar(Window window, string title)
        {
            var bar = new DockPanel
            {
                Height = 42,
                Background = new SolidColorBrush(Color.FromRgb(27, 30, 36)),
                LastChildFill = true
            };

            bar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2 && window.ResizeMode != ResizeMode.NoResize)
                {
                    ToggleMaximize(window);
                    return;
                }

                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try
                    {
                        window.DragMove();
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(buttons, Dock.Right);
            buttons.Children.Add(TitleButton("\uE921", "最小化", delegate { window.WindowState = WindowState.Minimized; }));
            if (window.ResizeMode != ResizeMode.NoResize)
            {
                buttons.Children.Add(TitleButton("\uE922", "最大化/还原", delegate { ToggleMaximize(window); }));
            }
            buttons.Children.Add(TitleButton("\uE8BB", "关闭", delegate { window.Close(); }, true));
            bar.Children.Add(buttons);

            var titleText = new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(232, 237, 246)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(14, 0, 12, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            bar.Children.Add(titleText);

            return bar;
        }

        private static Button TitleButton(string glyph, string tooltip, Action action, bool closeButton = false)
        {
            var button = new Button
            {
                Content = glyph,
                ToolTip = tooltip,
                Width = 46,
                Height = 42,
                FontSize = 12,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                Foreground = Brushes.White,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Style = CreateTitleButtonStyle()
            };

            button.Click += delegate { action(); };
            button.MouseEnter += delegate
            {
                button.Background = closeButton
                    ? new SolidColorBrush(Color.FromRgb(196, 43, 28))
                    : new SolidColorBrush(Color.FromRgb(43, 48, 58));
            };
            button.MouseLeave += delegate { button.Background = Brushes.Transparent; };
            return button;
        }

        private static Style CreateTitleButtonStyle()
        {
            const string xaml =
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" TargetType=\"Button\">" +
                "<Setter Property=\"Foreground\" Value=\"White\"/>" +
                "<Setter Property=\"Background\" Value=\"Transparent\"/>" +
                "<Setter Property=\"BorderThickness\" Value=\"0\"/>" +
                "<Setter Property=\"Template\">" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType=\"Button\">" +
                "<Border Background=\"{TemplateBinding Background}\">" +
                "<ContentPresenter HorizontalAlignment=\"Center\" VerticalAlignment=\"Center\"/>" +
                "</Border>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        private static void ToggleMaximize(Window window)
        {
            window.WindowState = window.WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }
    }
}
