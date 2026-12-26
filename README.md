# Antigravity 中文补全 2.0

只想把界面切成中文？在 Antigravity Desktop 里打开 **Settings → Appearance → Language**，选「简体中文」。找不到语言选项时可以先更新桌面版，再在设置里搜索 **Language**。官方中文够用的话，到这一步就行。[官方语言设置](https://antigravity.google/docs/settings/) · [版本更新记录](https://antigravity.google/docs/changelog/)

1.0 是我给 Antigravity 写的中文补丁。刚把它折腾好，Google 就自己上了中文。好嘛，小丑又是我 T-T

2.0 留下来做一件小事。官方中文界面里还有些英文按钮、菜单和提示，能对上的就在原位置显示中文。

## 在客户端窗口里看中文

Windows 10 / 11 x64，需 .NET Framework 4.8 或更新版本。把 [`Antigravity-ZhCN-2.0.0-preview.2-win-x64.zip`](https://github.com/Mknecar/Antigravity-ZhCN/releases/download/v2.0.0-preview.2/Antigravity-ZhCN-2.0.0-preview.2-win-x64.zip) 解压到自己有写权限的目录，运行 **Antigravity-ZhCN.exe**。用官方入口打开 Antigravity Desktop。

1. 在「中文补全」首页点 **开启窗口汉化**，然后切回 Antigravity。工具保持运行即可。
2. 默认补已知漏译和常见菜单。用英文界面时，可以勾选「也翻译英文界面的常用控件」。也可按界面主题勾选「使用深色标签」。
3. 中文标签贴在原控件位置，点击会落到原控件。切到其他窗口时标签会隐藏，停止汉化或关掉工具即可撤下。

![用 2.0 绘图代码在模拟控件坐标上绘制的深浅色标签](docs/screens/layer.png)

上图用 2.0 绘图代码、模拟控件坐标和实际词条离屏生成。它展示标签样式，实际客户端上的显示范围取决于 Windows 能识别哪些控件。

工具会核对客户端的安装路径与签名，只读取前台 Antigravity 符合条件的控件名称和位置。原控件、安装文件和官方语言设置都保持原样。有些控件只画在画布上，Windows 取不到名字或位置就会跳过。同名短标签有时需要结合上下文理解，移动窗口后标签也可能短暂延迟。工具按无障碍名称匹配，名称有时和肉眼看到的文案不同，内嵌网页也可能出现同名按钮。独立弹出菜单、置顶窗口和动态参数可能无法覆盖。工具会过滤常见授权、删除和付款用语，遇到敏感操作请先关闭中文层并核对原文。

<details>
<summary>展开查看 2.0 控制面板</summary>

![窗口汉化控制面板的离屏预览](docs/screens/panel.png)

按新版 WPF 布局离屏绘制，示例数字取自 Windows 桌面版 2.43.1 的语言资源。词条数和某个窗口实际显示的标签数不同。

</details>

## 更新后出现新的英文怎么办

开启窗口汉化期间，检测到安装版本变化会暂停显示并重新比对。也可以手动打开 **补译清单 → 重新比对**。工具读取当前安装版本的静态语言资源，匹配时优先保留官方中文，缺项再使用已经保存的译文和内置词表。原文相同的词条可以跨版本复用。剩下的条目可以手动填写，也可以选自己的模型来翻。

改过的译文会在确认保存后加入本地词表。程序只给能匹配且适合显示的控件加标签。客户端换了资源格式或辅助功能实现时，工具可能仍需适配。

### 用自己的 API

在 **补译清单** 勾选条目，点「用 API 补译」或「用 API 重译」。填写 OpenAI 兼容 **Chat Completions** 服务地址、模型名和本次密钥。远程地址用 HTTPS。本机服务可以用回环 HTTP，比如 Ollama 的 `http://localhost:11434/v1`。你也可以直接填写译文。[Chat Completions 接口](https://developers.openai.com/api/reference/resources/chat/subresources/completions/methods/create/) · [Ollama 兼容接口](https://docs.ollama.com/api/openai-compatibility)

- 点「发送」才会联网。每批限 12 条、合计 3,000 个原文字符，服务商可能收费。
- 发送的是你选中的静态英文词条和翻译请求所需信息。窗口读取到的文字、聊天记录和查词框输入都不会加入请求。仅供查词的条目会在发送前标明。
- 模型返回后先核对译文，再点「保存到本机」。留空可跳过。数字、占位符和缩写有变化时会提示核对。
- 密钥仅供本次请求，程序不会写入文件。确认保存的词对在程序旁的 `YiBan-data/zh-CN.json`。更新工具可以保留它，分享压缩包时请单独存放。

<details>
<summary>查看 API 请求核对页</summary>

![旧版译伴界面实机图，显示发送前的服务地址、模型和原文](docs/screens/api.png)

这是第一版 2.0 预览的 API 核对页实机图。截图停在发送前，服务地址为本机示例。

</details>

## 找不到客户端或以前装过 1.0

在「版本检查」里选择官方安装目录中的 `Antigravity.exe`。旧版检查会标出已知 1.0 补丁标记、交换备份和版本不一致。遇到旧补丁时，先用官方安装程序修复。手里的 `app.asar.original` 可以只读核对，请勿覆盖不同版本的客户端。

源码构建和验证范围见 [开发与验证](docs/DEVELOPMENT.md)。

这是社区独立项目，与 Google 无隶属关系。代码与自有词表按 [MIT 许可](LICENSE) 提供。Antigravity Desktop 及其原版资源由使用者自行安装。
