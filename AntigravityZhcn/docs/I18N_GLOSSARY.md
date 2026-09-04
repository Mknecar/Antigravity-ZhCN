# Antigravity 客户端国际化统一术语表 (I18N_GLOSSARY.md)

为了确保整个客户端界面翻译前后一致、用词地道专业，特制定本统一术语规范：

## 1. 核心导航与结构术语
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Settings | 设置 | 全局设置面板 |
| Application | 应用 | 应用全局首选项（主题、后台运行、更新等） |
| Appearance | 界面外观 | 主题模式、对话宽度等 |
| Models | 模型 | 模型选择、API 配置 |
| Customizations | 自定义 | 技能、规则、插件、MCP 服务 |
| Browser | 浏览器 | 浏览器自动化与白名单 |
| Conversations | 对话 | 对话历史与管理 |
| Conversation History | 历史记录 | 历史会话列表 |
| Projects | 项目列表 | 项目工作区列表 |
| Scheduled Tasks | 计划任务 | 定时任务与 Cron 列表 |
| Not in Project | 非项目会话 | 未绑定具体工作区的独立对话 |
| Shortcuts | 快捷键 | 键盘快捷键参考 |
| Provide Feedback | 反馈建议 | 用户反馈通道 |
| Install IDE | 安装 IDE | 独立代码编辑器下载按钮 |

## 2. 执行与消息调度 (Execution & Messages)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Execution | 执行 | Agent 执行行为与消息分发 |
| Queued Messages | 排队消息 | 用户连续输入时的排队模式 |
| Queue | 排队发送 | 选项按钮：排队发送后续消息 |
| Send Immediately | 立即发送 | 选项按钮：有消息立即打断/并行发送 |
| Keyboard shortcuts | 键盘快捷键 | 快捷键提示说明 |
| Configure agent execution, queued message delivery, and permissions. | 配置 Agent 执行逻辑、排队消息发送方式及安全权限。 | 常规设置副标题 |
| Configure when follow-up messages are sent. | 配置何时发送后续跟进消息。 | 排队消息说明 |

## 3. 安全预设与权限策略 (Security & Permissions)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Agent Settings | Agent 设置 | Agent 基础安全与参数 |
| Security Preset | 安全预设 | 预置的安全级别方案 |
| Default | 默认 | 默认预设 |
| Permissive | 宽松 | 自动执行多数非破坏性命令 |
| Cautious | 审慎 | 大多数操作请求用户确认 |
| Strict | 严格 | 所有终端命令与文件改动均需确认 |
| Custom | 自定义 | 自定义规则 |
| Choose a predefined security preset for the agent. This controls terminal auto-execution policy, and file access policy. | 为 Agent 选择预设的安全策略。该策略控制终端命令自动执行及文件访问规则。 | 安全预设说明 |
| Learn more about | 了解关于 | 帮助引导链接前缀 |
| Agent Behavior | Agent 行为 | Agent 运行时交互规范 |
| Artifact Review Policy | 工件审查策略 | 针对生成的报告/代码产物的确认策略 |
| Always Ask | 始终询问 | 每次生成工件均请求用户确认 |
| Agent Decides | 由 Agent 决定 | 由 Agent 根据重要性自主决定 |
| Always Proceed | 始终自动执行 | 无需确认直接执行 |
| Specifies Agent's behavior when asking for review on artifacts, which are documents it creates to enable a richer conversation experience. | 指定 Agent 何时请求审查工件文档（工件是 Agent 为增强对话交互体验而创建的持久化文档）。 | 工件审查说明 |
| File Permissions | 文件权限 | 本地文件读写访问控制 |
| File Access Rules | 文件访问规则 | 文件读写白名单与黑名单 |
| Configure allowed and denied paths for file reads and writes. | 配置允许与拒绝读取及写入的文件路径。 | 文件权限说明 |
| Network Permissions | 网络权限 | 外部网络请求访问控制 |
| Network Access Rules | 网络访问规则 | 允许与拒绝访问的 URL 清单 |
| Configure allowed and denied URLs for reading... | 配置允许与拒绝访问的网络 URL。 | 网络权限说明 |
| Open | 打开 | 规则配置面板打开按钮 |

