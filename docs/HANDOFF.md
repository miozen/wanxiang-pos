# HANDOFF.md — 交接状态快照

> 简明快照，不复制完整汇报。详细验证结果见当轮汇报与脚本输出。

**快照时间**：2026-11-30（第一轮初始化全部完成，含推送）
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

- 本地仓库已初始化，分支 `main`（稳定）/ `dev`（开发），均已推送并跟踪远程
- remote：`ssh://git@ssh.github.com/miozen/wanxiang-pos.git`（SSH 443，现有 ed25519 密钥）
- SSH 认证身份：`Hi miozen!`（账号密钥；此前为 `Hi miozen/money-pos!` 的 deploy key，已由用户修正）
- 远程默认分支：`main`（GitHub API 已确认 `default_branch: main`）
- 远程分支：`main` = `454d7d2c2fc6667d169b1ac0ea9414c2b4807c5f`，`dev` = `36d5eb3f2f8d36bb2033f37939a4157cb931166f`
- 推送方式：`git push -u origin main` / `git push -u origin dev`，均成功；未使用 force push
- 里程碑：初始提交 `36d5eb3`，文档状态提交 `e58d72b`，忽略规则提交 `454d7d2`

## 已知约束 / 风险

- nvm 不存在，若后续确需 Node 版本切换，须先由用户确认方案
- 旧版项目只读；本轮未审查业务源码、未设计数据库或迁移
- 未创建 WPF 业务工程、未安装 npm 包、未访问生产数据库

## 继续开发前

按 `AGENTS.md` 顺序读取 `CURRENT_PLAN.md` → `HANDOFF.md` → `DECISIONS.md`。
