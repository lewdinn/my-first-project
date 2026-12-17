# 先分工，再省 token

这是一个通用插件。任何支持 MCP 的客户端，配好后直接提问就能用，不用另写提示词。

整库留在本机。模型先看到一份短目录，据此拆解、分析并优化分工。本地算力执行检索和按行读取，只把短结果交回。模型只完成分工里留给它的判断。

## 功能

用户一提问，客户端就会调用 `survey`。程序在本地列出文件路径、字数和第一行，不交全文。

模型接着调用 `assign`：

- `local`：每一行是一个检索词，或 `相对路径:起始行-结束行`。这些马上在本机执行。
- `model`：仍须由模型判断的步骤。

返回给模型的只有本地短结果和这些步骤。缺了决定性原句时再调用 `search`。`plan` 查看已保存的分工，不重读原文。

## 安装

需要 [.NET 10](https://dotnet.microsoft.com/download)。在仓库目录执行：

```
dotnet publish src/RetrieveBeforeModel/RetrieveBeforeModel.csproj -c Release -o bin
```

打开 `retrieve.config.json`。

- `roots`：要搜索的文件夹。`"."` 表示程序启动时的工作目录。
- `neighborLines`：命中行上下各保留的行数。
- `maxPassages`：一次最多返回几段。
- `maxChars`：交回模型的总字数上限。
- `outlineFiles`：短目录最多列多少个文件。
- `outlineChars`：短目录的总字数上限。

在支持 MCP 的客户端里添加一个 stdio 服务。`command` 填发布出的程序的绝对路径：Windows 是 `RetrieveBeforeModel.exe`，macOS 和 Linux 是 `RetrieveBeforeModel`。`RETRIEVE_CONFIG` 填 `retrieve.config.json` 的绝对路径。示例见 `mcp.json`。

配好后直接提问。工具是 `survey`、`assign`、`plan`、`search`。

不启动客户端时也可以直接运行。Windows 下程序名带 `.exe`：

```
bin/RetrieveBeforeModel survey 路径
bin/RetrieveBeforeModel assign --local "检索词" --model "留给模型的步骤"
bin/RetrieveBeforeModel plan
bin/RetrieveBeforeModel search 查询词
```

## 许可证

本插件以 [MIT 许可证](LICENSE) 公开。任何人可以自由使用、修改和再分发，再分发时保留 `LICENSE` 中的版权声明和许可声明。软件按原样提供，不附带担保。

# Split the task, then save tokens

This is a generic plugin. Add it to any client that supports MCP, then ask normally. No extra prompt is required.

The library stays on the machine. The model first receives a short catalog, and uses it to break the task down, analyze it, and optimize the split. Local compute runs the searches and line reads. Only the short results come back. The model finishes the steps that the split reserved for it.

## What it does

The first call is `survey`. The program lists paths, sizes, and the first line. It does not send the file body.

The model then calls `assign`:

- `local`: one search query per line, or `relative/path:start-end`. These run on the machine immediately.
- `model`: the steps that still need a judgment from the model.

The model receives only those short results and its own steps. If a decisive sentence is missing, call `search`. `plan` shows the saved split without reading the source again.

## Install

[.NET 10](https://dotnet.microsoft.com/download) is required. From the repository directory, run:

```
dotnet publish src/RetrieveBeforeModel/RetrieveBeforeModel.csproj -c Release -o bin
```

Open `retrieve.config.json`.

- `roots`: folders to search. `"."` means the working directory at startup.
- `neighborLines`: lines kept above and below a hit.
- `maxPassages`: maximum passages in one result.
- `maxChars`: total characters returned to the model.
- `outlineFiles`: maximum files in the catalog.
- `outlineChars`: character limit of the catalog.

Add a stdio server in any MCP client. Set `command` to the absolute path of the published program: `RetrieveBeforeModel.exe` on Windows, `RetrieveBeforeModel` on macOS and Linux. Set `RETRIEVE_CONFIG` to the absolute path of `retrieve.config.json`. See `mcp.json` for the shape.

After that, ask normally. The tools are `survey`, `assign`, `plan`, and `search`.

You can also run them without a client. On Windows the program name includes `.exe`:

```
bin/RetrieveBeforeModel survey path
bin/RetrieveBeforeModel assign --local "query" --model "steps reserved for the model"
bin/RetrieveBeforeModel plan
bin/RetrieveBeforeModel search query
```

## License

This plugin is released under the [MIT License](LICENSE). You may use, modify, and redistribute it, provided you keep the copyright and permission notices in `LICENSE`. The software is provided as is, without warranty.
