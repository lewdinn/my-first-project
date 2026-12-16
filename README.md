# 先检索再提问

在本机文件夹里按编号、人名、报错原文或路径检索，只返回命中的短段落和相邻几行。代码文件会带回所在函数。不会把整个文件或整份日志交出去。

## 功能

程序读取 `retrieve.config.json` 里 `roots` 列出的文件夹，在文本文件中查找。查询可以是一句话、编号、人名、报错原文或路径。它会按标点和常见虚词把查询拆开，带数字或连字符的编号权重更高。

每条结果包含相对路径、行号，以及命中行和上下相邻的几行。完全相同的正文只保留一条。结果条数和总字数分别受 `maxPassages`、`maxChars` 限制。

代码文件返回命中所在的函数。一行特别长时，只截取关键词周围的一段。排在前面的结果里如果出现新的编号，或者「负责人为」「负责人是」「司机」「护士长是」后面的人名，程序会用这些线索再查一次，把对应的短段落一并带回。

搜索会跳过 `.git`、`bin`、`obj`、`node_modules`、`.vs`、`dist`、`build`、`packages`，以及大于 2 MB 的文件。

## 安装

需要 [.NET 10](https://dotnet.microsoft.com/download)。在仓库目录执行：

```
dotnet publish src/RetrieveBeforeModel/RetrieveBeforeModel.csproj -c Release -o bin
```

打开 `retrieve.config.json`，把 `roots` 改成要搜索的文件夹。`"."` 表示程序启动时的工作目录。`neighborLines` 是命中行上下各保留的行数，`maxPassages` 是最多返回几段，`maxChars` 是这些段落的总字数上限。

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

工具名是 `search`。`query` 填问题、编号、人名、报错原文或路径，`root` 可以临时指定另一个文件夹。

不启动客户端时也可以直接查。Windows 下程序名带 `.exe`：

```
bin/RetrieveBeforeModel search 查询词
```

# Retrieve locally, then ask

Search local folders by id, name, error text, or path. The program returns only the short matching passage and its neighboring lines. For code, it returns the function that contains the match. It does not return whole files or whole logs.

## What it does

The program reads the folders in `roots` from `retrieve.config.json` and searches text files. A query can be a sentence, an id, a name, an error message, or a path. It splits the query on punctuation and common function words. Ids that contain a digit or a hyphen rank higher.

Each result includes the relative path, the line number, the matching line, and a few lines around it. Identical passages are kept once. `maxPassages` limits how many passages come back, and `maxChars` limits their total length.

For source code, the result is the function that contains the match. A very long line is cut down to the window around the keyword. If a top result contains a new id, or a name after “负责人为”, “负责人是”, “司机”, or “护士长是”, the program searches for that clue and includes the matching passage.

The search skips `.git`, `bin`, `obj`, `node_modules`, `.vs`, `dist`, `build`, and `packages`, and it skips files larger than 2 MB.

## Install

[.NET 10](https://dotnet.microsoft.com/download) is required. From the repository directory, run:

```
dotnet publish src/RetrieveBeforeModel/RetrieveBeforeModel.csproj -c Release -o bin
```

Open `retrieve.config.json` and set `roots` to the folders to search. `"."` means the working directory at startup. `neighborLines` is how many lines to keep above and below a hit, `maxPassages` is the maximum number of passages, and `maxChars` is the total character limit.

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

The tool name is `search`. `query` is a question, id, name, error text, or path. `root` optionally selects a different folder for that call.

You can also search without a client. On Windows the program name includes `.exe`:

```
bin/RetrieveBeforeModel search your query
```