## 4. 通用交互动作与状态 (Actions & States)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Open | 打开 | 按钮动作 |
| Close | 关闭 | 按钮动作 |
| Save | 保存 | 按钮动作 |
| Cancel | 取消 | 按钮动作 |
| Confirm | 确认 | 按钮动作 |
| Enable | 启用 | 开关状态 |
| Disable | 禁用 | 开关状态 |
| Enabled | 已启用 | 状态标签 |
| Disabled | 已禁用 | 状态标签 |
| See all | 查看全部 | 列表展开按钮 |
| Ask anything... | 输入任何需求、问题或指令，按 Enter 发送... | 聊天输入框占位符 |
| Send | 发送 | 发送按钮 |
| Stop | 停止 | 停止生成按钮 |
| Review Changes | 审查改动 | 差异审查按钮 |
| Approve | 批准执行 | 审查通过按钮 |
| Reject | 拒绝 | 审查拒绝按钮 |

## 5. 主题与界面呈现 (Themes & Visual Styles)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Default Light | 经典浅色 | 默认浅色主题 |
| Default Dark | 经典深色 | 默认深色主题 |
| Catppuccin | Catppuccin (马卡龙) | 柔和粉彩主题 |
| One Light | One Light (浅色版) | Atom 经典浅色 |
| One Dark Pro | One Dark Pro (暗色专业版) | VS Code 热门深色 |
| Solarized Light | Solarized 浅色 | 护眼浅色配色 |
| Solarized Dark | Solarized 深色 | 护眼深色配色 |
| Dracula | Dracula (德古拉) | 经典暗紫深色主题 |
| Monokai | Monokai (摩诺凯) | Sublime 经典高对比度主题 |
| Tokyo Night | Tokyo Night (东京之夜) | 霓虹蓝夜景主题 |
| Vesper | Vesper (晚星) | 沉浸极黑极简主题 |

## 6. 浏览器与子智能体策略 (Browser Automation & Subagent)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Block all browser JavaScript execution. | 阻止所有浏览器 JavaScript 脚本的执行。 | 浏览器安全禁用选项 |
| Prompt for approval before running browser scripts. | 在运行浏览器脚本前提示以获取批准。 | 每次审查提示选项 |
| Allow full browser script execution without prompting. | 允许完全执行浏览器脚本且无需提示。 | 完全自动执行选项 |
| Configure the browser subagent. It requires... | 配置浏览器自动化子智能体。此功能需要安装... | 浏览器配置引导 |

## 7. 按钮 Tooltip 与无障碍标签 (Tooltips & Accessibility Labels)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Send message | 发送消息 | 输入框主发送动作 |
| View Diff | 查看差异 (Diff) | 查看文件变动对比 |
| Copy code | 复制代码 | 代码块快捷复制按钮 |
| Message input | 消息输入框 | 底部聊天区域无障碍标签 |
| Refresh MCP servers | 刷新 MCP 服务列表 | MCP 重新载入操作 |
| Refresh quota and credits data | 刷新配额与点数数据 | 模型配额手动刷新 |
| Copy path | 复制路径 | 路径信息一键复制 |

## 8. 模型配额与状态反馈 (Quota, Limits & Alerts)
| 英文原文 | 规范中文译名 | 说明 |
| :--- | :--- | :--- |
| Gemini Models | Gemini 模型系列 | 模型类别标题 |
| Weekly Limit Remaining | 周配额剩余 | 每周使用额度指示 |
| Five Hour Limit Remaining | 5 小时配额剩余 | 5 小时滚动使用额度指示 |
| Claude and GPT models | Claude 与 GPT 模型 | 外部模型集合 |
| Too many requests, please try again in a bit! | 请求过于频繁，请稍后再试！ | 限流错误友好提示 |
| Copied! / Copied to clipboard | 已复制！ / 已复制到剪贴板 | 复制成功气泡反馈 |