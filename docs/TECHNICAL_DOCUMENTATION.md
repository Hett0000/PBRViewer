# PBR 材质库技术文档

文档日期：2026-05-10

## 1. 项目概述

PBR 材质库是一个原生 Windows 桌面式材质资产管理软件，用于浏览、搜索、分类、检查和整理本地 PBR 贴图资源。产品体验参考 Adobe Bridge，但采用更简洁的两栏布局：左侧集中放置材质库选择、材质类型、选中材质和文件操作，中间为高性能缩略图网格，底部显示扫描、缓存和失败任务状态。

本版本不再使用本地 HTTP 服务、浏览器页面或 Microsoft Edge App 模式作为主界面。技术路线调整为 WPF/.NET 原生桌面应用，以获得更稳定的桌面交互、更好的大列表虚拟化能力、更清晰的本地文件访问模型和更接近专业资产浏览器的用户体验。

核心目标：

- 快速浏览材质库，第一阶段只为包含 `_basecolor` / `_base_color` 贴图的材质生成主界面缩略图。
- 点击或选中材质后查看同一材质文件夹内的全部 PBR 通道图。
- 支持通道检查、材质类型自动识别、搜索、筛选和排序。
- 左击主界面材质卡片可打开通道图窗口，通道图可拖拽到其他软件使用。
- 通道图窗口根据通道数量自适应尺寸，并使用 `CenterOwner` 居中在主窗口上方。
- 支持拖拽未整理贴图，自动创建材质文件夹并导入。
- 支持 4K 贴图，通过后台缩略图缓存降低内存压力。
- 支持扫描取消、失败列表、缓存清理和本地元数据保存。
- 支持便携版单文件 EXE 和安装包版两种交付形态。

## 2. 技术路线

默认技术栈：

- UI 框架：WPF
- 架构模式：MVVM
- 运行平台：Windows 10/11
- 运行时：.NET LTS 版本，建议以项目实际安装 SDK 为准
- 图像处理：通过可替换的图片解码与缩略图服务封装
- 元数据存储：本地 JSON 或轻量索引文件
- 发布形态：便携版 EXE + 安装包版

不再使用：

- `index.html`
- `styles.css`
- `app.js`
- `server.mjs`
- 本地 HTTP API
- Edge App 模式窗口
- 浏览器 `localStorage`

## 3. 推荐工程结构

```text
PBRMaterialLibrary/
  src/
    PBRMaterialLibrary.App/
      App.xaml
      MainWindow.xaml
      Views/
      ViewModels/
      Commands/
      Resources/

    PBRMaterialLibrary.Core/
      Models/
      Services/
      Rules/
      Search/

    PBRMaterialLibrary.Infrastructure/
      FileSystem/
      Imaging/
      Metadata/
      Caching/
      Packaging/

  tests/
    PBRMaterialLibrary.Tests/

  docs/
    PRODUCT_DOCUMENT.md
    TECHNICAL_DOCUMENTATION.md
    LAYOUT_WIREFRAME.md
```

职责划分：

- `App`：WPF 启动、窗口、视图、ViewModel、命令绑定、资源样式。
- `Core`：材质模型、通道识别、材质类型识别、搜索筛选、业务规则。
- `Infrastructure`：文件系统访问、图片解码、缩略图缓存、元数据读写、发布脚本。
- `Tests`：扫描、导入、通道识别、缓存、元数据和路径安全测试。

## 4. 总体架构

```mermaid
flowchart LR
  A["WPF App Shell"] --> B["MVVM ViewModels"]
  B --> C["Application Services"]
  C --> D["Material Scanner"]
  C --> E["Thumbnail Cache"]
  C --> F["Metadata Store"]
  C --> G["Import Service"]
  D --> H["Material Library Folders"]
  E --> I["%LOCALAPPDATA% ImageCache"]
  F --> J["%LOCALAPPDATA% Metadata"]
```

主要分层：

- Presentation：WPF Views、Styles、Controls、Commands。
- ViewModels：主窗口状态、网格状态、左侧详情状态、任务进度。
- Application Services：扫描、导入、缓存、搜索、文件操作、元数据。
- Core Rules：通道识别、材质类型识别、完整性判断。
- Infrastructure：文件系统、图片处理、本地配置和发布。

## 5. 主界面结构

主窗口采用 Adobe Bridge 式布局：

