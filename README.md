# PBRViewer

PBRViewer 是一款面向 Windows 的原生 PBR 材质资产管理软件。它参考 Adobe Bridge 的资产浏览体验，把本地文件夹中的散乱 PBR 贴图聚合成“材质”卡片，帮助 3D 美术、技术美术、独立开发者和材质库维护者更快地浏览、检查、整理和复用材质资源。

首版重点不是材质编辑或真实材质球渲染，而是做好一件事：让本地 PBR 材质库看得快、找得到、整理稳。

## 核心特性

- 原生 Windows 桌面应用，不依赖浏览器窗口。
- Adobe Bridge 风格的材质缩略图浏览体验。
- 扫描本地材质库，并按包含颜色贴图的文件夹聚合为材质。
- 当文件夹包含 `_basecolor` / `_base_color` / `_col` / `_color` / `_diffuse` / `_albedo` 等颜色贴图时，在主界面显示材质卡片。
- 优先快速显示 basecolor 缩略图，再在后台整理其他通道图。
- 自动识别常见 PBR 通道：basecolor、normal、roughness、metallic、ao、height、opacity、emissive 等。
- 支持材质类型筛选、搜索、排序和缩略图大小切换。
- 点击材质卡片可打开通道图窗口，查看同一材质下的全部贴图。
- 通道图支持拖拽到其他软件中使用。
- 支持拖拽导入散乱贴图，自动创建材质文件夹并复制文件。
- 支持打开原图、打开材质文件夹、复制路径。
- 支持扫描取消、失败项统计和失败列表查看。
- 深色圆角界面、定制滚动条和材质卡片悬停动画。

## 使用场景

- 本地有大量 PBR 材质文件夹，需要快速预览。
- 下载的贴图命名混乱，需要按材质进行整理。
- 想快速确认某个材质包含哪些通道图。
- 需要从材质库中把贴图拖入 Blender、Unreal、Unity、Substance 或其他 DCC 软件。
- 需要用比 Windows 文件资源管理器更懂 PBR 的方式管理贴图资产。

## 当前界面结构

```text
顶部工具栏
  ├─ 材质库选择 / 重新扫描
  ├─ 搜索
  ├─ 通道筛选
  ├─ 排序
  └─ 缩略图大小图标

左侧工作栏
  ├─ 材质类型筛选
  ├─ 选中材质信息
  └─ 导入整理

主区域
  └─ 材质缩略图网格

底部状态栏
  ├─ 扫描进度
  ├─ 失败项入口
  └─ 取消扫描
```

## 材质库目录约定

当前版本默认递归扫描材质库根目录下的文件夹。每个包含颜色贴图的文件夹代表一个材质。

示例：

```text
D:\Assets\PBR
  ├─ Oak_Floor
  │   ├─ Oak_Floor_basecolor.png
  │   ├─ Oak_Floor_normal.png
  │   └─ Oak_Floor_roughness.png
  │
  ├─ Marble_White
  │   ├─ Marble_White_basecolor.jpg
  │   ├─ Marble_White_normal.jpg
  │   └─ Marble_White_ao.jpg
  │
  └─ Broken_Material
      └─ Broken_Material_normal.png
```

在上面的示例中：

- `Oak_Floor` 和 `Marble_White` 会显示在主界面，因为它们包含 basecolor 贴图。
- `Broken_Material` 不会显示在主界面，因为它没有 `_basecolor` 或 `_base_color` 贴图。

## 支持的通道命名

当前通道识别支持常见 PBR 命名习惯，包括但不限于：

| 通道 | 常见关键词 |
|---|---|
| Base Color | `basecolor`, `base_color`, `albedo`, `diffuse`, `color` |
| Normal | `normal`, `nrm`, `nor` |
| Roughness | `roughness`, `rough` |
| Metallic | `metallic`, `metalness`, `metal` |
| AO | `ao`, `ambient_occlusion`, `occlusion` |
| Height | `height`, `displacement`, `bump` |
| Opacity | `opacity`, `alpha` |
| Emissive | `emissive`, `emission` |
| Specular / Gloss | `specular`, `gloss` |

## 构建方式

本仓库当前使用 `build.ps1` 调用 Windows 自带的 .NET Framework C# 编译器构建 WPF 程序。

### 环境要求

- Windows 10 / Windows 11
- .NET Framework 4.x 编译环境
- PowerShell

### 构建命令

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建成功后会生成：

```text
dist\PBRMaterialLibrary.exe
```

运行：

```powershell
.\dist\PBRMaterialLibrary.exe
```

## 项目结构

```text
PBRViewer/
  build.ps1
  docs/
    PRODUCT_DOCUMENT.md
    TECHNICAL_DOCUMENTATION.md
    LAYOUT_WIREFRAME.md
  src/
    PBRMaterialLibrary.App/
      Program.cs
      MainWindow.cs
      ChannelWindow.cs
      FailureWindow.cs
      FolderPathWindow.cs
    PBRMaterialLibrary.Core/
      Models.cs
      ChannelDetector.cs
      MaterialTypeDetector.cs
    PBRMaterialLibrary.Infrastructure/
      MaterialScanner.cs
      ThumbnailCache.cs
      ImportService.cs
```

## 文档

- [产品文档](docs/PRODUCT_DOCUMENT.md)
- [技术文档](docs/TECHNICAL_DOCUMENTATION.md)
- [界面线框文档](docs/LAYOUT_WIREFRAME.md)

## 当前限制

- 首版仅面向 Windows。
- 默认递归扫描材质库根目录下的文件夹。
- 主界面只显示包含可识别颜色贴图的材质文件夹。
- 暂不做真实材质球渲染。
- 暂不做材质编辑。
- 暂不做云同步、多人协作或在线材质下载。
- 部分专业图片格式可能无法生成预览，但会记录到失败列表。

## 后续计划

- 批量修改材质分类。
- 重复材质或重复贴图检测。
- 元数据导入 / 导出。
- 缓存清理入口。
- 多材质库管理。
- 材质球预览。
- Blender、Unreal、Unity 等工作流集成。

## License

当前仓库尚未声明开源许可证。正式公开发布前建议补充 `LICENSE` 文件。
