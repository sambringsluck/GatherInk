多处复制，就地编辑，一次粘贴。Copy from multiple places, edit beside the selection, and paste once.

- **macOS 13+** — 下载 macOS-universal.zip。默认 Command + Shift + C 追加，可选 Command + 1 或加号。分别可能占用检查元素、切到首个标签页和页面放大。临时签名，未公证。
- **Windows 10/11 x64** — 解压 win-x64.zip 后运行 GatherInk.exe。默认 Ctrl + Alt + C 追加。自带 .NET，未做发布者签名。
- **Linux** — Debian / Ubuntu 可用 .deb，其他发行版可用 tar.gz 配合 Python 3 和 GTK 3。X11 启用收集后按 Ctrl + Alt + C。Wayland 使用前台按钮。
- **Chrome / Edge** — 解压 chromium.zip，使用“加载已解压的扩展程序”。网页正文可右键追加，Mac 扩展默认 Control + Shift + C，其他平台 Ctrl + Shift + 1。浏览器商店与内置 PDF 页面不支持。
- **无需安装** — 下载 demo.html 尝试页内模拟，不能跨应用读写。

请只启用一个版本，先用非敏感文字试用。追加后只保留纯文本。权限和来源控件会影响直接读取选区。首版尚未逐一覆盖所有桌面应用、浏览器和输入法。各端使用与限制见仓库文档。SHA256SUMS.txt 提供下载校验值。MIT 许可。
