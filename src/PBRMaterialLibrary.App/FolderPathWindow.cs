using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace PBRMaterialLibrary.App
{
    public sealed class FolderPathWindow : Window
    {
        private readonly TextBox _pathBox;

        public string SelectedPath { get; private set; }

        public FolderPathWindow(string initialPath)
        {
            Title = "选择材质目录";
            Icon = AppIcon.Load();
            Width = 620;
            Height = 210;
            MinWidth = 520;
            MinHeight = 190;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(22, 24, 28));
            Foreground = Brushes.White;
            Resources[typeof(ScrollBar)] = MainWindow.CreateScrollBarStyle();

            var root = new StackPanel { Margin = new Thickness(18) };
            Content = root;

            root.Children.Add(new TextBlock
            {
                Text = "材质目录",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            _pathBox = new TextBox
            {
                Text = initialPath ?? "",
                Height = 32,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 12),
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(38, 43, 53)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(70, 80, 98))
            };
            root.Children.Add(_pathBox);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            root.Children.Add(actions);

            actions.Children.Add(MakeButton("浏览...", Browse));
            actions.Children.Add(MakeButton("确定", Confirm));
            actions.Children.Add(MakeButton("取消", delegate { DialogResult = false; Close(); }));

            AppWindowChrome.Apply(this, "选择材质目录");
        }

        private Button MakeButton(string text, RoutedEventHandler handler)
        {
            var button = new Button
            {
                Content = text,
                Width = 88,
                Height = 30,
                Margin = new Thickness(8, 0, 0, 0)
            };
            button.Click += handler;
            return button;
        }

        private void Browse(object sender, RoutedEventArgs e)
        {
            using (var dialog = new Forms.FolderBrowserDialog())
            {
                dialog.Description = "选择 PBR 材质根目录";
                if (!string.IsNullOrWhiteSpace(_pathBox.Text) && Directory.Exists(_pathBox.Text))
                {
                    dialog.SelectedPath = _pathBox.Text;
                }
                if (dialog.ShowDialog() == Forms.DialogResult.OK)
                {
                    _pathBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void Confirm(object sender, RoutedEventArgs e)
        {
            var path = _pathBox.Text.Trim();
            if (!Directory.Exists(path))
            {
                MessageBox.Show(this, "目录不存在，请检查路径。", "无法打开目录", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SelectedPath = path;
            DialogResult = true;
            Close();
        }
    }
}