- 左侧工作栏：材质库选择、材质类型筛选、选中材质详情、文件操作、导入入口；不显示完整材质库地址。
- 顶部工具栏：搜索框、通道完整性筛选、排序、缩略图大小；控件统一使用深色圆角模板。
- 左侧材质库操作：选择材质库和重新扫描使用图标按钮。
- 选择材质库使用自定义目录窗口，支持直接输入路径和浏览选择。
- 主滚动区域使用与深色界面一致的滚动条样式。
- 中央缩略图网格：高性能虚拟化材质卡片。
- 底部状态栏：扫描进度、缓存任务、失败数量、取消按钮。

UI 关键要求：

- 缩略图网格必须启用虚拟化。
- 图片解码不得阻塞 UI 线程。
- 扫描中应能继续浏览已加载结果。
- 大量卡片滚动时不应触发明显布局抖动。
- 卡片缩略图区域使用固定比例，避免图片加载前后改变卡片高度。

## 6. 核心 ViewModel

### 6.1 `ShellViewModel`

负责：

- 当前材质库路径。
- 主窗口布局状态。
- 当前选中材质。
- 全局搜索关键字。
- 全局任务状态。
- 启动扫描、取消扫描、刷新库。

### 6.2 `MaterialGridViewModel`

负责：

- 材质列表。
- 搜索、筛选、排序。
- 缩略图大小。
- 多选状态。
- 当前可见范围内的缩略图加载请求。

### 6.3 `MaterialDetailsViewModel`

负责：

- 当前材质的完整通道列表。
- 通道缺失状态。
- 手动材质分类。
- 打开原图、打开文件夹、复制路径命令。

### 6.4 `ScanTaskViewModel`

负责：

- 扫描阶段。
- 已扫描材质数量。
- 失败项数量。
- 当前任务消息。
- 取消状态。
- 失败项列表入口。

## 7. 核心服务接口

### 7.1 `IMaterialScanner`

用途：

- 扫描材质根目录。
- 将一级文件夹聚合为材质。
- 第一阶段优先返回 basecolor 缩略图所需信息。
- 第二阶段在后台补齐完整通道、文件大小、尺寸和预览缓存。
- 支持进度回调和取消。

建议接口：

```csharp
public interface IMaterialScanner
{
    IAsyncEnumerable<ScanUpdate> ScanAsync(
        string rootPath,
        ScanOptions options,
        CancellationToken cancellationToken);
}
```

### 7.2 `IChannelDetector`

用途：

- 根据文件名、路径和通道规则识别贴图通道。
- 返回规范通道名和用户可读标签。
- 避免前后端规则不一致。

建议支持通道：

- `basecolor` / `base_color` / `albedo` / `diffuse` / `color`
- `normal` / `nrm` / `nor`
- `roughness` / `rough`
- `metallic` / `metalness` / `metal`
- `ao` / `ambient_occlusion` / `occlusion`
- `height` / `displacement` / `bump`
- `opacity` / `alpha`
- `emissive` / `emission`
- `gloss`
- `specular`

### 7.3 `IThumbnailCache`

用途：

- 为主网格生成轻量缩略图。
- 为材质详情和预览窗口生成较大预览图。
- 按路径、文件大小、修改时间和目标尺寸生成缓存键。
- 支持缓存命中、失效和清理。

建议尺寸：

```text
Grid thumbnail: max 512px
Detail preview: max 1536px
```

缓存目录：

```text
%LOCALAPPDATA%\PBRMaterialLibrary\ImageCache
```

### 7.4 `IMetadataStore`

用途：

- 保存手动材质类型。
- 保存当前材质库和库历史。
- 保存 UI 偏好。
- 保存通道命名规则。
- 支持导入和导出。

建议目录：

```text
%LOCALAPPDATA%\PBRMaterialLibrary\Metadata
```

### 7.5 `IImportService`

用途：

- 接收拖拽文件。
- 判断图片文件类型。
- 根据文件名推断材质名。
- 创建材质文件夹。
- 复制贴图到目标文件夹。
- 无通道后缀时补 `_basecolor`。
- 处理同名冲突。
- 返回导入结果和失败原因。

导入示例：

```text
oak_floor_basecolor.png -> oak_floor/oak_floor_basecolor.png
oak_floor_normal.png    -> oak_floor/oak_floor_normal.png
loose_marble.png        -> loose_marble/loose_marble_basecolor.png
```

