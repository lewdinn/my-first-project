# 先检索再提问

在本机文件夹里按编号、人名、报错原文或路径检索，只返回命中的短段落和相邻几行。代码文件会带回所在函数。不会把整个文件或整份日志交出去。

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
