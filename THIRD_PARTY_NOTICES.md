# 第三方组件与许可声明

以下是本版本实际随附的上游声明与变更摘要。第三方组件、模型、词典归各自权利人；本表不替代原始文本，也不为三语通原创代码自动指定开源许可证。源码仓库和安装目录均提供 `Notices/`。发布者须结合自身分发方式复核上游声明和传递依赖。

| 项目 / 版本 | 用途和处理 | 许可文本 |
| --- | --- | --- |
| Tencent Hy-MT2-1.8B-GGUF，Q4_K_M | 本机翻译权重，随免安装版与安装包分发，文件重命名为 `Engine/translator.gguf`，未修改权重 | [Apache-2.0，含腾讯声明](Notices/Hy-MT2-LICENSE.txt) |
| llama.cpp b13412 CPU x64 / ggml | 本机推理服务和配套动态库，随免安装版与安装包提供 | [MIT](Notices/llama-LICENSE.txt) |
| LLVM OpenMP | `libomp.dll` 运行库，上游声明同时保留在 Engine 目录 | [LLVM 许可与例外](Notices/LICENSE-LLVM-OpenMP.txt) |
| librime 1.18.0 x64 | 拼音输入运行库 `rime.dll`，随免安装版与安装包提供 | [BSD 许可原文](Notices/Rime-LICENSE.txt) |
| rime-pinyin-simp / Android Pinyin IME | 简体全拼字典、方案及编译数据；三语通裁剪了方案、关闭用户词典并增加纠错规则 | [作者](Notices/Pinyin-AUTHORS.txt) · [Apache-2.0](Notices/Pinyin-LICENSE.txt) |
| jieba 词频字典 | 仓库保留原词典；词频参与生成全拼索引 | [MIT](Notices/jieba-license.txt) |
| pypinyin 0.55.0 | 重建索引时提供读音及衍生数据；不随包安装 Python | [MIT](Notices/pypinyin-license.txt) |
| LLVM-MinGW 20260908 UCRT | 用于构建 x86/x64 组件。未分发编译器，附 LLVM、MinGW-w64 运行时及相关声明 | [LLVM](Notices/Toolchain.txt) · [MinGW](Notices/MinGW-COPYING.txt) · [运行库](Notices/COPYING.MinGW-w64-runtime.txt) · [项目](Notices/COPYING.MinGW-w64.txt) · [winpthreads](Notices/COPYING.winpthreads.txt) · [winstorecompat](Notices/COPYING.winstorecompat.txt) |

`Rime/Wide.tsv` 为项目生成的衍生索引：将全拼读音、简体字典与词频归并、去重并排序，不包含用户词典。重建脚本为 `src/MakeLexicon.py`。安装包不携带个人设置。Windows TSF、.NET Framework 等由操作系统或用户提供。
