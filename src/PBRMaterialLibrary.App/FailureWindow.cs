using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using PBRMaterialLibrary.Core;

namespace PBRMaterialLibrary.App
{
    public sealed class FailureWindow : Window
    {
        public FailureWindow(IEnumerable<ScanFailure> failures)
        {
            Title = "失败项";
            Icon = AppIcon.Load();
            Width = 760;
            Height = 460;
            MinWidth = 560;
            MinHeight = 320;
            Background = new SolidColorBrush(Color.FromRgb(22, 24, 28));
            Foreground = Brushes.White;
            Resources[typeof(ScrollBar)] = MainWindow.CreateScrollBarStyle();

            var root = new DockPanel { Margin = new Thickness(18) };
            Content = root;

            var title = new TextBlock
            {
                Text = "扫描失败项",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12)
            };
            DockPanel.SetDock(title, Dock.Top);
            root.Children.Add(title);

            var list = new ListBox
            {
                Background = new SolidColorBrush(Color.FromRgb(32, 36, 45)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(54, 61, 74)),
                Foreground = Brushes.White
            };
            root.Children.Add(list);

            var hasAny = false;
            foreach (var failure in failures)
            {
                hasAny = true;
                list.Items.Add(failure.Stage + " · " + failure.Reason + "\n" + failure.Path);
            }

            if (!hasAny)
            {
                list.Items.Add("暂无失败项。");
            }

            AppWindowChrome.Apply(this, "失败项");
        }
    }
}
