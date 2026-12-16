---
name: retrieve-before-model
description: >-
  Searches a local library or codebase and sends only the short decisive
  passage to the model. Use when a task would otherwise paste a whole repo,
  document library, or log into the model, or when the user mentions saving
  tokens. 用户说省 token、整库、不要把全文发给模型时也使用。
disable-model-invocation: true
---

# 先在本地检索，再把短材料发给模型

默认行为在插件规则里，每次对话已经生效。这里是同一套做法的步骤，供手动核对。

## 每次提问

1. 用问题里的名称、编号、报错、路径在本地搜索。
2. 取出包含答案的原句和相邻句。函数则带上整个函数。
3. 跨文件时，顺着材料里的人名、编号再查一份，两份一起送。
4. 相近记录会混淆时，都留在材料里。
5. 决定性原句还不在材料里，就继续本地读。
6. 一次发给模型。代码只回补丁。

## 账单怎么说

同一库被整份重发 N 次，费用约 N 乘以库的大小。本做法约 N 乘以每题那几百 token。重复前缀若被缓存，整库重发会便宜一些，检索仍然更短。
