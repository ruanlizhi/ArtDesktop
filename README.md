# ArtDesktop · 每日名画桌面

一个 Windows 桌面工具。每天早晨 06:00 自动把桌面壁纸换成一幅艺术名画，并在画作下方显示中英双语说明。

- 🖼️ 353 幅世界博物馆藏品（来自 [Artab](https://github.com/get-artab/artab) / Google Arts & Culture）
- 🎨 Apple Music 风格的「模糊背景 + 中心 1:1 原画」合成，超宽屏不裁切
- 🈯 内置 353 条中文标题翻译
- 🕒 每天 06:00 自动换图 · 可手动「换下一张」
- 🔔 系统托盘后台运行 · 可开机自启
- 🖥️ 支持多显示器（同图或每屏不同）

## 项目结构

```
ArtDesktop/
├── src/ArtDesktop/         # WPF 主工程（.NET 8）
│   ├── App.xaml(.cs)
│   ├── MainWindow.xaml(.cs)
│   ├── Data/
│   │   ├── Artwork.cs           # 数据模型
│   │   └── Artworks.cs          # 353 条画作元数据（构建产物，由 scripts 生成）
│   └── Services/
│       ├── WallpaperService.cs  # IDesktopWallpaper COM 接口（多屏壁纸）
│       ├── AssetService.cs      # 下载/缓存/WebP 解码
│       ├── ImageProcessor.cs    # 模糊填充合成 + 双语 caption 渲染
│       ├── SchedulerService.cs  # 06:00 定时 + 手动换图
│       ├── SettingsService.cs   # 配置 + 开机自启注册表
│       ├── IconFactory.cs       # 程序生成托盘图标（PNG → ICO）
│       └── Logger.cs            # 简单文件日志
└── scripts/                # 构建脚本（Node.js）
    ├── extract-titles.js        # 从 Artab meta.ts 提取标题到 JSON
    ├── convert-meta.js          # 合并英中标题 → Artworks.cs
    ├── titles_en.json           # 提取的英文标题
    └── titles_zh.json           # 中文翻译
```

## 用户使用

下载 `ArtDesktop.exe`（单文件，~76 MB，包含完整 .NET 运行时），双击运行。

- 第一次启动 Windows 可能弹「已保护你的设备」（SmartScreen），点 **更多信息 → 仍要运行**。
- 应用会立即下载并设置当日画作（约 500 KB，需要网络）。
- 关闭主窗口 = 缩到托盘（蓝紫小图标）。**真正退出 = 托盘右键 → 退出**。
- 想要开机自启：主窗口里勾选 **「开机自启（后台驻留托盘）」**。

本地缓存路径：`%APPDATA%\ArtDesktop\`（最多保留 50 幅画作，自动 LRU 淘汰，约 200 MB 上限）。

## 开发构建

要求：
- Windows 10/11
- .NET 8 SDK（可装到用户目录，无需管理员权限）
- Node.js 18+（仅在重新生成 `Artworks.cs` 时需要）

```powershell
# 克隆
git clone https://github.com/ruanlizhi/ArtDesktop.git
cd ArtDesktop\src\ArtDesktop

# 开发运行
dotnet build
dotnet run

# 打包为单文件可执行（self-contained，约 76 MB）
dotnet publish -c Release -r win-x64
# 输出: bin\Release\net8.0-windows\win-x64\publish\ArtDesktop.exe
```

### 重新生成画作元数据（可选）

`src/ArtDesktop/Data/Artworks.cs` 由脚本从 Artab 的 `meta.ts` 自动生成。如要更新：

```bash
# 克隆 Artab 项目到任意位置作参考
git clone https://github.com/get-artab/artab.git /tmp/artab

# 重新生成 Artworks.cs（合并英文 meta + 中文翻译）
node scripts/convert-meta.js \
  /tmp/artab/packages/shared/lib/meta.ts \
  src/ArtDesktop/Data/Artworks.cs \
  scripts/titles_zh.json
```

## 数据来源与致谢

画作元数据（353 幅画的标题、作者、馆藏、图片 URL）来自 [Artab](https://github.com/get-artab/artab) 项目，作者 Owen Young。Artab 数据本身衍生自 [Google Arts & Culture](https://artsandculture.google.com/) 的公开档案。

画作图片由 Artab 托管的 CDN 提供：`artab-files.owenyoung.com`（Cloudflare + Backblaze B2）。

353 条中文标题翻译由本项目作者整理。作者名保留英文原文。

## 许可

[GNU AGPL v3.0](LICENSE) —— 与上游 Artab 项目保持一致的 copyleft 许可。

任何衍生作品（修改、再发布、网络服务部署）必须以同样的 AGPL v3.0 许可证开源。
