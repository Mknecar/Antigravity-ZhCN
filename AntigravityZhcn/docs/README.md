# AntigravityZhcn - Google Antigravity 客户端汉化与自动维护工具

<p align="center">
  <img src="https://img.shields.io/badge/Antigravity-v2.11.0.0%2B-blue?style=flat-square" alt="Antigravity Version">
  <img src="https://img.shields.io/badge/Platform-Windows-0078D6?style=flat-square&logo=windows" alt="Windows">
  <img src="https://img.shields.io/badge/I18N%20Status-COMPLETE-brightgreen?style=flat-square" alt="Status">
  <img src="https://img.shields.io/badge/Tests-6%2F6%20Passed-success?style=flat-square" alt="Tests">
  <img src="https://img.shields.io/badge/Rules-1127%20Entries-orange?style=flat-square" alt="Rules">
  <img src="https://img.shields.io/badge/License-MIT-green?style=flat-square" alt="License">
</p>

Google Antigravity 官方桌面客户端的汉化补丁与维护工具。

核心特点是无缝适配官方更新：更新前不用卸载，更新后无需重复找补丁。启动时自动识别版本并重织汉化；若遇到文件校验错误，会自动还原官方英文版，保证客户端随时可用。

---

## 核心机制

1. **不碰官方更新器**  
   不代理网络、不篡改更新服务器。官方客户端的自动更新保持原样运行，通道完全畅通。
2. **正常启动无额外耗时**  
   每次启动仅比对版本号与 `app.asar` 的 SHA-256 哈希。文件未变更时直接放行启动，没有多余的解包开销。
3. **版本更新后自动补正**  
   客户端后台升级后，启动器在下次打开时自动捕获新版本，先对官方新版做本地备份（`app.asar.original`），再重新打上汉化补丁。不需要每次手动去网盘或 GitHub 找新版覆盖。
4. **出错自动还原**  
   在打包、AST 语法校验或哈希检查中一旦发现异常，立即还原官方原版 `app.asar.original` 并启动英文界面，确保汉化故障绝不影响客户端正常使用。
5. **动态交互全覆盖，不改代码与专有名词**  
   词典收录 1,127 项规则，覆盖下拉框（Dropdown / ComboBox）、悬停气泡（Tooltip）、无障碍标签（aria-label）及接口报错。  
   代码编辑区（Monaco）、`<pre>`、`<code>`、本地路径、API 字段与品牌名（Google、Gemini、Chrome 等）严格保持英文原样。

---

## 运行流程

```text
官方发布更新 / 客户端启动
        ↓
启动器比对版本与 SHA-256
        ↓
┌───────────────────┴───────────────────┐
│ 文件未变动                            │ 检测到客户端已更新
▼                                       ▼
直接启动 (0 延迟)                       备份当前原版 (app.asar.original)
                                        ↓
                                        解包并在沙箱中打入汉化补丁
                                        ↓
                                        Node AST 语法与哈希校验
                                        ↓
                         ┌──────────────┴──────────────┐
                         │ 校验通过                    │ 校验失败 / 报错
                         ▼                             ▼
                  替换客户端 app.asar           自动还原官方原版
                         │                             │
                         └──────────────┬──────────────┘
                                        ↓
                               拉起 Antigravity
```

---

## 安装与运行

### 方式一：一键安装（推荐）

前置要求：已安装 [Node.js](https://nodejs.org/)（v18 或更高版本）。

1. 下载或克隆仓库代码；
2. 双击运行根目录下的 **`install.bat`**（或在 PowerShell 中运行 `./install.ps1`）；
3. 脚本会自动安装依赖、打好汉化并在桌面创建 **`Antigravity (中文版)`** 快捷方式；
4. 后续直接双击桌面的中文版图标启动。

### 方式二：命令行手动执行

```bash
# 1. 安装依赖
npm install

# 2. 检测客户端并打补丁（不启动应用）
npm run patch

# 3. 创建桌面快捷方式
npm run shortcut

# 4. 运行全流程测试（6 项用例）
npm test
```

常用命令表：
| 命令 | 用途 |
| :--- | :--- |
| `npm run status` | 查看客户端安装路径、版本号及当前 SHA-256 |
| `npm run force` | 强制重新应用汉化（忽略哈希缓存） |
| `npm run restore` | 立即还原为官方英文原版备份 |
| `npm test` | 运行完整自动化测试套件 |

---

## 目录结构

```text
AntigravityZhcn/
├── launcher/                       # Windows 启动脚本
│   ├── AntigravityLauncher.bat     # CMD 批处理
│   ├── AntigravityLauncher.ps1     # PowerShell 启动器
│   ├── AntigravityLauncher.vbs     # 静默无窗启动器
│   └── create-desktop-shortcut.ps1 # 桌面快捷方式生成脚本
├── updater/                        # 核心维护与补丁引擎
│   ├── index.js                    # CLI 命令行入口
│   ├── engine.js                   # 核心生命周期状态机
│   ├── detector.js                 # 客户端与哈希感知器
│   ├── asar-util.js                # Asar 解包与重打包工具
│   ├── patcher.js                  # 补丁注入与 AST 校验
│   ├── dom-i18n-runtime.js         # 前端 DOM 翻译微任务运行时
│   ├── i18n-dict.json              # 1,127 项全量汉化词典
│   └── logger.js                   # 日志工具
├── tests/
│   └── test-suite.js               # 6 项全自动化回归测试套件
├── docs/
│   ├── ARCHITECTURE.md             # 架构与安全性文档
│   ├── I18N_GLOSSARY.md            # 8 大分类标准中英术语表
│   └── I18N_FINAL_AUDIT.md         # 全交互状态终审报告
├── install.bat                     # 一键安装批处理
├── install.ps1                     # 一键安装 PowerShell 脚本
├── package.json                    # 工程配置
├── LICENSE                         # MIT 许可证
├── .gitignore                      # Git 忽略规则
└── README.md                       # 主页说明文档
```

---

## 自动化测试

项目自带独立的沙箱测试套件，执行：
```bash
npm test
```

包含 6 项生命周期用例：
1. **首次安装与备份**：验证自动生成 `app.asar.original` 备份与补丁写入；
2. **直启校验**：验证客户端未变更时的快速放行逻辑；
3. **模拟版本升级**：模拟客户端从 2.11 升级到 2.12，验证自动触发新备份与重新汉化；
4. **注入失败回滚**：人为制造语法错误，验证是否能在毫秒级恢复英文原版；
5. **AST 语法校验**：验证注入代码符合标准 JavaScript 语法；
6. **SHA-256 完整性**：验证打包后文件哈希无损坏。

---

## 术语对照

翻译遵循统一术语表，避免机械字面硬翻。完整对照见 [docs/I18N_GLOSSARY.md](docs/I18N_GLOSSARY.md)。

常用术语：
- `Turbo Mode` → **Turbo 极速模式**
- `Full Machine` → **完全机载访问**
- `Inherit General` → **继承常规设置**
- `Artifact Review Policy` → **工件审查策略**
- `Proceed in Sandbox` → **在沙箱环境中自动执行**

---

## 免责声明

1. 本项目为开源个人工具，仅用于方便中文用户无障碍使用 Antigravity；
2. 本项目不提供、不包含任何绕过账号认证、改动通信协议或修改官方 API 行为的功能；
3. Antigravity 软件本身及相关商标版权归 Google 及 DeepMind 所有。

---

## 开源许可证

本项目基于 [MIT License](LICENSE) 开源。
