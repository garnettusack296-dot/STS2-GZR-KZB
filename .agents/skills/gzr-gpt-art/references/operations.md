# 智纽图生图 · 先预检，再付费

## 哪条路实际成功过

原 91 张由本机脚本以 `gpt-image-2` 走智纽 **Images 编辑**，这是历史记录，不是新批次选型。DSH 能选择图片模型只说明模型名已授权；曾用 `OpenAI Responses` 的子智能体调用返回 404，切换对话模型不能证明能返回图片。以真实 `.original` 和验收图为准。智纽的型号是服务商标识，不据此断言上游实际引擎。

**DSH 双渠道仅限已授权的金龙蛊盲测。** 本批五个型号已经各请求一次。对话保持原配置，`gzr_image_lab` 使用 DSH 托管的 `tupian` 图片凭据。只用 `status` 查状态和 `python -X utf8 -B tools/zhiniu-image-lab/bench.py` 离线复核 `obj/dragon-five/`；先展示盲选图，另附揭晓入口。保留原清单与 `.sent`，不清空、不重发。该工具不能直接画别的牌，也不能把 DSH 的密钥传给 Python。

新请求复用 `tools/repaint_paths.py` 的 `MODEL`、`ENDPOINT`、`edit`、`image_bytes`、`save_result`、`batch_lock`。向 `ENDPOINT` 发送 POST，Bearer 认证，`multipart/form-data`：`model` 取 `MODEL`，另传 `prompt`、`response_format=b64_json`、`image`（一张 PNG）。未传 `quality` 或强制高分辨率；不要多拼一次 `/v1`。先解 `data[0].b64_json`；仅有 `url` 时用单独请求下载，禁止把认证头带到图片地址。保持 HTTPS、禁止重定向及本地地址，勿打印带签名的链接或完整返回。

定方案前查 [智纽模型库](https://ai.apizn.com/pricing?search=gpt-image-2) 与 [图像接口说明](https://ai.apizn.com/docs/guides/image-api-skill)。确认支持**参考图编辑**、分组和余额；按计划请求数 × 当前分组单价估算，最终以账单为准。不要把过去的基础单价或耗时当作承诺。无参考图时先准备底稿，不要悄悄切到文生图。

## 新批次和用户交接

- 先查 `git status -sb`、现有批次和图稿。项目根是 `my-mod/`，不是上层工作区。Python 需能 `import PIL`，优先用宿主提供的依赖解释器。新清单放 `obj/`，同一批保持文件名、顺序、场景句和源图不变。`scripts/repaint.py` 用清单文件名定位独立目录 `obj/gpt-card-art/<批次>/`，打印真实路径；按 `plan.json` 对每个类名的原图 SHA-256、完整提示词及模型核验。离线模式也会从已有原始图补做缺失的缩图，不发请求。
- 用户不熟悉命令时，按需在 `obj/` 生成仅限本批的双击入口。将解释器和路径换成经核对的本机路径，文件名用不含空格和特殊符号的英文批名。先发试绘入口；用户认可后才给续绘入口，使用**同一份清单**和明确的剩余上限。不要传令牌作为命令行参数。以下示例仅适用于入口就在仓库 `obj/`、`python` 已具备 Pillow、清单叫 `wind01.json` 的情况：

```bat
@echo off
setlocal
python -X utf8 -B "%~dp0..\.agents\skills\gzr-gpt-art\scripts\repaint.py" "%~dp0wind01.json" --send 1 --interactive
pause
```

- `--send 1` 只发下一张；没有 `--approved` 只在清单前三张内工作。已验收后用 `--approved --send N` 替换原 `--send 1`，N 是本次最多请求数。文件存在只证明有结果，不代表用户认可。验收须结合人看图和任务授权。Windows 共享原工具的并发锁；所有平台都按单进程串行作业。
- `obj/repaint/plan.json` 与 `obj/repaint/<指纹>/` 只对应整批工具，和单卡批次分开。早期清单只有卡牌表，按历史型号定位；新清单记录 `model` 和 `cards`。若型号不同，先保留原批次，核对已出图和可能扣费的牌，仅为确认还需绘制的牌另开清单。不要删缓存、改写旧型号或全量覆盖。整批工具 `--pilot` 固定三张，`--all` 从 `verify_paths.py --names` 取动态名单；历史 91/88 不是当前授权范围。

## 失败时保住已付费的结果

| 现象 | 下一步 |
| --- | --- |
| 401/403、404、400 | 依次排查令牌分组与授权、地址和协议、模型及参数。不给聊天贴密钥。 |
| 429、超时、5xx、进程中断 | 先查智纽用量。`.pending` 表示不能确定成败，可能已有扣费或返回字节。保留现场，不改批名绕过拦截。能找回原图则核对后保存成同名 `.original`；只有明确无结果且确认可重试时才将对应标记移入本批备查目录，按原清单继续。 |
| `.original` 已有、PNG 缺失 | 不带 `--send` 再运行；原图不足尺寸、竖向、透明或过于平坦会被拒绝。需要人工裁切时保留原图，把手修版本放在批次外，另行验收。 |
| 错位、重复、文字、物象错误 | 查类名、原图、原始返回与缩图。先确认是否裁切误伤；确需重绘只为失败牌写新动作句与独立清单，另计预算。 |

缩图按 `ImageOps.fit(..., (500,380), LANCZOS)` 居中裁切。检查 `.original` 不只是看文件名：确认真实画面、非旧图回传、同名成图像素对应，逐张看小图。导入前以清单核对 SHA-256，导入后用**仓库验证工具**而非生成脚本检查。验收不触发推送或上传工坊。

改技能后在仓库根执行 `python -X utf8 -B .agents/skills/gzr-gpt-art/scripts/test_repaint.py`，用临时目录和模拟返回验证预检、限量、续跑、指纹及失败保护；不发送请求，不需要令牌。