### 7.6 `IFileOperationService`

用途：

- 打开原图。
- 打开所在文件夹。
- 复制材质文件夹路径。
- 校验路径是否仍然存在。

## 8. 数据模型

### 8.1 `MaterialRecord`

```json
{
  "id": "marble_white",
  "name": "marble_white",
  "folderAbsolute": "D:\\Assets\\PBR\\marble_white",
  "relativePath": "marble_white",
  "type": "石材",
  "tags": ["interior", "polished"],
  "channelSummary": {
    "hasBaseColor": true,
    "hasNormal": true,
    "hasRoughness": true,
    "hasMetallic": false,
    "missingCommonChannels": ["metallic"]
  },
  "thumbnailCacheKey": "..."
}
```

### 8.2 `TextureAsset`

```json
{
  "name": "marble_white_basecolor.png",
  "absolutePath": "D:\\Assets\\PBR\\marble_white\\marble_white_basecolor.png",
  "relativePath": "marble_white\\marble_white_basecolor.png",
  "channel": "basecolor",
  "label": "Base Color",
  "width": 4096,
  "height": 4096,
  "fileSize": 33554432,
  "modifiedAt": "2026-05-10T10:00:00",
  "thumbnailCacheKey": "...",
  "previewCacheKey": "..."
}
```

### 8.3 `LibraryIndex`

```json
{
  "rootPath": "D:\\Assets\\PBR",
  "indexedAt": "2026-05-10T10:00:00",
  "materialCount": 1000,
  "textureCount": 5800,
  "materials": []
}
```

### 8.4 `ScanFailure`

```json
{
  "path": "D:\\Assets\\PBR\\broken\\bad_texture.tga",
  "reason": "Unsupported image format or decode failure",
  "stage": "ThumbnailGeneration"
}
```

## 9. 扫描流程

当前扫描规则：

- 只扫描材质根目录下的一级文件夹。
- 每个一级文件夹代表一个材质。
- 首版不递归扫描材质文件夹下的子文件夹。
- 第一阶段每个材质只识别 `_basecolor` / `_base_color` 贴图；没有此类贴图的文件夹不进入主界面。
- 第二阶段后台补齐全部通道、图片尺寸、文件大小和预览缓存。
- 扫描过程支持取消。
- 单个材质或单张图片失败不应中断整体扫描。

推荐流程：

```mermaid
flowchart TD
  A["Start Scan"] --> B["Validate Root Path"]
  B --> C["Enumerate First-Level Directories"]
  C --> D["Build Base Material Records"]
  D --> E["Generate One 512px Thumbnail Per Material"]
  E --> F["Emit Initial Grid Items"]
  F --> G["Queue Background Channel Detail Jobs"]
  G --> H["Generate Channel Previews"]
  H --> I["Update Material Records Incrementally"]
  I --> J["Show Completed State"]
```

## 10. 通道完整性规则

建议将以下通道视为 common PBR 通道：

- basecolor
- normal
- roughness

可选通道：

- metallic
- ao
- height
- opacity
- emissive
- gloss
- specular

筛选状态：

- 全部材质。
- 常用通道齐全。
- 缺少常用通道。
- 无 basecolor。
- 有无法识别通道。
- 有失败贴图。

## 11. 性能策略

必须采用：

- UI 虚拟化缩略图网格。
- 后台扫描任务。
- 后台缩略图生成队列。
- 缩略图和预览图缓存。
- 可取消扫描。
- 失败项收集。
- 图片懒加载。
- 可见区域优先加载。

避免：

- UI 线程直接扫描大目录。
- UI 线程直接解码 4K 原图。
- 一次性创建所有材质卡片图片对象。
- 无限增长的图片缓存。
- 每次启动都完整重扫所有图片尺寸。

缓存策略：

- 缓存键包含文件路径、文件大小、修改时间、目标尺寸。
- 源文件变化后缓存自动失效。
- 缓存目录设置体积上限。
- 提供手动清理缓存入口。

## 12. 图片格式策略

MVP 优先支持：

- PNG
- JPG / JPEG
- WebP
- TIF / TIFF

增强支持：

- TGA
- EXR
- HDR

图片解码应通过 `IImageDecoder` 或等价抽象封装，避免业务逻辑直接依赖某个具体库。遇到不支持或损坏的图片时，应记录失败项并继续扫描。

