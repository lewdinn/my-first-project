# 先检索再提问

给出一份文件或一个路径，程序先把它读出来交给模型。模型拆解、分析并写下分工。后面的问题在本地检索，只把短段落交回去。长任务只在开始多花一次阅读的 token，后续不再整份重读。

## 功能

配置到支持 MCP 的客户端之后可以直接用。用户给出文件或路径时，调用 `open`。程序读取正文，把这一次的内容交给模型，并把路径记在本机。单份文本最长交给模型 `openMaxChars` 字，默认 20 万字；超出的部分和超过 2 MB 的文件留在本地。

模型读完后调用 `save_plan`，写下三件事：后续交给本地检索的问题、仍由模型完成的步骤、必须保留的原句。这份计划保存在本机。

之后每次提问先调用 `search`。程序在已打开的文件和这份计划里查，按编号、人名、报错原文或路径命中，只返回短段落和相邻几行。代码文件返回所在函数。完全相同的正文只留一条。计划里交给模型的步骤，才继续用模型。调用 `plan` 可以查看已保存的分工，不用重读原文件。

还没有调用 `open` 时，`search` 搜索 `retrieve.config.json` 里的 `roots`。搜索会跳过 `.git`、`bin`、`obj`、`node_modules`、`.vs`、`dist`、`build`、`packages`、`.retrieve`。

## 安装

需要 [.NET 10](https://dotnet.microsoft.com/download)。在仓库目录执行：

```
dotnet publish src/RetrieveBeforeModel/RetrieveBeforeModel.csproj -c Release -o bin
```

打开 `retrieve.config.json`。`roots` 是还没指定文件时的搜索文件夹，`"."` 表示程序启动时的工作目录。`neighborLines` 是命中行上下各保留的行数，`maxPassages` 是最多返回几段，`maxChars` 是这些段落的总字数上限，`openMaxChars` 是第一次阅读交给模型的字数上限。

在支持 MCP 的客户端里添加一个 stdio 服务。`command` 填发布出的程序的绝对路径：Windows 是 `RetrieveBeforeModel.exe`，macOS 和 Linux 是 `RetrieveBeforeModel`。`RETRIEVE_CONFIG` 填 `retrieve.config.json` 的绝对路径。

```json
{
  "mcpServers": {
    "retrieve-before-model": {
      "type": "stdio",
      "command": "/absolute/path/to/bin/RetrieveBeforeModel",
      "env": {
        "RETRIEVE_CONFIG": "/absolute/path/to/retrieve.config.json"
      }
    }
  }
}
```

工具是 `open`、`save_plan`、`plan`、`search`。不启动客户端时也可以直接运行。Windows 下程序名带 `.exe`：

```
bin/RetrieveBeforeModel open 文件或路径
bin/RetrieveBeforeModel save-plan 计划正文
bin/RetrieveBeforeModel plan
bin/RetrieveBeforeModel search 查询词
```

# Read once, then retrieve locally

Give the program a file or a path. It reads that material once and hands it to the model. The model breaks the material down and saves an assignment. Later questions are searched locally, and only short passages come back. A long task spends tokens on the opening read, then does not reread the whole file.

## What it does

After the program is added to an MCP client, it is ready to use. When the user gives a file or a path, call `open`. The program reads the text, returns it to the model this once, and remembers the path. A single text is limited to `openMaxChars` characters for that first read, 200,000 by default. The rest, and any file larger than 2 MB, stays on disk.

After reading, call `save_plan` with three things: later questions that local search can answer, steps that still need the model, and the original sentences that decide the answers. The plan is stored locally.

Each later question starts with `search`. The program searches the opened files and the plan by id, name, error text, or path, and returns the matching passage with a few neighboring lines. For code, it returns the function that contains the match. Identical passages are kept once. Steps marked for the model stay with the model. `plan` shows the saved assignment without reading the source again.

Before any `open` call, `search` uses the `roots` in `retrieve.config.json`. The search skips `.git`, `bin`, `obj`, `node_modules`, `.vs`, `dist`, `build`, `packages`, and `.retrieve`.

## Install

[.NET 10](https://dotnet.microsoft.com/download) is required. From the repository directory, run:

```
dotnet publish src/RetrieveBeforeModel/RetrieveBeforeModel.csproj -c Release -o bin
```

Open `retrieve.config.json`. `roots` lists folders to search before a file is opened. `"."` means the working directory at startup. `neighborLines` is how many lines to keep above and below a hit, `maxPassages` is the maximum number of passages, `maxChars` is their total character limit, and `openMaxChars` is the character limit of the first read sent to the model.

Add a stdio server in any client that supports MCP. Set `command` to the absolute path of the published program: `RetrieveBeforeModel.exe` on Windows, `RetrieveBeforeModel` on macOS and Linux. Set `RETRIEVE_CONFIG` to the absolute path of `retrieve.config.json`.

```json
{
  "mcpServers": {
    "retrieve-before-model": {
      "type": "stdio",
      "command": "/absolute/path/to/bin/RetrieveBeforeModel",
      "env": {
        "RETRIEVE_CONFIG": "/absolute/path/to/retrieve.config.json"
      }
    }
  }
}
```

The tools are `open`, `save_plan`, `plan`, and `search`. You can also run them without a client. On Windows the program name includes `.exe`:

```
bin/RetrieveBeforeModel open path/to/file
bin/RetrieveBeforeModel save-plan plan text
bin/RetrieveBeforeModel plan
bin/RetrieveBeforeModel search your query
```
