# 先检索再提问

安装后每次对话自动生效，不用写提示词，也不用输入斜杠命令。

整库留在本机。模型每次只收到决定答案的那几句：原句、相邻内容、失败断言，以及跨文件时的第二份记录。

## 安装

把本仓库克隆或下载后，复制到：

`~/.cursor/plugins/local/retrieve-before-model`

然后重载窗口。在 Customize 里能看到规则「先检索，再发给模型」，状态是 Always。没有要填的密钥或提示词。

团队市场里把这个仓库加为插件，并把安装方式设为 Default On，成员打开 Cursor 就会带上。

## 许可证

本插件以 [MIT 许可证](LICENSE) 公开。任何人可以自由使用、修改和再分发，再分发时保留 `LICENSE` 中的版权声明和许可声明。软件按原样提供，不附带担保。

# Retrieve locally, then ask the model

Once installed, this plugin applies to every conversation. No extra prompt and no slash command are required.

The full library stays on the machine. The model receives only the sentences that decide the answer: the original line, its neighbors, the failing assertion, and a second linked record when the answer spans files.

## Install

Clone or download this repository, then copy it to:

`~/.cursor/plugins/local/retrieve-before-model`

Reload the window. In Customize, the rule “先检索，再发给模型” appears with status Always. There is no key or prompt to fill in.

In a team marketplace, add this repository as a plugin and set the install mode to Default On. Members then get it when they open Cursor.

## License

This plugin is released under the [MIT License](LICENSE). You may use, modify, and redistribute it, provided you keep the copyright and permission notices in `LICENSE`. The software is provided as is, without warranty.
