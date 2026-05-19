using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PBRMaterialLibrary.Core;
using PBRMaterialLibrary.Infrastructure;
using Forms = System.Windows.Forms;

namespace PBRMaterialLibrary.App
{
    public sealed class MainWindow : Window
    {
        private readonly MaterialScanner _scanner = new MaterialScanner();
        private readonly ImportService _importService = new ImportService();
        private readonly List<MaterialRecord> _materials = new List<MaterialRecord>();
        private readonly string[] _materialTypes = { "全部", "石材", "木材", "金属", "布料", "皮革", "塑料", "玻璃", "地面", "墙面", "植物", "其他" };
        private readonly Dictionary<string, string> _manualMaterialTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly string _materialTypeStorePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PBRMaterialLibrary",
            "MaterialTypes.tsv");

        private CancellationTokenSource _scanCancellation;
        private string _rootPath;
        private string _selectedType = "全部";
        private MaterialRecord _selectedMaterial;

        private TextBlock _libraryNameText;
        private TextBox _searchBox;
        private ComboBox _channelFilter;
        private ComboBox _sortBox;
        private string _thumbSize = "中";
        private readonly List<Button> _thumbSizeButtons = new List<Button>();
        private WrapPanel _typePanel;
        private WrapPanel _cardPanel;
        private TextBlock _resultText;
        private TextBlock _statusText;
        private ProgressBar _progressBar;
        private Button _failureButton;
        private Button _cancelButton;
        private StackPanel _detailsPanel;

        public MainWindow()
        {
            Title = "PBR 材质库";
            Icon = AppIcon.Load();
            Width = 1280;
            Height = 760;
            MinWidth = 1080;
            MinHeight = 680;
            Background = new SolidColorBrush(Color.FromRgb(22, 24, 28));
            Foreground = Brushes.White;
            AllowDrop = true;

            ApplyControlStyles();
            LoadManualMaterialTypes();
            BuildUi();
            UpdateDetails(null);
            LoadCachedLibrary();
            AppWindowChrome.Apply(this, "PBR 材质库");

            DragEnter += OnDragEnter;
            Drop += OnDrop;
        }

        private void BuildUi()
        {
            var root = new DockPanel();
            Content = root;

            var status = BuildStatusBar();
            DockPanel.SetDock(status, Dock.Bottom);
            root.Children.Add(status);

            var top = BuildTopToolbar();
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var leftScroll = new ScrollViewer
            {
                Width = 310,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(25, 28, 34))
            };
            AttachAcceleratedMouseWheel(leftScroll);
            DockPanel.SetDock(leftScroll, Dock.Left);
            leftScroll.Content = BuildLeftPanel();
            root.Children.Add(leftScroll);

            var main = new DockPanel
            {
                Margin = new Thickness(16, 12, 16, 12)
            };
            root.Children.Add(main);

