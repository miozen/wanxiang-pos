# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。详细验证结果见当轮汇报与脚本输出。

**快照时间**：2026-11-29（第一轮初始化结束）
**当前任务**：序号 1「第一轮项目初始化」— 已完成
**下一候选任务**：序号 2「旧版系统只读盘点」— 待用户确认，本轮不自动开始

## 环境

- Windows 11 IoT 企业版 LTSC（Build 26100）；PowerShell 7.6.10
- .NET SDK 10.0.404（`global.json` 已固定）；WPF 模板可用；WindowsDesktop.App 10.0.15
- Git 2.55.0（Bash）/ 2.53.0（PowerShell）；Git 身份 Vonzhen / halosvon@gmail.com（全局，未改）
- NuGet：dotnet nuget，nuget.org 源已启用
- Node：WorkBuddy 自带 v22.22.2（npm 10.9.7）；系统另有 v24.14.0；**未检测到 nvm**，无 nvm 切换能力
- 三个 `WANXIANG_*` 用户级环境变量已设置；数据目录 `D:\30_Data\WanxiangPOS-Dev` 五个子目录已建立且可写

## 仓库

- 本地仓库已初始化，分支 `main`（稳定）/ `dev`（开发）
- remote：`ssh://git@ssh.github.com/miozen/wanxiang-pos.git`（SSH 443，现有 ed25519 密钥）
- 远程初始为空；`ls-remote` 认证与通信已验证
- 初始提交 SHA：以 `git log -1 --format=%H` 为准
- **待人工**：GitHub 仓库默认分支仍为 `master`，需在仓库 Settings 中改为 `main`

## 已知约束 / 风险

- nvm 不存在，若后续确需 Node 版本切换，须先由用户确认方案
- 旧版项目只读；本轮未审查业务源码、未设计数据库或迁移
- 未创建 WPF 业务工程、未安装 npm 包、未访问生产数据库

## 继续开发前

按 `AGENTS.md` 顺序读取 `CURRENT_PLAN.md` → `HANDOFF.md` → `DECISIONS.md`。
