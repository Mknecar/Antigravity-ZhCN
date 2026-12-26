# 开发与验证

## 构建

使用 Windows 10 / 11 x64、PowerShell 7 和 .NET Framework 4.8 或更新版本。在仓库根目录执行以下命令。

```powershell
pwsh -NoProfile -File .\tools\Build.ps1
```

构建结果为 `build\Antigravity-ZhCN.exe`。WPF 界面、图标和自带词表编译进可执行文件。便携包只需程序、使用说明和 MIT 许可，Antigravity 客户端由使用者自己安装。

## 验证

```powershell
pwsh -NoProfile -File .\tools\Test.ps1
pwsh -NoProfile -File .\tools\Test.ps1 -LocalApp
```

- 默认测试检查词表匹配、译文优先级、窗口帧状态、透明位图绘制以及 HTTP 请求和结果验证。模型接口测试使用本机回环模拟服务。
- `-LocalApp` 加读本机已安装的桌面版文件。用 Antigravity Desktop 2.43.1 复核内置词条、实际词条映射与可执行文件发布者。命令行测试不启动客户端。
- README 的标签图由项目绘图代码以模拟控件坐标离屏渲染。前台窗口的辅助功能覆盖情况、鼠标穿透和不同版本兼容性仍需要实机核对。第三方付费模型未经调用。

需要重现 README 的深浅色标签样例时，可在配有兼容词表的开发机运行 `pwsh -File .\tools\Sample.ps1`。绘图测试只使用内存位图，输出为 `build/sample/layer.png`。

## 窗口显示

Antigravity Desktop 2.43.1 的可执行文件带有应用包完整性元数据。这版通过 Windows 辅助功能读取控件，并用可穿透的透明窗口绘制中文标签。安装、应用包和可执行文件保持不变。[Electron ASAR 完整性说明](https://www.electronjs.org/docs/latest/tutorial/asar-integrity)

- `src/ClientIdentity.cs` 校验路径、产品名和 Google LLC Authenticode 签名。校验使用本地信任状态。
- `src/ControlReader.cs` 只读取符合进程与路径条件的前台窗口。读取范围是窗口句柄、控件类型、名称及屏幕边界等用于识别和定位的属性。文本输入、密码和无法识别的控件不进入绘制。普通文本仅在名称与已知短词条完全匹配时获取。默认小词表在读取前筛选名称。扩展词表较大时，按钮、页签和链接等名称可能包含项目名，会在本机内存中短暂比对，不持久化，也不提供给翻译请求。
- `src/OverlayMap.cs` 使用精确文本匹配，并对风险操作和带动态参数的文字留出边界。控件名称含中文时将跳过。辅助功能名称有时与画面内容不同。多义项、专名和长文本可能不适合加标签。
- `src/Glass.cs` 和 `src/Painter.cs` 负责显示与绘制。`src/FrameGuard.cs` 拒绝对应其他窗口、旧几何位置或过期读取结果的帧。切走、暂停或退出后标签会撤下。

- `src/PanelUI.cs` 仅允许一次在途的辅助功能读取。超过 1.15 秒的帧会失效。若提供端一直不返回，界面会提示等待，此时可以退出工具。新版安装的时间晚于现有进程时，等待用户从官方入口正常重启。切换版本不会强制关闭进程。

## 词表与模型

`src/Installation.cs` 定位本机安装并检查版本、旧补丁标记与交换备份。`src/LocalPack.cs` 只读安装资源中的语言表。`src/Supplement.cs` 对比消息编号与英文原文，结合本地词表识别和补全缺项。`src/OverlayMap.cs` 将其中能定位的静态标签用于显示。官方中文后来补齐时，本地补译不再作为相同控件的缺项。

`src/Model.cs` 负责可选的 OpenAI 兼容非流式 Chat Completions 请求。只有确认发送后，才会将勾选的静态英文原文、请求所需信息及翻译指令发送给用户选定的服务。接口使用 HTTPS 或本机回环 HTTP，不自动跳转或重试。`src/WordStore.cs` 只保存审核通过的原文和译文，路径为程序旁的 `YiBan-data/zh-CN.json`。

资源格式或控件辅助功能行为发生变化时，请用新版客户端复验。查词和补译通过本机语言资源生成，默认不需要额外安装 Node.js、Python 或配置外部 API。

对外打包应排除本机 Antigravity 安装及资源、备份、用户词库、密钥、测试记录和调试输出。