            _resultText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(179, 186, 197)),
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel.SetDock(_resultText, Dock.Top);
            main.Children.Add(_resultText);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            AttachAcceleratedMouseWheel(scroll);
            _cardPanel = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };
            scroll.Content = _cardPanel;
            main.Children.Add(scroll);
        }

        private UIElement BuildTopToolbar()
        {
            var panel = new DockPanel
            {
                Background = new SolidColorBrush(Color.FromRgb(27, 30, 36)),
                LastChildFill = true,
                Margin = new Thickness(0),
                Height = 64
            };

            var titleGroup = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(18, 0, 14, 0)
            };
            DockPanel.SetDock(titleGroup, Dock.Left);
            titleGroup.Children.Add(new TextBlock
            {
                Text = "PBR 材质库",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            });
            titleGroup.Children.Add(BuildTopLibraryModule());
            panel.Children.Add(titleGroup);

            var tools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(tools);

            _searchBox = new TextBox
            {
                Width = 280,
                Height = 34,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 8, 0),
                Text = ""
            };
            _searchBox.TextChanged += delegate { RenderMaterials(); };
            tools.Children.Add(_searchBox);

            _channelFilter = Combo("全部材质", "常用通道齐全", "缺少常用通道", "无 basecolor", "有失败贴图");
            _channelFilter.SelectionChanged += delegate { RenderMaterials(); };
            tools.Children.Add(_channelFilter);

            _sortBox = Combo("名称", "更新时间", "贴图数量", "缺失通道数量");
            _sortBox.SelectionChanged += delegate { RenderMaterials(); };
            tools.Children.Add(_sortBox);

            tools.Children.Add(BuildThumbSizeSelector());

            return panel;
        }

        private UIElement BuildTopLibraryModule()
        {
            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(34, 38, 47)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 66, 82)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 6, 8, 6),
                VerticalAlignment = VerticalAlignment.Center
            };

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            border.Child = panel;

            panel.Children.Add(new TextBlock
            {
                Text = "材质库",
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(235, 239, 246)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });

            _libraryNameText = new TextBlock
            {
                Text = "未选择",
                Width = 104,
                Foreground = new SolidColorBrush(Color.FromRgb(184, 193, 207)),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 6, 0)
            };
            panel.Children.Add(_libraryNameText);
            panel.Children.Add(IconButton("\uE838", "选择材质库", ChooseRoot, 46, 34));
            panel.Children.Add(IconButton("\uE72C", "重新扫描", StartScan, 46, 34));

            return border;
        }

        private UIElement BuildThumbSizeSelector()
        {
            var host = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(35, 39, 48)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(67, 76, 92)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(17),
                Padding = new Thickness(3),
                Margin = new Thickness(4, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            host.Child = panel;

            panel.Children.Add(ThumbSizeButton("小", "小缩略图", 4.0));
            panel.Children.Add(ThumbSizeButton("中", "中缩略图", 5.6));
            panel.Children.Add(ThumbSizeButton("大", "大缩略图", 7.2));
            RenderThumbSizeButtons();
            return host;
        }

        private UIElement BuildLeftPanel()
        {
            var panel = new StackPanel
            {
                Margin = new Thickness(14)
            };

            var typeSection = new StackPanel();
            typeSection.Children.Add(Label("材质类型"));
            _typePanel = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            foreach (var type in _materialTypes)
            {
                var captured = type;
                var button = Chip(type);
                button.Click += delegate
                {
                    _selectedType = captured;
                    RenderTypeChips();
                    RenderMaterials();
                };
                _typePanel.Children.Add(button);
            }
            typeSection.Children.Add(_typePanel);
            panel.Children.Add(SectionCard(typeSection));

            _detailsPanel = new StackPanel();
            panel.Children.Add(SectionCard(_detailsPanel));

            var importSection = new StackPanel();
            importSection.Children.Add(Label("导入整理"));
            importSection.Children.Add(Button("选择贴图导入", ChooseImportFiles, 248));
            importSection.Children.Add(new TextBlock
            {
                Text = "也可以把贴图文件直接拖入窗口。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(166, 173, 184)),
                Margin = new Thickness(0, 8, 0, 0)
            });
            panel.Children.Add(SectionCard(importSection));

            RenderTypeChips();
            return panel;
        }

        private UIElement BuildLibrarySection()
        {
            var panel = new StackPanel();

            var header = new DockPanel
            {
                LastChildFill = true,
                Margin = new Thickness(0, 0, 0, 8)
            };

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(actions, Dock.Right);
            actions.Children.Add(IconButton("\uE838", "选择材质库", ChooseRoot));
            actions.Children.Add(IconButton("\uE72C", "重新扫描", StartScan));
            header.Children.Add(actions);

            header.Children.Add(Label("材质库"));
            panel.Children.Add(header);

            _libraryNameText = new TextBlock
            {
                Text = "未选择",
                Foreground = new SolidColorBrush(Color.FromRgb(184, 193, 207)),
                Margin = new Thickness(0, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            panel.Children.Add(_libraryNameText);
            return panel;
        }

        private UIElement BuildStatusBar()
        {
            var panel = new DockPanel
            {
                Height = 38,
                Background = new SolidColorBrush(Color.FromRgb(27, 30, 36))
            };

            var rightActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 10, 0)
            };
            DockPanel.SetDock(rightActions, Dock.Right);
            _failureButton = SmallStatusButton("失败项 0", ShowFailures);
            _cancelButton = SmallStatusButton("取消", delegate
            {
                if (_scanCancellation != null)
                {
                    _scanCancellation.Cancel();
                }
            });
            rightActions.Children.Add(_failureButton);
            rightActions.Children.Add(_cancelButton);
            panel.Children.Add(rightActions);

            _progressBar = new ProgressBar
            {
                Width = 220,
                Height = 7,
                Minimum = 0,
                Maximum = 100,
                Margin = new Thickness(14, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(_progressBar, Dock.Left);
            panel.Children.Add(_progressBar);

            _statusText = new TextBlock
            {
                Text = "请选择材质库开始扫描。",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(Color.FromRgb(190, 198, 210)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            panel.Children.Add(_statusText);

            return panel;
        }

        private void ChooseRoot()
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择 PBR 材质根目录",
                CheckFileExists = false,
                CheckPathExists = true,
                ValidateNames = false,
                FileName = "选择此文件夹"
            };

            if (!string.IsNullOrWhiteSpace(_rootPath) && Directory.Exists(_rootPath))
            {
                dialog.InitialDirectory = _rootPath;
            }

            if (dialog.ShowDialog(this) == true)
            {
                var selectedPath = Directory.Exists(dialog.FileName) ? dialog.FileName : Path.GetDirectoryName(dialog.FileName);
                if (string.IsNullOrWhiteSpace(selectedPath) || !Directory.Exists(selectedPath))
                {
                    SetStatus("请选择有效的材质库目录。", 0);
                    return;
                }

                _rootPath = selectedPath;
                UpdateLibraryName();
                StartScan();
            }
        }

        private void UpdateLibraryName()
        {
            if (_libraryNameText == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(_rootPath))
            {
                _libraryNameText.Text = "未选择";
                return;
            }

            var trimmed = _rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            _libraryNameText.Text = string.IsNullOrWhiteSpace(Path.GetFileName(trimmed)) ? trimmed : Path.GetFileName(trimmed);
        }

        private void StartScan()
        {
            var path = _rootPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                SetStatus("请先选择材质库路径。", 0);
                return;
            }

            if (_scanCancellation != null)
            {
                _scanCancellation.Cancel();
            }

            _materials.Clear();
            RenderMaterials();
            UpdateDetails(null);
            _scanCancellation = new CancellationTokenSource();
            var token = _scanCancellation.Token;

            SetStatus("正在快速扫描缩略图...", 0);
            Task.Run(delegate
            {
                return _scanner.ScanBase(path, delegate(int current, int total, string message)
                {
                    Dispatcher.Invoke(delegate
                    {
                        SetStatus(message + "  " + current + "/" + total, total == 0 ? 0 : current * 100.0 / total);
                    });
                }, token);
            }, token).ContinueWith(task =>
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (task.IsCanceled)
                    {
                        SetStatus("扫描已取消。", 0);
                        return;
                    }

                    if (task.Exception != null)
                    {
                        SetStatus(task.Exception.GetBaseException().Message, 0);
                        return;
                    }

                    _materials.Clear();
                    foreach (var material in task.Result)
                    {
                        ApplyManualMaterialType(material);
                        _materials.Add(material);
                    }
                    RenderMaterials();
                    UpdateFailureButton();
                    SaveCachedLibrary();
                    SetStatus("缩略图已显示，正在后台整理通道图...", 100);
                    StartDetailScan(path, token);
                }));
            });
        }

        private void StartDetailScan(string path, CancellationToken token)
        {
            Task.Run(delegate
            {
                _scanner.ScanDetails(path, delegate(MaterialRecord material, int current, int total)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        ReplaceMaterial(material);
                        if (_selectedMaterial != null && string.Equals(_selectedMaterial.Id, material.Id, StringComparison.OrdinalIgnoreCase))
                        {
                            _selectedMaterial = material;
                            UpdateDetails(material);
                        }
                        UpdateMaterialCardSummary(material);
                        UpdateResultText();
                        UpdateFailureButton();
                    }));
                }, delegate(int current, int total, string message)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        SetStatus(message + "  " + current + "/" + total, total == 0 ? 0 : current * 100.0 / total);
                    }));
                }, token);
            }, token).ContinueWith(task =>
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (task.IsCanceled)
                    {
                        SetStatus("后台通道整理已取消。", 0);
                        return;
                    }

                    if (task.Exception != null)
                    {
                        SetStatus(task.Exception.GetBaseException().Message, 0);
                        return;
                    }

                    RenderMaterials();
                    UpdateFailureButton();
                    SaveCachedLibrary();
                    SetStatus("通道整理完成。失败 " + _scanner.Failures.Count + " 项。", 100);
                }));
            });
        }

        private void LoadCachedLibrary()
        {
            try
            {
                var state = LibraryStateStore.Load();
                if (state == null)
                {
                    SetStatus("请选择材质库开始扫描。", 0);
                    return;
                }

                _rootPath = state.RootPath;
                UpdateLibraryName();

                _materials.Clear();
                foreach (var material in state.Materials)
                {
                    ApplyManualMaterialType(material);
                    _materials.Add(material);
                }

                RenderMaterials();
                UpdateFailureButton();

                if (Directory.Exists(_rootPath))
                {
                    SetStatus("已载入上次材质库缓存：" + _materials.Count + " 个材质。", 100);
                }
                else
                {
                    SetStatus("已载入上次缓存，但材质库路径当前不可访问。", 100);
                }
            }
            catch (Exception ex)
            {
                SetStatus("载入上次材质库缓存失败：" + ex.Message, 0);
            }
        }

        private void SaveCachedLibrary()
        {
            if (string.IsNullOrWhiteSpace(_rootPath) || _materials.Count == 0)
            {
                return;
            }

            try
            {
                LibraryStateStore.Save(_rootPath, _materials);
            }
            catch (Exception ex)
            {
                SetStatus("保存材质库缓存失败：" + ex.Message, _progressBar == null ? 0 : _progressBar.Value);
            }
        }

        private void ReplaceMaterial(MaterialRecord material)
        {
            ApplyManualMaterialType(material);
            for (var i = 0; i < _materials.Count; i++)
            {
                if (string.Equals(_materials[i].Id, material.Id, StringComparison.OrdinalIgnoreCase))
                {
                    _materials[i] = material;
                    return;
                }
            }

            _materials.Add(material);
        }

        private void RenderMaterials()
        {
            if (_cardPanel == null)
            {
                return;
            }

            _cardPanel.Children.Clear();
            var items = ApplyFilters().ToList();
            foreach (var material in items)
            {
                _cardPanel.Children.Add(CreateMaterialCard(material));
            }

            if (_resultText != null)
            {
                UpdateResultText(items);
            }
        }

        private void UpdateResultText()
        {
            UpdateResultText(ApplyFilters().ToList());
        }

        private void UpdateResultText(IList<MaterialRecord> items)
        {
            if (_resultText != null)
            {
                _resultText.Text = string.Format("{0} 个材质 · {1} 张贴图 · {2} 项失败", items.Count, items.Sum(m => m.Entries.Count), _scanner.Failures.Count);
            }
        }

        private void UpdateMaterialCardSummary(MaterialRecord material)
        {
            if (_cardPanel == null || material == null)
            {
                return;
            }

            foreach (UIElement child in _cardPanel.Children)
            {
                var border = child as Border;
                if (border == null || !string.Equals(border.Tag as string, material.Id, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var stack = border.Child as StackPanel;
                if (stack != null && stack.Children.Count > 2)
                {
                    var summary = stack.Children[2] as TextBlock;
                    if (summary != null)
                    {
                        summary.Text = material.MaterialType + " · " + material.Entries.Count + " 张贴图";
                    }
                }

                ApplyCardSelectionStyle(border, IsSelectedMaterial(material));
                return;
            }
        }

        private IEnumerable<MaterialRecord> ApplyFilters()
        {
            IEnumerable<MaterialRecord> query = _materials;
            var search = _searchBox == null ? "" : _searchBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(m =>
                    Contains(m.Name, search) ||
                    Contains(m.RelativePath, search) ||
                    Contains(m.MaterialType, search) ||
                    m.Entries.Any(e => Contains(e.Name, search) || Contains(e.Channel, search)) ||
                    m.Tags.Any(t => Contains(t, search)));
            }

            if (!string.Equals(_selectedType, "全部", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(m => string.Equals(m.MaterialType, _selectedType, StringComparison.OrdinalIgnoreCase));
            }

            var channelFilter = SelectedText(_channelFilter);
            if (channelFilter == "常用通道齐全")
            {
                query = query.Where(m => m.HasCommonChannels);
            }
            else if (channelFilter == "缺少常用通道")
            {
                query = query.Where(m => !m.HasCommonChannels);
            }
            else if (channelFilter == "无 basecolor")
            {
                query = query.Where(m => !m.HasBaseColor);
            }
            else if (channelFilter == "有失败贴图")
            {
                query = query.Where(m => m.HasPreviewFailure);
            }

            var sort = SelectedText(_sortBox);
            if (sort == "更新时间")
            {
                query = query.OrderByDescending(m => m.Entries.Count == 0 ? DateTime.MinValue : m.Entries.Max(e => e.ModifiedAt));
            }
            else if (sort == "贴图数量")
            {
                query = query.OrderByDescending(m => m.Entries.Count);
            }
            else if (sort == "缺失通道数量")
            {
                query = query.OrderByDescending(MissingCommonCount);
            }
            else
            {
                query = query.OrderBy(m => m.Name);
            }

            return query;
        }

        private UIElement CreateMaterialCard(MaterialRecord material)
        {
            var size = ThumbSize();
            var border = new Border
            {
                Width = size,
                Margin = new Thickness(8, 0, 8, 16),
                Background = new SolidColorBrush(Color.FromRgb(36, 40, 49)),
                BorderBrush = IsSelectedMaterial(material) ? new SolidColorBrush(Color.FromRgb(125, 168, 255)) : new SolidColorBrush(Color.FromRgb(61, 68, 80)),
                BorderThickness = new Thickness(IsSelectedMaterial(material) ? 2 : 1),
                CornerRadius = new CornerRadius(14),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                Tag = material.Id
            };
            border.RenderTransform = new ScaleTransform(1, 1);

            var stack = new StackPanel();
            border.Child = stack;

            var imageHost = new Border
            {
                Height = size * 0.72,
                Margin = new Thickness(8, 8, 8, 0),
                Background = new SolidColorBrush(Color.FromRgb(24, 26, 31)),
                CornerRadius = new CornerRadius(11)
            };
            stack.Children.Add(imageHost);

            if (material.Thumbnail != null && !string.IsNullOrWhiteSpace(material.Thumbnail.ThumbnailPath) && File.Exists(material.Thumbnail.ThumbnailPath))
            {
                var image = new Image
                {
                    Stretch = Stretch.UniformToFill,
                    Source = LoadBitmap(material.Thumbnail.ThumbnailPath)
                };
                imageHost.Child = image;
            }
            else
            {
                imageHost.Child = new TextBlock
                {
                    Text = "▧\n无预览",
                    FontSize = 15,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = new SolidColorBrush(Color.FromRgb(140, 148, 160))
                };
            }

            stack.Children.Add(new TextBlock
            {
                Text = material.Name,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                Margin = new Thickness(12, 9, 12, 2),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            stack.Children.Add(new TextBlock
            {
                Text = material.MaterialType + " · " + material.Entries.Count + " 张贴图",
                Margin = new Thickness(12, 0, 12, 11),
                Foreground = new SolidColorBrush(Color.FromRgb(178, 186, 198)),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            border.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ClickCount >= 2)
                {
                    SelectMaterial(material);
                    ShowChannelWindow(material);
                    e.Handled = true;
                }
            };
            border.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 1)
                {
                    SelectMaterial(material);
                }
            };
            border.MouseEnter += delegate
            {
                AnimateScale(border, 1.035, 170);
                border.BorderBrush = new SolidColorBrush(Color.FromRgb(125, 168, 255));
                Panel.SetZIndex(border, 10);
            };
            border.MouseLeave += delegate
            {
                AnimateScale(border, 1.0, 150);
                ApplyCardSelectionStyle(border, IsSelectedMaterial(material));
                Panel.SetZIndex(border, 0);
            };
            border.ContextMenu = BuildContextMenu(material);
            return border;
        }

        private ContextMenu BuildContextMenu(MaterialRecord material)
        {
            var menu = new ContextMenu();
            menu.Items.Add(MenuItem("打开原图", delegate { SelectMaterial(material); OpenOriginal(); }));
            menu.Items.Add(MenuItem("打开材质文件夹", delegate { OpenPath(material.FolderAbsolute); }));
            menu.Items.Add(MenuItem("复制材质路径", delegate { Clipboard.SetText(material.FolderAbsolute); }));
            return menu;
        }

        private void SelectMaterial(MaterialRecord material)
        {
            _selectedMaterial = material;
            UpdateDetails(material);
            UpdateCardSelectionStyles();
        }

        private bool IsSelectedMaterial(MaterialRecord material)
        {
            return material != null &&
                   _selectedMaterial != null &&
                   string.Equals(material.Id, _selectedMaterial.Id, StringComparison.OrdinalIgnoreCase);
        }

        private void UpdateCardSelectionStyles()
        {
            if (_cardPanel == null)
            {
                return;
            }

            foreach (UIElement child in _cardPanel.Children)
            {
                var border = child as Border;
                if (border == null)
                {
                    continue;
                }

                var selected = _selectedMaterial != null &&
                               string.Equals(border.Tag as string, _selectedMaterial.Id, StringComparison.OrdinalIgnoreCase);
                ApplyCardSelectionStyle(border, selected);
            }
        }

        private static void ApplyCardSelectionStyle(Border border, bool selected)
        {
            border.BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(125, 168, 255)) : new SolidColorBrush(Color.FromRgb(61, 68, 80));
            border.BorderThickness = new Thickness(selected ? 2 : 1);
        }

        private static void AnimateScale(UIElement element, double scale, int milliseconds)
        {
            var transform = element.RenderTransform as ScaleTransform;
            if (transform == null)
            {
                transform = new ScaleTransform(1, 1);
                element.RenderTransform = transform;
            }

            var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
            var animation = new DoubleAnimation
            {
                To = scale,
                Duration = TimeSpan.FromMilliseconds(milliseconds),
                EasingFunction = easing
            };
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
        }

        internal static void AttachAcceleratedMouseWheel(ScrollViewer scrollViewer)
        {
            scrollViewer.PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e)
            {
                var target = scrollViewer.VerticalOffset - e.Delta * 1.1;
                target = Math.Max(0, Math.Min(scrollViewer.ScrollableHeight, target));
                AnimateScrollTo(scrollViewer, target);
                e.Handled = true;
            };
        }

        private static void AnimateScrollTo(ScrollViewer scrollViewer, double targetOffset)
        {
            var animation = new DoubleAnimation
            {
                To = targetOffset,
                Duration = TimeSpan.FromMilliseconds(145),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            scrollViewer.BeginAnimation(ScrollViewerBehavior.VerticalOffsetProperty, animation, HandoffBehavior.Compose);
        }

        private void UpdateDetails(MaterialRecord material)
        {
            if (_detailsPanel == null)
            {
                return;
            }

            _detailsPanel.Children.Clear();
            _detailsPanel.Children.Add(BuildSelectedMaterialHeader(material));
            if (material == null)
            {
                _detailsPanel.Children.Add(new TextBlock
                {
                    Text = "尚未选择材质。",
                    Foreground = new SolidColorBrush(Color.FromRgb(166, 173, 184)),
                    Margin = new Thickness(0, 8, 0, 0)
                });
                return;
            }

            _detailsPanel.Children.Add(new TextBlock { Text = material.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            _detailsPanel.Children.Add(new TextBlock { Text = "材质标签", Foreground = new SolidColorBrush(Color.FromRgb(184, 193, 207)), Margin = new Thickness(0, 8, 0, 6) });
            _detailsPanel.Children.Add(BuildMaterialTypeDropdown(material));

            foreach (var entry in material.Entries.OrderBy(e => e.Channel))
            {
                var row = new TextBlock
                {
                    Text = entry.Label + " · " + entry.Name,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = new SolidColorBrush(Color.FromRgb(218, 224, 233)),
                    Margin = new Thickness(0, 2, 0, 2),
                    Cursor = Cursors.Hand
                };
                var captured = entry;
                row.MouseLeftButtonUp += delegate { OpenPath(captured.AbsolutePath); };
                _detailsPanel.Children.Add(row);
            }

            var actions = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 10, 0, 0) };
            actions.Children.Add(Button("查看通道图", delegate { ShowChannelWindow(material); }, 248));
            actions.Children.Add(Button("打开原图", OpenOriginal, 248));
            actions.Children.Add(Button("打开文件夹", delegate { OpenPath(material.FolderAbsolute); }, 248));
            actions.Children.Add(Button("复制路径", delegate { Clipboard.SetText(material.FolderAbsolute); }, 248));
            _detailsPanel.Children.Add(actions);
        }

        private UIElement BuildSelectedMaterialHeader(MaterialRecord material)
        {
            var header = new DockPanel
            {
                LastChildFill = true,
                Margin = new Thickness(0, 0, 0, 4)
            };

            if (material != null)
            {
                var renameButton = SmallInlineButton("重命名", delegate { ShowRenameEditor(material); });
                DockPanel.SetDock(renameButton, Dock.Right);
                header.Children.Add(renameButton);
            }

            header.Children.Add(Label("选中材质"));
            return header;
        }

        private void ShowRenameEditor(MaterialRecord material)
        {
            if (_detailsPanel == null || material == null)
            {
                return;
            }

            _detailsPanel.Children.Clear();
            _detailsPanel.Children.Add(BuildSelectedMaterialHeader(null));
            _detailsPanel.Children.Add(new TextBlock
            {
                Text = "新文件夹名称",
                Foreground = new SolidColorBrush(Color.FromRgb(184, 193, 207)),
                Margin = new Thickness(0, 8, 0, 6)
            });

            var box = new TextBox
            {
                Text = material.Name,
                Height = 34,
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 0, 10)
            };
            box.SelectAll();
            box.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    CommitRenameMaterial(material, box.Text);
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    UpdateDetails(material);
                    e.Handled = true;
                }
            };
            _detailsPanel.Children.Add(box);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            actions.Children.Add(SmallInlineButton("确认", delegate { CommitRenameMaterial(material, box.Text); }));
            actions.Children.Add(SmallInlineButton("取消", delegate { UpdateDetails(material); }));
            _detailsPanel.Children.Add(actions);
            box.Focus();
        }

        private void CommitRenameMaterial(MaterialRecord material, string requestedName)
        {
            if (material == null)
            {
                return;
            }

            var newName = (requestedName ?? "").Trim();
            if (string.IsNullOrWhiteSpace(newName))
            {
                SetStatus("材质名称不能为空。", _progressBar == null ? 0 : _progressBar.Value);
                return;
            }

            foreach (var c in Path.GetInvalidFileNameChars())
            {
                if (newName.IndexOf(c) >= 0)
                {
                    SetStatus("材质名称包含不能用于文件夹名的字符。", _progressBar == null ? 0 : _progressBar.Value);
                    return;
                }
            }

            if (string.Equals(newName, material.Name, StringComparison.Ordinal))
            {
                UpdateDetails(material);
                return;
            }

            var parent = Path.GetDirectoryName(material.FolderAbsolute);
            if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(material.FolderAbsolute))
            {
                SetStatus("原材质文件夹不存在，无法重命名。", _progressBar == null ? 0 : _progressBar.Value);
                return;
            }

            var target = Path.Combine(parent, newName);
            if (Directory.Exists(target) || File.Exists(target))
            {
                SetStatus("目标名称已存在，请换一个名字。", _progressBar == null ? 0 : _progressBar.Value);
                return;
            }

            var oldId = material.Id;
            var oldManualKey = ManualTypeKey(material);
            string manualType;
            var hadManualType = _manualMaterialTypes.TryGetValue(oldManualKey, out manualType);

            try
            {
                Directory.Move(material.FolderAbsolute, target);
                var renamed = _scanner.ScanMaterial(_rootPath, target);
                if (renamed == null)
                {
                    SetStatus("文件夹已重命名，但新材质没有可识别的颜色贴图。", _progressBar == null ? 0 : _progressBar.Value);
                    _materials.RemoveAll(m => string.Equals(m.Id, oldId, StringComparison.OrdinalIgnoreCase));
                    _selectedMaterial = null;
                    RenderMaterials();
                    UpdateDetails(null);
                    SaveCachedLibrary();
                    return;
                }

                if (hadManualType)
                {
                    _manualMaterialTypes.Remove(oldManualKey);
                    _manualMaterialTypes[NormalizePath(_rootPath) + "|" + renamed.RelativePath] = manualType;
                    SaveManualMaterialTypes();
                }

                ApplyManualMaterialType(renamed);
                _materials.RemoveAll(m => string.Equals(m.Id, oldId, StringComparison.OrdinalIgnoreCase));
                _materials.Add(renamed);
                _selectedMaterial = renamed;
                RenderMaterials();
                UpdateDetails(renamed);
                SaveCachedLibrary();
                SetStatus("已重命名材质：" + renamed.Name, _progressBar == null ? 0 : _progressBar.Value);
            }
            catch (Exception ex)
            {
                SetStatus("重命名失败：" + ex.Message, _progressBar == null ? 0 : _progressBar.Value);
            }
        }

        private UIElement BuildMaterialTypeDropdown(MaterialRecord material)
        {
            var combo = Combo(_materialTypes.Skip(1).ToArray());
            combo.Width = 248;
            combo.Margin = new Thickness(0, 0, 0, 10);
            combo.SelectedItem = _materialTypes.Skip(1).FirstOrDefault(t => string.Equals(t, material.MaterialType, StringComparison.OrdinalIgnoreCase)) ?? "其他";
            combo.SelectionChanged += delegate
            {
                var selectedType = SelectedText(combo);
                if (string.IsNullOrWhiteSpace(selectedType) || string.Equals(material.MaterialType, selectedType, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                material.MaterialType = selectedType;
                _manualMaterialTypes[ManualTypeKey(material)] = selectedType;
                SaveManualMaterialTypes();
                RenderMaterials();
                SaveCachedLibrary();
                SetStatus("已将 " + material.Name + " 标记为 " + selectedType + "。", _progressBar == null ? 0 : _progressBar.Value);
            };
            return combo;
        }

        private void ApplyManualMaterialType(MaterialRecord material)
        {
            if (material == null)
            {
                return;
            }

            string manualType;
            if (_manualMaterialTypes.TryGetValue(ManualTypeKey(material), out manualType))
            {
                material.MaterialType = manualType;
            }
        }

        private string ManualTypeKey(MaterialRecord material)
        {
            return NormalizePath(_rootPath) + "|" + material.RelativePath;
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? ""
                : path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToLowerInvariant();
        }

        private void LoadManualMaterialTypes()
        {
            _manualMaterialTypes.Clear();
            if (!File.Exists(_materialTypeStorePath))
            {
                return;
            }

            foreach (var line in File.ReadAllLines(_materialTypeStorePath))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                var parts = line.Split(new[] { '\t' }, 2);
                if (parts.Length != 2)
                {
                    continue;
                }

                _manualMaterialTypes[Uri.UnescapeDataString(parts[0])] = Uri.UnescapeDataString(parts[1]);
            }
        }

        private void SaveManualMaterialTypes()
        {
            var folder = Path.GetDirectoryName(_materialTypeStorePath);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var lines = _manualMaterialTypes
                .OrderBy(p => p.Key)
                .Select(p => Uri.EscapeDataString(p.Key) + "\t" + Uri.EscapeDataString(p.Value))
                .ToArray();
            File.WriteAllLines(_materialTypeStorePath, lines);
        }

        private void RenderTypeChips()
        {
            if (_typePanel == null)
            {
                return;
            }

            foreach (Button button in _typePanel.Children)
            {
                var selected = string.Equals((string)button.Content, _selectedType, StringComparison.OrdinalIgnoreCase);
                button.Background = selected ? new SolidColorBrush(Color.FromRgb(59, 130, 246)) : new SolidColorBrush(Color.FromRgb(50, 55, 65));
            }
        }

        private void ChooseImportFiles()
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.tga;*.exr|All files|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                ImportFiles(dialog.FileNames);
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            ImportFiles((string[])e.Data.GetData(DataFormats.FileDrop));
        }

        private void ImportFiles(string[] files)
        {
            try
            {
                var imported = _importService.ImportFiles(_rootPath, files);
                SetStatus("已导入 " + imported + " 个贴图，正在刷新。", 0);
                StartScan();
            }
            catch (Exception ex)
            {
                SetStatus(ex.Message, 0);
            }
        }

        private void OpenOriginal()
        {
            if (_selectedMaterial == null)
            {
                return;
            }

            var texture = _selectedMaterial.Thumbnail ?? _selectedMaterial.Entries.FirstOrDefault();
            if (texture != null)
            {
                OpenPath(texture.AbsolutePath);
            }
        }

        private static void OpenPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
            {
                return;
            }

            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }

        private void SetStatus(string message, double progress)
        {
            if (_statusText != null)
            {
                _statusText.Text = message;
            }
            if (_progressBar != null)
            {
                _progressBar.Value = Math.Max(0, Math.Min(100, progress));
            }
        }

        private void ShowChannelWindow(MaterialRecord material)
        {
            if (material == null)
            {
                return;
            }

            var window = new ChannelWindow(material);
            window.Owner = this;
            window.Show();
        }

        private void ApplyControlStyles()
        {
            Resources[typeof(Button)] = CreateButtonStyle();
            Resources[typeof(TextBox)] = CreateTextBoxStyle();
            Resources[typeof(ComboBox)] = CreateComboBoxStyle();
            Resources[typeof(ComboBoxItem)] = CreateComboBoxItemStyle();
            Resources[typeof(Thumb)] = CreateThumbStyle();
            Resources[typeof(ScrollBar)] = CreateScrollBarStyle();
        }

        private int ThumbSize()
        {
            if (_thumbSize == "小") return 168;
            if (_thumbSize == "大") return 252;
            return 210;
        }

        private static bool Contains(string value, string search)
        {
            return value != null && value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int MissingCommonCount(MaterialRecord material)
        {
            var count = 0;
            if (!material.HasBaseColor) count++;
            if (!material.HasNormal) count++;
            if (!material.HasRoughness) count++;
            return count;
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

        private static ComboBox Combo(params string[] items)
        {
            var combo = new ComboBox
            {
                Height = 34,
                Width = 156,
                Margin = new Thickness(0, 0, 8, 0)
            };
            foreach (var item in items)
            {
                combo.Items.Add(item);
            }
            combo.SelectedIndex = 0;
            return combo;
        }

        private static TextBlock Label(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            };
        }

        private static Separator Separator()
        {
            return new Separator
            {
                Margin = new Thickness(0, 16, 0, 16),
                Background = new SolidColorBrush(Color.FromRgb(64, 70, 82))
            };
        }

        private static Border SectionCard(UIElement content)
        {
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(32, 36, 45)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(48, 55, 68)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12),
                Child = content
            };
        }

        private static Button Button(string text, Action action, double width)
        {
            var button = new Button
            {
                Content = text,
                Width = width,
                Height = 30,
                Margin = new Thickness(0, 0, 8, 8)
            };
            button.Click += delegate { action(); };
            return button;
        }

        private static Button IconButton(string glyph, string tooltip, Action action)
        {
            return IconButton(glyph, tooltip, action, 80, 38);
        }

        private static Button IconButton(string glyph, string tooltip, Action action, double width, double height)
        {
            var button = new Button
            {
                Content = glyph,
                ToolTip = tooltip,
                Width = width,
                Height = height,
                FontSize = 18,
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(0)
            };
            button.Click += delegate { action(); };
            return button;
        }

        private static Button SmallInlineButton(string text, Action action)
        {
            var button = new Button
            {
                Content = text,
                Height = 26,
                MinWidth = 58,
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(10, 2, 10, 2),
                FontSize = 12
            };
            button.Click += delegate { action(); };
            return button;
        }

        private Button ThumbSizeButton(string size, string tooltip, double blockSize)
        {
            var button = new Button
            {
                Content = BuildThumbSizeIcon(blockSize),
                Tag = size,
                ToolTip = tooltip,
                Width = 34,
                Height = 28,
                Padding = new Thickness(0),
                Margin = new Thickness(_thumbSizeButtons.Count == 0 ? 0 : 3, 0, 0, 0),
                BorderThickness = new Thickness(0)
            };
            button.Click += delegate
            {
                _thumbSize = size;
                RenderThumbSizeButtons();
                RenderMaterials();
            };
            _thumbSizeButtons.Add(button);
            return button;
        }

        private static Grid BuildThumbSizeIcon(double blockSize)
        {
            var grid = new Grid
            {
                Width = 18,
                Height = 18,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var positions = new[]
            {
                new Point(0, 0),
                new Point(10, 0),
                new Point(0, 10),
                new Point(10, 10)
            };

            foreach (var point in positions)
            {
                var rectangle = new System.Windows.Shapes.Rectangle
                {
                    Width = blockSize,
                    Height = blockSize,
                    RadiusX = 2,
                    RadiusY = 2,
                    Fill = new SolidColorBrush(Color.FromRgb(224, 231, 242)),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(point.X, point.Y, 0, 0)
                };
                grid.Children.Add(rectangle);
            }

            return grid;
        }

        private void RenderThumbSizeButtons()
        {
            foreach (var button in _thumbSizeButtons)
            {
                var selected = string.Equals((string)button.Tag, _thumbSize, StringComparison.OrdinalIgnoreCase);
                button.Background = selected ? new SolidColorBrush(Color.FromRgb(232, 238, 248)) : Brushes.Transparent;
                button.BorderBrush = Brushes.Transparent;

                var icon = button.Content as Grid;
                if (icon != null)
                {
                    foreach (UIElement child in icon.Children)
                    {
                        var rectangle = child as System.Windows.Shapes.Rectangle;
                        if (rectangle != null)
                        {
                            rectangle.Fill = selected
                                ? new SolidColorBrush(Color.FromRgb(43, 49, 61))
                                : new SolidColorBrush(Color.FromRgb(200, 208, 222));
                        }
                    }
                }
            }
        }

        private static Button SmallStatusButton(string text, Action action)
        {
            var button = new Button
            {
                Content = text,
                Height = 26,
                MinWidth = 72,
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(10, 2, 10, 2)
            };
            button.Click += delegate { action(); };
            return button;
        }

        private static Button Chip(string text)
        {
            return new Button
            {
                Content = text,
                Height = 26,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 6),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Color.FromRgb(50, 55, 65))
            };
        }

        private static MenuItem MenuItem(string text, Action action)
        {
            var item = new MenuItem { Header = text };
            item.Click += delegate { action(); };
            return item;
        }

        private static string SelectedText(ComboBox combo)
        {
            return combo == null || combo.SelectedItem == null ? "" : combo.SelectedItem.ToString();
        }

        private static Style CreateButtonStyle()
        {
            var style = new Style(typeof(Button));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(55, 63, 77))));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(77, 88, 106))));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 4, 12, 4)));

            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(presenter);
            template.VisualTree = border;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style CreateTextBoxStyle()
        {
            var style = new Style(typeof(TextBox));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(38, 43, 53))));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(70, 80, 98))));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));

            var template = new ControlTemplate(typeof(TextBox));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            var scrollViewer = new FrameworkElementFactory(typeof(ScrollViewer));
            scrollViewer.Name = "PART_ContentHost";
            scrollViewer.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 10, 0));
            border.AppendChild(scrollViewer);
            template.VisualTree = border;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style CreateComboBoxStyle()
        {
            var style = new Style(typeof(ComboBox));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(38, 43, 53))));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(70, 80, 98))));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));

            var template = new ControlTemplate(typeof(ComboBox));
            var root = new FrameworkElementFactory(typeof(Grid));

            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            root.AppendChild(border);

            var selected = new FrameworkElementFactory(typeof(ContentPresenter));
            selected.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ComboBox.SelectionBoxItemProperty));
            selected.SetValue(ContentPresenter.MarginProperty, new Thickness(12, 0, 32, 0));
            selected.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            selected.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            root.AppendChild(selected);

            var arrow = new FrameworkElementFactory(typeof(TextBlock));
            arrow.SetValue(TextBlock.TextProperty, "⌄");
            arrow.SetValue(TextBlock.FontSizeProperty, 15.0);
            arrow.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromRgb(190, 198, 210)));
            arrow.SetValue(TextBlock.MarginProperty, new Thickness(0, 0, 12, 2));
            arrow.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            arrow.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            root.AppendChild(arrow);

            var toggle = new FrameworkElementFactory(typeof(ToggleButton));
            toggle.SetValue(Control.BackgroundProperty, Brushes.Transparent);
            toggle.SetValue(Control.BorderThicknessProperty, new Thickness(0));
            toggle.SetValue(UIElement.FocusableProperty, false);
            toggle.SetValue(UIElement.OpacityProperty, 0.0);
            toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding("IsDropDownOpen")
            {
                RelativeSource = RelativeSource.TemplatedParent,
                Mode = BindingMode.TwoWay
            });
            root.AppendChild(toggle);

            var popup = new FrameworkElementFactory(typeof(Popup));
            popup.Name = "PART_Popup";
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);
            popup.SetBinding(Popup.IsOpenProperty, new Binding("IsDropDownOpen")
            {
                RelativeSource = RelativeSource.TemplatedParent
            });

            var popupBorder = new FrameworkElementFactory(typeof(Border));
            popupBorder.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(34, 38, 47)));
            popupBorder.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(70, 80, 98)));
            popupBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            popupBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            popupBorder.SetValue(FrameworkElement.MinWidthProperty, new Binding("ActualWidth")
            {
                RelativeSource = RelativeSource.TemplatedParent
            });

            var scroll = new FrameworkElementFactory(typeof(ScrollViewer));
            scroll.SetValue(ScrollViewer.CanContentScrollProperty, true);
            scroll.SetValue(FrameworkElement.MarginProperty, new Thickness(4));
            var items = new FrameworkElementFactory(typeof(ItemsPresenter));
            scroll.AppendChild(items);
            popupBorder.AppendChild(scroll);
            popup.AppendChild(popupBorder);
            root.AppendChild(popup);

            template.VisualTree = root;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        private static Style CreateComboBoxItemStyle()
        {
            var style = new Style(typeof(ComboBoxItem));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 6, 10, 6)));
            return style;
        }

        private static Style CreateThumbStyle()
        {
            var style = new Style(typeof(Thumb));
            var template = new ControlTemplate(typeof(Thumb));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(83, 96, 118)));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            border.SetValue(Border.MarginProperty, new Thickness(2));
            template.VisualTree = border;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return style;
        }

        internal static Style CreateScrollBarStyle()
        {
            var style = new Style(typeof(ScrollBar));
            style.Setters.Add(new Setter(Control.WidthProperty, 12.0));
            style.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(25, 28, 34))));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.TemplateProperty, CreateScrollBarTemplate()));
            return style;
        }

        private static ControlTemplate CreateScrollBarTemplate()
        {
            const string xaml =
                "<ControlTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"{x:Type ScrollBar}\">" +
                "<Grid Background=\"Transparent\" SnapsToDevicePixels=\"True\">" +
                "<Border x:Name=\"TrackBackground\" Width=\"10\" Margin=\"1,4\" HorizontalAlignment=\"Center\" Background=\"#1C2027\" CornerRadius=\"6\"/>" +
                "<Track x:Name=\"PART_Track\" Orientation=\"{TemplateBinding Orientation}\" Minimum=\"{TemplateBinding Minimum}\" Maximum=\"{TemplateBinding Maximum}\" Value=\"{Binding Value, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}\" ViewportSize=\"{TemplateBinding ViewportSize}\" IsDirectionReversed=\"True\">" +
                "<Track.DecreaseRepeatButton><RepeatButton Command=\"{x:Static ScrollBar.PageUpCommand}\" Opacity=\"0\" Focusable=\"False\"/></Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton><RepeatButton Command=\"{x:Static ScrollBar.PageDownCommand}\" Opacity=\"0\" Focusable=\"False\"/></Track.IncreaseRepeatButton>" +
                "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType=\"{x:Type Thumb}\"><Border Margin=\"1\" Background=\"#5B6980\" BorderBrush=\"#7586A2\" BorderThickness=\"1\" CornerRadius=\"6\"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
                "</Track>" +
                "</Grid>" +
                "<ControlTemplate.Triggers>" +
                "<Trigger Property=\"Orientation\" Value=\"Horizontal\"><Setter Property=\"Height\" Value=\"12\"/><Setter Property=\"Width\" Value=\"Auto\"/><Setter TargetName=\"TrackBackground\" Property=\"Height\" Value=\"10\"/><Setter TargetName=\"TrackBackground\" Property=\"Width\" Value=\"Auto\"/><Setter TargetName=\"TrackBackground\" Property=\"Margin\" Value=\"4,1\"/></Trigger>" +
                "</ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            return (ControlTemplate)XamlReader.Parse(xaml);
        }

        private void UpdateFailureButton()
        {
            if (_failureButton != null)
            {
                _failureButton.Content = "失败项 " + _scanner.Failures.Count;
            }
        }

        private void ShowFailures()
        {
            var window = new FailureWindow(_scanner.Failures);
            window.Owner = this;
            window.Show();
        }
    }
}
