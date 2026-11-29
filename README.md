# 万象收银系统（wanxiang-pos）

> 状态：第一轮项目初始化完成。尚未创建业务工程，尚未进行旧版源码审查或迁移设计。

新版项目仓库，用于长期维护万象收银系统的开发环境、规则、脚本与后续业务工程。
旧版参考项目位于 `D:\20_Projects\wanxiang-pos\money-pos`，**严格只读**。

## 目录约定

| 路径 | 用途 |
| --- | --- |
| `D:\20_Projects\wanxiang-pos\wanxiang-pos` | 新版项目源码仓库（本目录） |
| `D:\20_Projects\wanxiang-pos\money-pos` | 旧版参考，只读 |
| `D:\30_Data\WanxiangPOS-Dev` | 独立开发数据目录（不在 Git 仓库内） |

数据目录子目录：`dev`（开发）、`test`（测试）、`migration`（迁移）、`backup`（备份）、`logs`（日志）。

## 用户级环境变量

| 变量 | 值 |
| --- | --- |
| `WANXIANG_PROJECT_ROOT` | `D:\20_Projects\wanxiang-pos\wanxiang-pos` |
| `WANXIANG_LEGACY_ROOT` | `D:\20_Projects\wanxiang-pos\money-pos` |
| `WANXIANG_DATA_ROOT` | `D:\30_Data\WanxiangPOS-Dev` |

变更环境变量后需重新打开终端才会在新进程中生效。

## 脚本

```powershell
# 初始化环境（可重复执行；不会删除数据，不覆盖未确认的设置）
powershell -ExecutionPolicy Bypass -File .\scripts\Initialize-DevEnvironment.ps1

# 检查环境（只读；结果分通过 / 失败 / 警告 / 未验证）
powershell -ExecutionPolicy Bypass -File .\scripts\Test-DevEnvironment.ps1
```

存在“失败”时检查脚本退出码为 1，否则为 0。

## Git 与远程

- 远程：`ssh://git@ssh.github.com/miozen/wanxiang-pos.git`（SSH over 443）
- SSH 主机别名 `ssh.github.com` 已在 `~/.ssh/config` 配置，使用现有 `id_ed25519` 密钥
- 分支：`main`（稳定）、`dev`（开发）
- 初始提交已在本地完成；**推送受阻**：现有密钥是 `money-pos` 的 deploy key，无权写入本仓库，需人工授权（见 `docs/HANDOFF.md`）
- GitHub 仓库当前为空，默认分支为 `master`，需人工在 GitHub 设置中改为 `main`

## 开发规则与文档

- `AGENTS.md`：开发行为约定（工具无关）
- `docs/CURRENT_PLAN.md`：当前任务顺序与状态
- `docs/HANDOFF.md`：简明交接快照
- `docs/DECISIONS.md`：已确认决策记录

开始任何任务前请先阅读上述文档。

## 已知环境说明

Node.js 当前由 WorkBuddy 自带二进制提供（v22.22.2），系统另有 Node v24.14.0；
**未检测到 nvm**，因此没有通过 nvm 切换版本的能力。本轮不创建 Node 工程、不安装 npm 包。
