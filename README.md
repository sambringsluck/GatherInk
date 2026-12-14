# GatherInk 拾文

Copy from multiple places, edit beside the selection, and paste once.

在网页、文档或消息中先复制一段，选取另一段后用追加键。鼠标移开时，小输入框自动收起。继续追加，或直接用系统粘贴键贴出整段。

[下载发行包](https://github.com/sambringsluck/GatherInk/releases)　[离线试用页](web/index.html)　[MIT 许可](LICENSE)

![复制后的单行输入框示意](docs/firstbox.png)

## 选择一个版本

| 版本 | 追加选文 | 使用范围 |
| --- | --- | --- |
| [macOS](macos/README.md) | Command + Shift + C | 13 及以上，Apple Silicon 与 Intel。可选 Command + 1 或加号，注意检查元素、切换标签和缩放冲突 |
| [Windows](windows/README.md) | Ctrl + Alt + C | 10 / 11 x64，托盘设置支持改键 |
| [Linux](linux/README.md) | Ctrl + Alt + C | X11 需开启自动收集。Wayland 使用前台按钮 |
| [Chrome 和 Edge](extension/README.md) | Mac 用 Control + Shift + C，其他平台用 Ctrl + Shift + 1 | 支持的网页正文。也可右键追加 |
| [网页原型](web/index.html) | 页内模拟，可点击虚线文字 | 下载 HTML 后用浏览器打开，不依赖安装和权限 |

只需选择一个版本。桌面端与扩展同时运行可能产生重复浮窗。各端独立使用，不跨设备同步。

## 用自己顺手的追加键

Mac 在菜单栏打开「设置 → 快捷键 → 自定义」，按下新组合并保存。Windows 和 Linux X11 在快捷键设置中录制。支持单手按 ⌘1 或 Ctrl+1，可能会占用切换标签页的操作。要保留浏览器快捷键可使用其他组合。扩展请在浏览器的快捷键页修改。网页原型只在当前页面响应。

Mac 隐私设置中的「跳过这些应用」可以直接选应用。复制时拾文会跳过它们，系统复制仍可用。「隐藏浮窗中的文字」只遮住预览。「清除暂存」会清除拾文当前稿件，保留系统剪贴板内容。

## 一个例子

1. 选中 **We study**，用平时的 Command + C 或 Ctrl + C 复制。
2. 在不同位置选中 **how memory** 和 **shapes cooperation.**，分别按追加键。若来源应用不支持直接取词，Mac 或 Windows 版会提示在限定时间内再普通复制一次。
3. 点输入框可修改。按 Enter 确认，Shift + Enter 换行，Esc 放弃本次修改。收起不会清除稿件。
4. 在目标位置按 Command + V 或 Ctrl + V，得到 **We study how memory shapes cooperation.**。可重复粘贴。再普通复制会开始新稿。

![设置窗口交互示意，不同平台使用各自的系统控件](docs/settings.png)

## 内容与隐私

- 拼接只处理边界。可选智能间距、直接相连、空格、换行、空一行、英文逗号。追加和编辑写入纯文本，不保留富文本、图片或文件。Mac 版提供可选系统拼写和语法检查。
- 正文与撤销记录保存在内存或浏览器会话。偏好设置保存在本机。没有 GatherInk 云端账户、分析服务或外部语法 API。
- 首次启用前请阅读对应平台的权限说明。剪贴板变化也可能来自剪切、脚本和其他应用。无法检测所有敏感信息。建议在复制机密资料前暂停，在投屏时隐藏正文。清空应用内暂存不保证其他剪贴板工具、系统同步和历史记录同时清空。
- 桌面签名、可用快捷键、收起时机和可读选区因操作系统、布局、输入法和权限而异。浏览器内部页、某些 PDF、自绘控件和远程桌面可能不支持。

## 从源代码验证

| 平台 | 命令 |
| --- | --- |
| macOS | `bash macos/build.sh` |
| Windows PowerShell | `./windows/build.ps1` |
| Linux | `python3 -m unittest discover -s linux/tests -v` 和 `python3 linux/package.py` |
| 浏览器规则 | `node tests/join.test.js` |

[验收说明](docs/verification.md) 包含测试范围和建议的手工复测步骤。发行包附带 SHA-256 清单。macOS 包为临时签名，未经过 Apple 公证。Windows 包未做发布者签名。建议按所在组织的安全要求核实来源，或自行审查并构建。

## License

MIT © 2026 sambringsluck. Bundled runtimes are subject to their own licenses.