## 13. 元数据策略

不再使用浏览器 `localStorage`。用户数据保存在本地应用数据目录。

建议目录：

```text
%LOCALAPPDATA%\PBRMaterialLibrary
  Metadata/
  ImageCache/
  Logs/
```

建议保存内容：

- 最近打开的材质库。
- 手动材质分类。
- 通道命名规则。
- UI 偏好。
- 库索引缓存。
- 失败扫描日志。

关键要求：

- 元数据写入应使用安全写入策略，避免中途崩溃损坏文件。
- 手动分类优先于自动识别。
- 后续应支持导入和导出元数据。

## 14. 文件操作安全

要求：

- 导入默认只复制，不删除源文件。
- 目标同名文件不得静默覆盖。
- 打开文件和打开文件夹前检查路径是否存在。
- 扫描无权限目录时记录失败原因并继续。
- 对拖拽导入文件名进行非法字符处理。
- 任何删除、覆盖、移动类操作必须单独确认；首版可不提供删除功能。

## 15. 发布与打包

### 15.1 便携版 EXE

适用场景：

- 个人临时使用。
- 拷贝到其他 Windows 电脑快速运行。
- 不想安装完整程序。

要求：

- 尽量使用 self-contained 发布。
- 配置和缓存写入 `%LOCALAPPDATA%`。
- 程序目录不要求可写。

### 15.2 安装包版

适用场景：

- 长期使用。
- 团队或工作站环境。
- 需要开始菜单、桌面快捷方式、卸载入口。
- 需要更稳定地携带运行库或图像解码依赖。

要求：

- 安装到标准程序目录。
- 创建快捷方式。
- 卸载时不默认删除用户元数据，除非用户明确选择。

## 16. 测试计划

### 16.1 单元测试

- 通道识别规则。
- 材质类型关键词识别。
- 导入文件命名规则。
- 同名冲突处理。
- 缓存键生成。
- 元数据读写。

### 16.2 集成测试

- 空材质库。
- 1000 个材质文件夹。
- 缺少 basecolor 的材质。
- 损坏图片。
- 无权限路径。
- 超长路径。
- 大量 4K PNG/JPG。
- 拖拽导入散乱贴图。

### 16.3 UI 验收

- 扫描中 UI 不阻塞。
- 缩略图网格滚动流畅。
- 选择材质后左侧详情区正确更新。
- 取消扫描后状态清晰。
- 失败列表可查看。
- 打开原图、打开文件夹、复制路径可用。

### 16.4 发布验收

- 便携版 EXE 可直接启动。
- 安装包版可安装、启动、卸载。
- 配置和缓存写入用户目录。
- 升级后保留用户分类。

## 17. 已知限制

- 首版仅面向 Windows。
- 首版不做真实材质球渲染。
- 首版不做材质编辑。
- 首版默认只扫描一级材质文件夹。
- 首版不做云同步、多人协作或在线材质下载。
- 某些专业图片格式可能只能识别为文件，不能生成预览。

## 18. 维护建议

### 18.1 增加新的通道命名

更新统一通道规则配置，并确保 `IChannelDetector` 测试覆盖新增规则。

### 18.2 增加新的材质类型关键词

更新材质类型关键词配置，并补充中英文样例测试。

### 18.3 修改扫描层级

如需从一级扫描改为递归扫描，应同时评估：

- 性能。
- UI 进度。
- 索引大小。
- 缓存体积。
- 重名材质处理。
- 用户如何理解材质聚合边界。

### 18.4 修改预览尺寸

同时检查：

- 缓存键生成。
- 材质详情显示效果。
- 主网格内存占用。
- 缓存体积上限。

## 19. 发布检查清单

发布前建议执行：

- 单元测试全部通过。
- 1000 个材质目录扫描测试通过。
- 大图滚动测试通过。
- 损坏图片和无权限路径测试通过。
- 便携版 EXE 启动测试通过。
- 安装包安装/卸载测试通过。
- 用户元数据升级兼容测试通过。

预期结果：

- 主界面先显示 basecolor 缩略图。
- 扫描进度能推进、取消和完成。
- 失败贴图不阻塞整体扫描。
- 点击材质能显示其他通道图。
- 分类能稳定保存。
- 打开原图、打开文件夹、复制路径可用。
